using Latiprimere.Documents.Elements;
using Latiprimere.Documents.Layout;

namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// The least widths elements need to be laid out, so the canvas's edges and handles stop where the layout would run
/// out of room rather than make a document it can't lay out (ADR 0081, D7 as amended on 2026-12-19). They're worked
/// out from the document, not laid out, so they're what's fixed in it: a size's width, padding and borders, a row's
/// fixed items and spacing, a table's fixed columns. What flows, such as text, needs no width of its own.
/// </summary>
internal static class WidthLimits
{
	/// <summary>The least width anything has, in points: a millimetre.</summary>
	private static readonly double Least = Length.FromMillimeters(1).Points;

	/// <summary>
	/// How far inside its range an edge stops, in points, so a width rounded when it's kept, a share to a thousandth
	/// or a length to a tenth of a millimetre, can't come out narrower than what's in it needs.
	/// </summary>
	private const double Margin = 0.5;

	/// <summary>
	/// Gets the least width an element needs.
	/// </summary>
	/// <param name="element">The element.</param>
	/// <returns>The width, in points; zero for an element that fits any width.</returns>
	public static double Of(DocumentElement element)
	{
		ArgumentNullException.ThrowIfNull(element);

		return element switch
		{
			SizeElement { Width: Length width } => width.Points,
			SizeElement size                    => Math.Max(size.MinWidth?.Points ?? 0, WidthLimits.Of(size.Content)),
			PaddingElement padding              => padding.Padding.Horizontal.Points + WidthLimits.Of(padding.Content),
			BorderElement border                => border.Thickness.Horizontal.Points + WidthLimits.Of(border.Content),
			DecorationElement decoration        => WidthLimits.Of(decoration.Content),
			PanelElement { Mode: PanelMode.StackHorizontally } row => row.Items.Sum(WidthLimits.OfItem) + (row.Spacing.Points * Math.Max(0, row.Items.Count - 1)),
			PanelElement { Mode: PanelMode.StackVertically } column => column.Items.Select(item => WidthLimits.Of(item.Content)).DefaultIfEmpty(0).Max(),
			PanelElement { Mode: PanelMode.FlowHorizontally or PanelMode.FlowVertically } flow => flow.Items.Select(WidthLimits.OfItem).DefaultIfEmpty(0).Max(),
			PanelElement panel                  => panel.Items.Where(item => item.Fill).Select(item => WidthLimits.Of(item.Content)).DefaultIfEmpty(0).Max(),
			TableElement table                  => WidthLimits.OfColumns(table).Sum(),
			_                                   => 0,
		};
	}

	/// <summary>
	/// Gets the least width each of a row's items can be dragged to: what its element needs, and a millimetre at least.
	/// </summary>
	/// <param name="row">The row.</param>
	/// <returns>Each item's least width, in points.</returns>
	public static double[] OfItems(PanelElement row)
	{
		ArgumentNullException.ThrowIfNull(row);

		return [.. row.Items.Select(item => Math.Max(WidthLimits.Least, WidthLimits.Of(item.Content)))];
	}

	/// <summary>
	/// Gets the least width each of a table's columns can be dragged to: what the widest of its own cells needs, with
	/// the table's cell padding, and a millimetre at least. A cell spanning columns counts for none of them.
	/// </summary>
	/// <param name="table">The table.</param>
	/// <returns>Each column's least width, in points.</returns>
	public static double[] OfColumns(TableElement table)
	{
		ArgumentNullException.ThrowIfNull(table);

		int count = table.Columns.Count;
		double[] least = Enumerable.Repeat(WidthLimits.Least, count).ToArray();
		double padding = table.CellPadding.Horizontal.Points;

		foreach (IReadOnlyList<TableRow> rows in new[] { table.Header, table.Rows, table.Footer })
		{
			foreach (TableGrid.PlacedCell placed in TableGrid.Place(rows, count).SelectMany(row => row))
			{
				if (placed.Cell.ColumnSpan == 1 && placed.Column < count)
				{
					least[placed.Column] = Math.Max(least[placed.Column], padding + WidthLimits.Of(placed.Cell.Content));
				}
			}
		}

		return least;
	}

	/// <summary>
	/// Gets how far the edge after an item or column can move: until either side is as narrow as it can be.
	/// </summary>
	/// <param name="widths">Each item's or column's width as laid out, in points.</param>
	/// <param name="least">Each one's least width, in points.</param>
	/// <param name="edge">The edge, after the one of this index.</param>
	/// <returns>The furthest it can go left, as a negative distance, and right, in points, a little short of the
	/// limit; never past where it is when a side is already as narrow as it can be.</returns>
	public static (double Left, double Right) EdgeRange(IReadOnlyList<double> widths, IReadOnlyList<double> least, int edge)
	{
		ArgumentNullException.ThrowIfNull(widths);
		ArgumentNullException.ThrowIfNull(least);

		return (Math.Min(0, least[edge] + WidthLimits.Margin - widths[edge]), Math.Max(0, widths[edge + 1] - least[edge + 1] - WidthLimits.Margin));
	}

	/// <summary>
	/// Gets the least width a row item needs.
	/// </summary>
	/// <param name="item">The item.</param>
	/// <returns>Its fixed width, or what its element needs when that's more, or when it has none.</returns>
	private static double OfItem(PanelItem item)
	{
		double content = WidthLimits.Of(item.Content);

		return item.Width is { Sizing: ItemSizing.Fixed } width ? Math.Max(width.FixedWidth.Points, content) : content;
	}
}
