namespace Latiprimere.Dialogs.Avalonia.Previewing;

/// <summary>
/// A page as it prints, drawn on its paper, upright.
/// </summary>
internal sealed record PagePicture
{
	/// <summary>Gets the paper's width in millimetres, as the page is read.</summary>
	public required double PaperWidth { get; init; }

	/// <summary>Gets the paper's height in millimetres, as the page is read.</summary>
	public required double PaperHeight { get; init; }

	/// <summary>Gets the edges the printer can't print on, or <see langword="null"/> if it doesn't say.</summary>
	public PageMargins? Margins { get; init; }

	/// <summary>Gets a value indicating whether the page is printed, rather than left out by the pages chosen.</summary>
	public required bool IsPrinted { get; init; }

	/// <summary>Gets the pixels, 32 bits each: blue, green, red and an unused byte.</summary>
	public required byte[] Pixels { get; init; }

	/// <summary>Gets the width in pixels.</summary>
	public required int PixelWidth { get; init; }

	/// <summary>Gets the height in pixels.</summary>
	public required int PixelHeight { get; init; }
}
