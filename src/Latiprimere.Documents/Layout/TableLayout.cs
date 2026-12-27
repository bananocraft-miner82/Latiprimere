using Latiprimere.Documents.Elements;
using Latiprimere.Documents.Resources;

namespace Latiprimere.Documents.Layout;

/// <summary>
/// Lays tables out (ADR 0078, D6): column widths, rows as tall as their tallest cells, rows linked by cells spanning
/// down kept together, the header repeated on each page and the footer at the end; and, from ADR 0078's amendment of
/// 2026-12-21, the columns' alignments, the header's background and the lines on the cells' edges.
/// </summary>
internal static class TableLayout
{
	/// <summary>
	/// Lays a table out, from the row it carries on from.
	/// </summary>
	/// <param name="table">The table.</param>
	/// <param name="region">Its space.</param>
	/// <param name="resume">Where it carries on, or <see langword="null"/> to start.</param>
	/// <param name="context">The layout's state.</param>
	/// <returns>How it went.</returns>
	/// <exception cref="DocumentLayoutException">Its fixed columns are wider than its space.</exception>
	internal static LayoutResult Layout(TableElement table, LayoutRegion region, object? resume, LayoutContext context)
	{
		int columns = table.Columns.Count;

		if (columns == 0)
		{
			return LayoutResult.Complete(0, 0);
		}

		// Placed once for the layout, not on every page the table is on, so a long table costs its rows once
		TablePlan plan = context.GetTablePlan(table, TableLayout.Plan);
		Part header = plan.Header;
		Part body = plan.Body;
		Part footer = plan.Footer;
		double[] widths = TableLayout.CachedColumnWidths(table, plan, region, context);
		double[] lefts = new double[columns + 1];
		lefts[0] = region.X;

		for (int column = 0; column < columns; column++)
		{
			lefts[column + 1] = lefts[column] + widths[column];
		}

		double tableWidth = lefts[columns] - region.X;
		int mark = context.Mark;
		List<DrawnCell> drawn = new List<DrawnCell>();
		double max = region.MaxHeight + ElementLayout.Tolerance;

		// The header, on every page the table is on
		double[] headerHeights = TableLayout.Heights(table, header, 0, header.Rows.Count, lefts, context);
		double used = headerHeights.Sum();

		if (used > max)
		{
			context.Rollback(mark);

			return LayoutResult.NothingFits;
		}

		TableLayout.Draw(table, header, 0, header.Rows.Count, headerHeights, region.Y, lefts, context, drawn, EdgeKind.Top);

		double[] footerHeights = TableLayout.Heights(table, footer, 0, footer.Rows.Count, lefts, context);
		double footerHeight = footerHeights.Sum();
		int row = resume is TableResume from ? from.Row : 0;
		bool placed = false;

		while (row < body.Rows.Count)
		{
			int end = TableLayout.GroupEnd(body, row);
			double[] heights = TableLayout.Heights(table, body, row, end, lefts, context);
			double height = heights.Sum();
			bool last = end == body.Rows.Count;

			// The last rows go with the footer, unless they are all this page has
			if (used + height > max || (last && placed && region.CanSplit && used + height + footerHeight > max))
			{
				break;
			}

			TableLayout.Draw(table, body, row, end, heights, region.Y + used, lefts, context, drawn, TableLayout.FirstEdge(drawn, placed));
			used += height;
			placed = true;
			row = end;
		}

		if (row == body.Rows.Count && used + footerHeight <= max)
		{
			TableLayout.Draw(table, footer, 0, footer.Rows.Count, footerHeights, region.Y + used, lefts, context, drawn, TableLayout.FirstEdge(drawn, placed: true));
			TableLayout.DrawLines(table, drawn, region.Y, used + footerHeight, lefts, context);

			return LayoutResult.Complete(used + footerHeight, tableWidth);
		}

		// In a space that can't continue on another page, the table is cut at its last whole rows
		if (!region.CanSplit)
		{
			TableLayout.DrawLines(table, drawn, region.Y, used, lefts, context);

			return LayoutResult.Complete(used, tableWidth);
		}

		if (!placed)
		{
			context.Rollback(mark);

			return LayoutResult.NothingFits;
		}

		TableLayout.DrawLines(table, drawn, region.Y, used, lefts, context);

		return LayoutResult.Partial(used, tableWidth, new TableResume(row));
	}

	/// <summary>
	/// Places a table's cells in its columns, for each of its parts.
	/// </summary>
	/// <param name="table">The table.</param>
	/// <returns>Its parts, placed.</returns>
	/// <exception cref="ArgumentException">A row needs more columns than the table has, or a cell spans past its
	/// part's last row.</exception>
	private static TablePlan Plan(TableElement table)
	{
		int columns = table.Columns.Count;

		return new TablePlan
		(
			new Part(table.Header, TableLayout.Aligned(table, TableGrid.Place(table.Header, columns)), table.HeaderStyle, false, IsHeader: true),
			new Part(table.Rows, TableLayout.Aligned(table, TableGrid.Place(table.Rows, columns)), null, table.AlternateRowBackground is not null, IsHeader: false),
			new Part(table.Footer, TableLayout.Aligned(table, TableGrid.Place(table.Footer, columns)), null, false, IsHeader: false)
		);
	}

	/// <summary>
	/// Puts each cell's content in its column's alignment, where the column has one and the content isn't aligned
	/// across already, nor text with an alignment of its own (ADR 0078's amendment of 2026-12-21). The alignment is the
	/// layout's own, so the content is still the element it was, and found as itself.
	/// </summary>
	/// <param name="table">The table.</param>
	/// <param name="cells">Its part's cells, placed.</param>
	/// <returns>The cells, aligned.</returns>
	private static List<TableGrid.PlacedCell>[] Aligned(TableElement table, List<TableGrid.PlacedCell>[] cells)
	{
		if (table.Columns.All(column => column.Alignment is null))
		{
			return cells;
		}

		return cells.Select(row => row.Select(cell =>
		{
			HorizontalAlignment? alignment = table.Columns[cell.Column].Alignment;
			bool own = cell.Cell.Content is AlignElement { Horizontal: not null } or TextElement { Alignment: not TextAlignment.Left };

			return alignment is null || own
				? cell
				: cell with { Cell = cell.Cell with { Content = new AlignElement { Horizontal = alignment, Content = cell.Cell.Content } } };
		}).ToList()).ToArray();
	}

	/// <summary>
	/// Gets the columns' widths, worked out once for each width, text style and repeat the table is laid out at,
	/// unless measuring them showed page numbers, which differ from page to page.
	/// </summary>
	private static double[] CachedColumnWidths(TableElement table, TablePlan plan, LayoutRegion region, LayoutContext context)
	{
		foreach ((double width, TextStyle style, bool isRepeat, double[] cached) in plan.Widths)
		{
			if (width == region.Width && ReferenceEquals(style, context.DefaultStyle) && isRepeat == context.IsRepeat)
			{
				return cached;
			}
		}

		// Whether measuring printed a page number is found by clearing the flag, then setting it back as it was
		bool usedPageCount = context.UsesPageCount;
		context.UsesPageCount = false;
		double[] widths;
		bool numbered;

		try
		{
			widths = TableLayout.ColumnWidths(table, [plan.Header, plan.Body, plan.Footer], region, context);
		}
		finally
		{
			numbered = context.UsesPageCount;
			context.UsesPageCount |= usedPageCount;
		}

		if (!numbered)
		{
			plan.Widths.Add((region.Width, context.DefaultStyle, context.IsRepeat, widths));
		}

		return widths;
	}

	/// <summary>
	/// Finds the columns' widths: fixed ones as given, automatic ones as wide as their widest cell, relative ones
	/// sharing the rest.
	/// </summary>
	private static double[] ColumnWidths(TableElement table, Part[] parts, LayoutRegion region, LayoutContext context)
	{
		List<ItemWidth> columns = table.Columns.Select(column => column.Width).ToList();
		double[] widths = new double[columns.Count];
		double fixedWidth = columns.Where(column => column.Sizing == ItemSizing.Fixed).Sum(column => column.FixedWidth.Points);

		if (fixedWidth > region.Width + ElementLayout.Tolerance)
		{
			throw new DocumentLayoutException(ExceptionMessages.FormatLayoutTooWide(ElementDescriber.Describe(table), Length.FromPoints(fixedWidth), Length.FromPoints(region.Width)));
		}

		double left = region.Width - fixedWidth;

		for (int column = 0; column < columns.Count; column++)
		{
			if (columns[column].Sizing == ItemSizing.Fixed)
			{
				widths[column] = columns[column].FixedWidth.Points;
			}
			else if (columns[column].Sizing == ItemSizing.Auto)
			{
				double widest = 0;

				foreach (Part part in parts)
				{
					foreach (TableGrid.PlacedCell cell in part.Cells.SelectMany(cells => cells).Where(cell => cell.Column == column && cell.Cell.ColumnSpan == 1))
					{
						LayoutRegion measuring = new LayoutRegion(region.X, 0, Math.Max(0, left), double.PositiveInfinity, 0, false, false);
						widest = Math.Max(widest, TableLayout.Measure(table, part, cell, measuring, context).Width);
					}
				}

				widths[column] = Math.Min(Math.Max(0, left), widest + ElementLayout.Tolerance);
				left -= widths[column];
			}
		}

		double shares = columns.Where(column => column.Sizing == ItemSizing.Relative).Sum(column => column.Share);

		for (int column = 0; column < columns.Count; column++)
		{
			if (columns[column].Sizing == ItemSizing.Relative)
			{
				widths[column] = Math.Max(0, left) * columns[column].Share / shares;
			}
		}

		return widths;
	}

	/// <summary>
	/// Finds where rows linked by cells spanning down end, starting from one.
	/// </summary>
	/// <returns>The index after the group's last row.</returns>
	private static int GroupEnd(Part part, int start)
	{
		int end = start + 1;

		for (int row = start; row < end; row++)
		{
			foreach (TableGrid.PlacedCell cell in part.Cells[row])
			{
				end = Math.Max(end, row + cell.Cell.RowSpan);
			}
		}

		return end;
	}

	/// <summary>
	/// Measures rows: each as tall as its tallest cell, the last row a cell spans down to made taller if the cell
	/// needs more than its rows give.
	/// </summary>
	private static double[] Heights(TableElement table, Part part, int start, int end, double[] lefts, LayoutContext context)
	{
		double[] heights = new double[end - start];
		List<(TableGrid.PlacedCell Cell, double Height)> spanning = new List<(TableGrid.PlacedCell Cell, double Height)>();

		for (int row = start; row < end; row++)
		{
			foreach (TableGrid.PlacedCell cell in part.Cells[row])
			{
				LayoutRegion measuring = new LayoutRegion(lefts[cell.Column], 0, lefts[cell.Column + cell.Cell.ColumnSpan] - lefts[cell.Column], double.PositiveInfinity, 0, false, false);
				double height = TableLayout.Measure(table, part, cell, measuring, context).Height;

				if (cell.Cell.RowSpan == 1)
				{
					heights[row - start] = Math.Max(heights[row - start], height);
				}
				else
				{
					spanning.Add((cell, height));
				}
			}
		}

		foreach ((TableGrid.PlacedCell cell, double height) in spanning.OrderBy(entry => entry.Cell.Row + entry.Cell.Cell.RowSpan))
		{
			int first = cell.Row - start;
			int last = first + cell.Cell.RowSpan - 1;
			double given = heights.AsSpan(first, cell.Cell.RowSpan).ToArray().Sum();

			if (height > given)
			{
				heights[last] += height - given;
			}
		}

		return heights;
	}

	/// <summary>
	/// Draws rows: their backgrounds, then their cells, each as tall as the rows it spans, noting each cell drawn for
	/// the lines drawn over them.
	/// </summary>
	private static void Draw(TableElement table, Part part, int start, int end, double[] heights, double top, double[] lefts, LayoutContext context, List<DrawnCell> drawn, EdgeKind first)
	{
		double[] tops = new double[end - start + 1];
		tops[0] = top;

		for (int row = start; row < end; row++)
		{
			tops[row - start + 1] = tops[row - start] + heights[row - start];
		}

		if (part.IsHeader && table.HeaderBackground is Color headerBackground && tops[^1] > top)
		{
			context.Commands.Add(new FillCommand(lefts[0], top, lefts[^1] - lefts[0], tops[^1] - top, headerBackground));
		}

		for (int row = start; row < end; row++)
		{
			if (part.Alternates && row % 2 == 1 && heights[row - start] > 0)
			{
				context.Commands.Add(new FillCommand(lefts[0], tops[row - start], lefts[^1] - lefts[0], heights[row - start], table.AlternateRowBackground!.Value));
			}
		}

		for (int row = start; row < end; row++)
		{
			foreach (TableGrid.PlacedCell cell in part.Cells[row])
			{
				double x = lefts[cell.Column];
				double y = tops[row - start];
				double height = tops[row - start + cell.Cell.RowSpan] - y;
				double right = lefts[cell.Column + cell.Cell.ColumnSpan];
				LayoutRegion space = new LayoutRegion(x, y, right - x, height, height, false, false);
				TableLayout.LayoutCell(table, part, cell, space, context);

				// Where the whole cell landed, for the designer
				if (context.MarksElements)
				{
					context.Commands.Add(new CellMark(cell.Own.Content, x, y, right - x, height));
				}

				drawn.Add(new DrawnCell(cell.Column, x, y, right, y + height, row == start ? first : EdgeKind.BetweenRows));
			}
		}
	}

	/// <summary>
	/// The kind of edge above the first rows of a part drawn: the top if nothing is drawn yet, under the header after
	/// header rows only, otherwise between rows.
	/// </summary>
	/// <param name="drawn">The cells drawn on the page so far.</param>
	/// <param name="placed">Whether body rows are drawn on the page already.</param>
	/// <returns>The kind of edge.</returns>
	private static EdgeKind FirstEdge(List<DrawnCell> drawn, bool placed)
	{
		return drawn.Count == 0 ? EdgeKind.Top : placed ? EdgeKind.BetweenRows : EdgeKind.UnderHeader;
	}

	/// <summary>
	/// Draws the table's lines over its cells on a page (ADR 0078's amendment of 2026-12-21): each cell's left edge
	/// after the first column, its top edge between rows or under the header, and the table's edges around what's on
	/// the page. Each cell draws only its own edges, so no line crosses a cell that spans it, and none is drawn twice.
	/// </summary>
	/// <param name="table">The table.</param>
	/// <param name="drawn">The cells drawn on the page.</param>
	/// <param name="top">The table's top on the page.</param>
	/// <param name="height">How tall it is on the page.</param>
	/// <param name="lefts">The columns' left edges, and the last one's right.</param>
	/// <param name="context">The layout's state.</param>
	private static void DrawLines(TableElement table, List<DrawnCell> drawn, double top, double height, double[] lefts, LayoutContext context)
	{
		if (table.Lines is not { } lines || drawn.Count == 0 || height <= 0)
		{
			return;
		}

		double thickness = lines.Thickness.Points;

		void line(double x1, double y1, double x2, double y2, LineCap cap)
		{
			context.Commands.Add(new LineCommand(x1, y1, x2, y2, thickness, lines.Color, lines.Style, cap));
		}

		foreach (DrawnCell cell in drawn)
		{
			if (lines.BetweenColumns && cell.Column > 0)
			{
				line(cell.Left, cell.Top, cell.Left, cell.Bottom, LineCap.Butt);
			}

			if ((cell.Above == EdgeKind.BetweenRows && lines.BetweenRows) || (cell.Above == EdgeKind.UnderHeader && lines.UnderHeader))
			{
				line(cell.Left, cell.Top, cell.Right, cell.Top, LineCap.Butt);
			}
		}

		if (lines.Outer)
		{
			double left = lefts[0];
			double right = lefts[^1];
			double bottom = top + height;

			// Square caps close the corners
			line(left, top, right, top, LineCap.Square);
			line(right, top, right, bottom, LineCap.Square);
			line(right, bottom, left, bottom, LineCap.Square);
			line(left, bottom, left, top, LineCap.Square);
		}
	}

	/// <summary>
	/// Lays a cell out to measure it, then takes its draw commands back.
	/// </summary>
	private static LayoutResult Measure(TableElement table, Part part, TableGrid.PlacedCell cell, LayoutRegion region, LayoutContext context)
	{
		int mark = context.Mark;
		(DocumentElement Element, double Width)? tooLarge = context.TooLarge;
		LayoutResult result = TableLayout.LayoutCell(table, part, cell, region, context);
		context.Rollback(mark);
		context.TooLarge = tooLarge;

		return result;
	}

	/// <summary>
	/// Lays a cell out inside the table's padding, in its part's text style.
	/// </summary>
	private static LayoutResult LayoutCell(TableElement table, Part part, TableGrid.PlacedCell cell, LayoutRegion region, LayoutContext context)
	{
		TextStyle saved = context.DefaultStyle;
		context.DefaultStyle = part.Style ?? saved;

		try
		{
			return ElementLayout.LayoutInset(cell.Cell.Content, table.CellPadding, region, null, context);
		}
		finally
		{
			context.DefaultStyle = saved;
		}
	}

	/// <summary>
	/// A part of a table: its header, rows or footer.
	/// </summary>
	/// <param name="Rows">Its rows.</param>
	/// <param name="Cells">The cells starting in each row.</param>
	/// <param name="Style">The text style of its text that gives none, or <see langword="null"/> to inherit it.</param>
	/// <param name="Alternates">Whether every second row has the table's alternate background.</param>
	/// <param name="IsHeader">Whether it's the header, which has the table's header background.</param>
	internal sealed record Part(IReadOnlyList<TableRow> Rows, List<TableGrid.PlacedCell>[] Cells, TextStyle? Style, bool Alternates, bool IsHeader);

	/// <summary>
	/// The edge above a cell drawn: the table's top on its page, under the header, or between rows.
	/// </summary>
	private enum EdgeKind
	{
		/// <summary>The top of what's on the page, which the line around the table draws.</summary>
		Top,

		/// <summary>Between the header rows and the rows after them.</summary>
		UnderHeader,

		/// <summary>Between one row and the next.</summary>
		BetweenRows,
	}

	/// <summary>
	/// A cell drawn on a page: its column, its edges and the kind of edge above it.
	/// </summary>
	/// <param name="Column">Its first column.</param>
	/// <param name="Left">Its left edge.</param>
	/// <param name="Top">Its top edge.</param>
	/// <param name="Right">Its right edge.</param>
	/// <param name="Bottom">Its bottom edge.</param>
	/// <param name="Above">The kind of edge above it.</param>
	private sealed record DrawnCell(int Column, double Left, double Top, double Right, double Bottom, EdgeKind Above);

	/// <summary>
	/// A table's cells placed, and its column widths worked out, kept for the rest of a layout.
	/// </summary>
	/// <param name="Header">Its header.</param>
	/// <param name="Body">Its rows.</param>
	/// <param name="Footer">Its footer.</param>
	internal sealed record TablePlan(Part Header, Part Body, Part Footer)
	{
		/// <summary>
		/// Gets the column widths worked out, with the width, text style and repeat each was for.
		/// </summary>
		public List<(double Width, TextStyle Style, bool IsRepeat, double[] Widths)> Widths { get; } = [];
	}

	/// <summary>
	/// Where a table carries on.
	/// </summary>
	/// <param name="Row">Its first row not yet placed; the number of rows for its footer alone.</param>
	private sealed record TableResume(int Row);
}
