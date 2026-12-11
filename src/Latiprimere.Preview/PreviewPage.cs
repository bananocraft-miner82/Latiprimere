using Latiprimere.Rendering;

namespace Latiprimere.Preview;

/// <summary>
/// One page of a preview: the paper as the reader holds it, and the document's page placed on it.
/// </summary>
/// <param name="Size">The paper's size as shown, in points: turned when the page is landscape on portrait paper, or
/// the other way round.</param>
/// <param name="WidthMillimeters">The paper's width as shown.</param>
/// <param name="HeightMillimeters">The paper's height as shown.</param>
/// <param name="ContentSize">The size of the document's page, as Latiprimere prints it, in points.</param>
/// <param name="Placement">The orientation the page is placed on the shown paper in: the job's forward orientation
/// for a PDF, or the page's own for images and text, already laid out in it.</param>
/// <param name="IsPrinted">Whether the job's page ranges include the page.</param>
/// <param name="PrinterMargins">The printer's margins, turned as the paper is turned to show the page, or
/// <see langword="null"/> when not known.</param>
internal sealed record PreviewPage
(
	PageSize        Size,
	double          WidthMillimeters,
	double          HeightMillimeters,
	PageSize        ContentSize,
	PageOrientation Placement,
	bool            IsPrinted,
	PageMargins?    PrinterMargins
);
