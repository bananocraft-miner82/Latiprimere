namespace Latiprimere.Rendering;

/// <summary>
/// Where a page of a document goes on a <see cref="PdfSheet"/>, in points (1/72 inch). The page is stretched to fill the
/// rectangle, so give one of its own shape, turned if the page is.
/// </summary>
/// <param name="PageIndex">The document's page, from 0.</param>
/// <param name="X">The rectangle's left, from the sheet's left edge.</param>
/// <param name="Y">Its top, from the sheet's top edge.</param>
/// <param name="Width">Its width, that of the page once turned.</param>
/// <param name="Height">Its height, that of the page once turned.</param>
/// <param name="Rotation">How far the page is turned.</param>
public readonly record struct PdfPlacement
(
	int            PageIndex,
	double         X,
	double         Y,
	double         Width,
	double         Height,
	RasterRotation Rotation = RasterRotation.None
);
