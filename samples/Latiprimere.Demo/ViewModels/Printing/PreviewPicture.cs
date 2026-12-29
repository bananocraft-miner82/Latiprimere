namespace Latiprimere.Demo.ViewModels.Printing;

/// <summary>
/// A page scanned, as its view draws it: the paper, upright, in millimetres, and the page rendered on it, which covers
/// the whole paper.
/// </summary>
internal sealed record PreviewPicture
{
	/// <summary>Gets the paper's width, as the page is read.</summary>
	public required double PaperWidth { get; init; }

	/// <summary>Gets the paper's height, as the page is read.</summary>
	public required double PaperHeight { get; init; }

	/// <summary>Gets the rendered page's pixels, 32 bits each in B, G, R, A order, or null.</summary>
	public byte[]? Pixels { get; init; }

	/// <summary>Gets the rendered page's width in pixels.</summary>
	public int PixelWidth { get; init; }

	/// <summary>Gets the rendered page's height in pixels.</summary>
	public int PixelHeight { get; init; }
}
