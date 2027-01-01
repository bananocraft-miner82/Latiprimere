namespace Latiprimere.Rendering;

/// <summary>
/// How <see cref="IPdfComposer.Compose"/> makes a PDF.
/// </summary>
public sealed record PdfComposeOptions
{
	/// <summary>
	/// The defaults: the pages keep their colours.
	/// </summary>
	public static readonly PdfComposeOptions Default = new PdfComposeOptions();

	/// <summary>
	/// Gets a value indicating whether the pages show, and print, in shades of grey. The colours are covered, not
	/// removed: they are still in the file, for anyone who takes it apart.
	/// </summary>
	public bool IsGrayscale { get; init; }
}
