namespace Latiprimere.Documents.Layout;

/// <summary>
/// The space an element is laid out in, in points from the page's top left.
/// </summary>
/// <param name="X">Its left.</param>
/// <param name="Y">Its top.</param>
/// <param name="Width">Its width: the element is drawn this wide.</param>
/// <param name="MaxHeight">The most height it may take: the room left on the page, or a box's height.</param>
/// <param name="MinHeight">The height it is stretched to, such as its row's, which backgrounds, borders and vertical
/// alignment fill; 0 for none.</param>
/// <param name="CanSplit">Whether what doesn't fit can go on the next page. Where it can't, as in a header or a box of
/// a fixed height, text is cut at its last whole line and a column at its last whole element.</param>
/// <param name="IsTopOfPage">Whether nothing is above it on the page, so moving it to the next page wouldn't help:
/// text then ignores its rule for lines at a page break.</param>
internal readonly record struct LayoutRegion(double X, double Y, double Width, double MaxHeight, double MinHeight, bool CanSplit, bool IsTopOfPage);
