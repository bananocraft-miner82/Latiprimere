using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Latiprimere.Documents.Generators;

/// <summary>
/// Completes each <c>DocumentModelContext</c> marked with <c>[DocumentModel(typeof(T))]</c>, describing its models
/// without reflection, and checks the project's <c>.lpdt</c> templates against them (ADR 0079, T4).
/// </summary>
[Generator(LanguageNames.CSharp)]
public sealed class DocumentModelGenerator : IIncrementalGenerator
{
	/// <summary>The attribute that marks a context.</summary>
	private const string Attribute = "Latiprimere.Documents.Templates.DocumentModelAttribute";

	/// <inheritdoc/>
	public void Initialize(IncrementalGeneratorInitializationContext context)
	{
		IncrementalValuesProvider<ContextInfo> contexts = context.SyntaxProvider.ForAttributeWithMetadataName(
			DocumentModelGenerator.Attribute,
			static (node, _) => node is ClassDeclarationSyntax,
			static (source, cancellationToken) => ModelReader.Read(source, cancellationToken));

		context.RegisterSourceOutput(contexts, static (output, info) =>
		{
			foreach (DiagnosticInfo diagnostic in info.Diagnostics)
			{
				output.ReportDiagnostic(diagnostic.ToDiagnostic());
			}

			if (info.IsValid)
			{
				output.AddSource(info.HintName, ContextWriter.Write(info));
			}
		});

		// With LatiprimereWriteDocumentModels, each context's description too, which the build copies out (ADR 0081, D9)
		IncrementalValueProvider<bool> describes = context.AnalyzerConfigOptionsProvider.Select(static (options, _) =>
			options.GlobalOptions.TryGetValue("build_property.LatiprimereWriteDocumentModels", out string? value)
			&& string.Equals(value?.Trim(), "true", System.StringComparison.OrdinalIgnoreCase));

		context.RegisterSourceOutput(contexts.Combine(describes), static (output, pair) =>
		{
			if (pair.Right && pair.Left.IsValid)
			{
				output.AddSource(DescriptionWriter.HintName(pair.Left), DescriptionWriter.Write(pair.Left));
			}
		});

		IncrementalValuesProvider<TemplatePart> parts = context.AdditionalTextsProvider
			.Combine(context.AnalyzerConfigOptionsProvider)
			.Select(static (pair, cancellationToken) => TemplatePart.Read(pair.Left, pair.Right, cancellationToken))
			.Where(static part => part is not null)
			.Select(static (part, _) => part!);

		context.RegisterSourceOutput(parts.Collect().Combine(contexts.Collect()), static (output, pair) => TemplateCheck.Report(output, pair.Left, pair.Right));
	}
}
