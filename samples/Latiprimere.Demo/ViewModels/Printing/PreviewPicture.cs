namespace Latiprimere.Demo.ViewModels.Printing;

/// <summary>
/// One page of the preview, as the preview's view draws it: the paper, upright, where it can be printed, in millimetres
/// from the paper's top left, and the page rendered on it, which covers the whole paper.
/// </summary>
internal sealed record PreviewPicture
{
	/// <summary>Gets the paper's width, as the page is read.</summary>
	public required double PaperWidth { get; init; }

	/// <summary>Gets the paper's height, as the page is read.</summary>
	public required double PaperHeight { get; init; }

	/// <summary>Gets the margins the printer can't print in, turned with the page, or null when the printer doesn't say.</summary>
	public PageMargins? Margins { get; init; }

	/// <summary>Gets the rendered page's pixels, 32 bits each in B, G, R, A order, or null.</summary>
	public byte[]? Pixels { get; init; }

	/// <summary>Gets the rendered page's width in pixels.</summary>
	public int PixelWidth { get; init; }

	/// <summary>Gets the rendered page's height in pixels.</summary>
	public int PixelHeight { get; init; }

	/// <summary>Gets a value indicating whether the page isn't printed, as it is outside the page ranges.</summary>
	public bool Dimmed { get; init; }
}
