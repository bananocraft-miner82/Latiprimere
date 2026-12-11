using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Latiprimere.Documents.Generators;

/// <summary>
/// A file unpacked from an <c>.lpdt</c> template by the package's build targets: its <c>manifest.json</c> or
/// <c>document.json</c>, with the template it came from.
/// </summary>
/// <param name="Template">The template's path.</param>
/// <param name="FileName">The file's name in the template.</param>
/// <param name="Text">The file's text, or <see langword="null"/> if it can't be read.</param>
internal sealed record TemplatePart(string Template, string FileName, string? Text)
{
	/// <summary>The metadata the build targets give each unpacked file: the template's path.</summary>
	public const string TemplateMetadata = "build_metadata.AdditionalFiles.LatiprimereTemplate";

	/// <summary>
	/// Reads an additional file, if it was unpacked from a template.
	/// </summary>
	/// <param name="file">The file.</param>
	/// <param name="options">The build's options.</param>
	/// <param name="cancellationToken">Stops reading.</param>
	/// <returns>The part, or <see langword="null"/> if the file isn't from a template.</returns>
	public static TemplatePart? Read(AdditionalText file, AnalyzerConfigOptionsProvider options, System.Threading.CancellationToken cancellationToken)
	{
		if (!options.GetOptions(file).TryGetValue(TemplatePart.TemplateMetadata, out string? template) || string.IsNullOrEmpty(template))
		{
			return null;
		}

		return new TemplatePart(template, System.IO.Path.GetFileName(file.Path), file.GetText(cancellationToken)?.ToString());
	}
}
