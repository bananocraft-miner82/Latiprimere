namespace Latiprimere.Demo.ViewModels.Printing;

/// <summary>
/// One page of the preview, as the preview's view draws it: the paper, where it can be printed, and the content placed
/// on it, all in millimetres from the paper's top left.
/// </summary>
internal sealed record PreviewPicture
{
	/// <summary>Gets the paper's width, as it lies in the chosen orientation.</summary>
	public required double PaperWidth { get; init; }

	/// <summary>Gets the paper's height, as it lies in the chosen orientation.</summary>
	public required double PaperHeight { get; init; }

	/// <summary>Gets the margins in that orientation, or null when the printer doesn't say.</summary>
	public PageMargins? Margins { get; init; }

	/// <summary>Gets the content's left edge.</summary>
	public double ContentX { get; init; }

	/// <summary>Gets the content's top edge.</summary>
	public double ContentY { get; init; }

	/// <summary>Gets the content's width.</summary>
	public double ContentWidth { get; init; }

	/// <summary>Gets the content's height.</summary>
	public double ContentHeight { get; init; }

	/// <summary>Gets a rendered page's pixels, 32 bits each in B, G, R, A order, or null.</summary>
	public byte[]? Pixels { get; init; }

	/// <summary>Gets the rendered page's width in pixels.</summary>
	public int PixelWidth { get; init; }

	/// <summary>Gets the rendered page's height in pixels.</summary>
	public int PixelHeight { get; init; }

	/// <summary>Gets an image file's bytes, for the view to decode, or null.</summary>
	public byte[]? Image { get; init; }

	/// <summary>Gets a text page's lines, or none.</summary>
	public IReadOnlyList<string> Lines { get; init; } = [];

	/// <summary>Gets the text's size, in millimetres.</summary>
	public double FontSize { get; init; }

	/// <summary>Gets the distance from one line of text to the next, in millimetres.</summary>
	public double LineHeight { get; init; }

	/// <summary>Gets a value indicating whether the page isn't printed, as it is outside the page ranges.</summary>
	public bool Dimmed { get; init; }
}
