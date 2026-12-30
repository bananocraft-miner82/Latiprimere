namespace Latiprimere.Rendering;

/// <summary>
/// A page of the PDF <see cref="IPdfComposer.Compose"/> makes, and what is placed on it.
/// </summary>
public sealed class PdfSheet
{
	/// <summary>
	/// Gets the page's size.
	/// </summary>
	public required PageSize Size { get; init; }

	/// <summary>
	/// Gets the document's pages placed on it, each over the ones before; empty, the default, for a blank page.
	/// </summary>
	public IReadOnlyList<PdfPlacement> Placements { get; init; } = [];
}
