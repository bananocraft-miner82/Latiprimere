using System.Collections.Immutable;
using System.Reflection;
using System.Runtime.Loader;
using Latiprimere.Documents.Templates;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using Xunit;

namespace Latiprimere.Documents.Generators.Tests;

/// <summary>
/// Runs the generator over source and templates' unpacked files, as a build does, and gives what it made.
/// </summary>
internal sealed class GeneratorRun
{
	private static readonly ImmutableArray<MetadataReference> References = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
		.Split(Path.PathSeparator)
		.Append(typeof(DocumentModelContext).Assembly.Location)
		.Distinct(StringComparer.OrdinalIgnoreCase)
		.Select(path => (MetadataReference)MetadataReference.CreateFromFile(path))
		.ToImmutableArray();

	private GeneratorRun(Compilation output, ImmutableArray<Diagnostic> diagnostics, ImmutableArray<GeneratedSourceResult> sources)
	{
		this.Output = output;
		this.Diagnostics = diagnostics;
		this.Sources = sources;
	}

	/// <summary>Gets the compilation with the generated code in it.</summary>
	public Compilation Output { get; }

	/// <summary>Gets what the generator reported.</summary>
	public ImmutableArray<Diagnostic> Diagnostics { get; }

	/// <summary>Gets the code it generated.</summary>
	public ImmutableArray<GeneratedSourceResult> Sources { get; }

	/// <summary>Gets the generated code, all of it.</summary>
	public string Code
	{
		get
		{
			return string.Join(Environment.NewLine, this.Sources.Select(source => source.SourceText.ToString()));
		}
	}

	/// <summary>Gets the errors and warnings compiling the output gives.</summary>
	public IEnumerable<Diagnostic> CompileProblems
	{
		get
		{
			return this.Output.GetDiagnostics().Where(diagnostic => diagnostic.Severity >= DiagnosticSeverity.Warning);
		}
	}

	/// <summary>
	/// Runs the generator.
	/// </summary>
	/// <param name="source">The project's code.</param>
	/// <param name="templates">Templates' unpacked files: the template's path, the file's name, its text.</param>
	/// <returns>What it made.</returns>
	public static GeneratorRun Of(string source, params (string Template, string FileName, string Text)[] templates)
	{
		return GeneratorRun.Of(source, Array.Empty<MetadataReference>(), templates);
	}

	/// <summary>
	/// Runs the generator, with other assemblies the project references.
	/// </summary>
	/// <param name="source">The project's code.</param>
	/// <param name="references">The other assemblies.</param>
	/// <param name="templates">Templates' unpacked files: the template's path, the file's name, its text.</param>
	/// <returns>What it made.</returns>
	public static GeneratorRun Of(string source, MetadataReference[] references, params (string Template, string FileName, string Text)[] templates)
	{
		return GeneratorRun.Run(source, references, describes: false, templates);
	}

	/// <summary>
	/// Runs the generator as a project that sets <c>LatiprimereWriteDocumentModels</c> does, so it writes each
	/// context's model description too (ADR 0081, D9).
	/// </summary>
	/// <param name="source">The project's code.</param>
	/// <returns>What it made.</returns>
	public static GeneratorRun Described(string source)
	{
		return GeneratorRun.Run(source, [], describes: true, []);
	}

	/// <summary>
	/// Runs the generator.
	/// </summary>
	/// <param name="source">The project's code.</param>
	/// <param name="references">The other assemblies.</param>
	/// <param name="describes">Whether the project asks for model descriptions.</param>
	/// <param name="templates">Templates' unpacked files.</param>
	/// <returns>What it made.</returns>
	private static GeneratorRun Run(string source, MetadataReference[] references, bool describes, (string Template, string FileName, string Text)[] templates)
	{
		CSharpCompilation compilation = GeneratorRun.Compile("Model", source, references);

		IEnumerable<(AdditionalText File, string? Template)> files = templates
			.Select(part => ((AdditionalText)new TextFile($"obj/lpdt/{Path.GetFileNameWithoutExtension(part.Template)}/{part.FileName}", part.Text), (string?)part.Template))
			.Append((new TextFile("notes.txt", "Not a template"), null));

		GeneratorDriver driver = CSharpGeneratorDriver.Create(
			new[] { new DocumentModelGenerator().AsSourceGenerator() },
			files.Select(file => file.File),
			new CSharpParseOptions(LanguageVersion.Preview, DocumentationMode.Parse),
			new Options(files.ToDictionary(file => file.File.Path, file => file.Template), describes));

		driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out Compilation output, out ImmutableArray<Diagnostic> diagnostics);

		return new GeneratorRun(output, diagnostics, driver.GetRunResult().Results.Single().GeneratedSources);
	}

	/// <summary>
	/// Compiles code, without running the generator.
	/// </summary>
	/// <param name="name">The assembly's name.</param>
	/// <param name="source">The code.</param>
	/// <param name="references">Other assemblies it references.</param>
	/// <returns>The compilation.</returns>
	public static CSharpCompilation Compile(string name, string source, params MetadataReference[] references)
	{
		return CSharpCompilation.Create(
			name,
			new[] { CSharpSyntaxTree.ParseText(source, new CSharpParseOptions(LanguageVersion.Preview, DocumentationMode.Parse), path: name + ".cs") },
			GeneratorRun.References.AddRange(references),
			new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
	}

	/// <summary>
	/// Compiles the output and loads it, to use the generated code.
	/// </summary>
	/// <returns>The assembly.</returns>
	public Assembly Load()
	{
		using MemoryStream image = new MemoryStream();
		Microsoft.CodeAnalysis.Emit.EmitResult result = this.Output.Emit(image);
		Assert.True(result.Success, string.Join(Environment.NewLine, result.Diagnostics));
		image.Position = 0;

		return new AssemblyLoadContext("Model", isCollectible: true).LoadFromStream(image);
	}

	/// <summary>
	/// An additional file.
	/// </summary>
	private sealed class TextFile(string path, string text) : AdditionalText
	{
		public override string Path { get; } = path;

		public override SourceText GetText(CancellationToken cancellationToken = default)
		{
			return SourceText.From(text);
		}
	}

	/// <summary>
	/// The build's options: each unpacked file's template, as the build targets give it.
	/// </summary>
	private sealed class Options(Dictionary<string, string?> templates, bool describes) : AnalyzerConfigOptionsProvider
	{
		public override AnalyzerConfigOptions GlobalOptions { get; } = new ProjectOptions(describes);

		public override AnalyzerConfigOptions GetOptions(SyntaxTree tree)
		{
			return this.GlobalOptions;
		}

		public override AnalyzerConfigOptions GetOptions(AdditionalText textFile)
		{
			return new FileOptions(templates.GetValueOrDefault(textFile.Path));
		}
	}

	/// <summary>
	/// A file's options.
	/// </summary>
	private sealed class FileOptions(string? template) : AnalyzerConfigOptions
	{
		public override bool TryGetValue(string key, out string value)
		{
			value = template ?? string.Empty;

			return template is not null && key == "build_metadata.AdditionalFiles.LatiprimereTemplate";
		}
	}

	/// <summary>
	/// The project's properties the generator sees: whether it asks for model descriptions.
	/// </summary>
	/// <param name="describes">Whether it does.</param>
	private sealed class ProjectOptions(bool describes) : AnalyzerConfigOptions
	{
		public override bool TryGetValue(string key, out string value)
		{
			value = describes ? "true" : string.Empty;

			return describes && key == "build_property.LatiprimereWriteDocumentModels";
		}
	}
}
