using Latiprimere.Documents.Commands;

namespace Latiprimere.Documents.Rendering;

/// <summary>
/// How a document is made into black dots for a label or receipt printer. Text, lines, areas of colour and barcodes are
/// always plain black or white, so only its images have a choice.
/// </summary>
public sealed record DocumentRasterOptions
{
	/// <summary>
	/// Gets the options used when none are given: images dithered.
	/// </summary>
	public static DocumentRasterOptions Default { get; } = new DocumentRasterOptions();

	/// <summary>
	/// Gets how the greys of the document's images become black or white dots. Defaults to
	/// <see cref="MonochromeConversion.Dither"/>, which suits photographs;
	/// <see cref="MonochromeConversion.Threshold"/> keeps logos and line art sharp.
	/// </summary>
	public MonochromeConversion ImageConversion { get; init; } = MonochromeConversion.Dither;
}
