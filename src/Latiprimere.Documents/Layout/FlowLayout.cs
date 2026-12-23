using Latiprimere.Documents.Elements;
using Latiprimere.Documents.Resources;

namespace Latiprimere.Documents.Layout;

/// <summary>
/// Lays out a panel whose items flow (ADR 0078, D1 as amended on 2026-12-20, one Panel, with modes): along lines, a new
/// one started when the next item doesn't fit the width, or down columns, a new one started when it doesn't fit the
/// height. An item is never split: at a page break, the whole line, or the next column, goes to the next page.
/// </summary>
internal static class FlowLayout
{
	/// <summary>
	/// Lays a panel flowing horizontally out: each item at its width, a line of as many as fit, each line as tall as its
	/// tallest item.
	/// </summary>
	/// <param name="panel">The panel.</param>
	/// <param name="region">Its space.</param>
	/// <param name="resume">The first item, as a previous page's result gave, or <see langword="null"/> to
	/// start.</param>
	/// <param name="context">The layout's state.</param>
	/// <returns>How it went.</returns>
	/// <exception cref="DocumentLayoutException">An item is wider than the panel.</exception>
	internal static LayoutResult LayoutHorizontally(PanelElement panel, LayoutRegion region, object? resume, LayoutContext context)
	{
		int first = resume is FlowResume from ? from.Index : 0;
		double used = 0;
		double width = 0;
		bool placed = false;

		while (first < panel.Items.Count)
		{
			double gap = placed ? panel.LineSpacing.Points : 0;
			double most = FlowLayout.TallestItem(region, placed);
			List<double> widths = FlowLayout.FillLine(panel, first, region, most, context);
			double[] heights = widths.Select((itemWidth, offset) => FlowLayout.HeightOf(panel.Items[first + offset], itemWidth, region, most, context)).ToArray();
			double height = heights.Max();

			if (height > region.MaxHeight - used - gap + ElementLayout.Tolerance)
			{
				int tallest = Array.IndexOf(heights, height);

				return FlowLayout.Stop(panel.Items[first + tallest], widths[tallest], first, placed, used, width, region, context);
			}

			double x = 0;

			for (int offset = 0; offset < widths.Count; offset++)
			{
				LayoutRegion drawing = new LayoutRegion(region.X + x, region.Y + used + gap, FlowLayout.Roomy(widths[offset], region), Math.Min(most, height), height, false, false);
				ElementLayout.Layout(panel.Items[first + offset].Content, drawing, null, context);
				x += widths[offset] + panel.Spacing.Points;
			}

			used += gap + height;
			width = Math.Max(width, x - panel.Spacing.Points);
			first += widths.Count;
			placed = true;
		}

		return LayoutResult.Complete(used, Math.Min(width, region.Width));
	}

	/// <summary>
	/// Lays a panel flowing vertically out: items down a column of as many as fit the height, each column as wide as its
	/// widest item, as many columns as fit the width.
	/// </summary>
	/// <param name="panel">The panel.</param>
	/// <param name="region">Its space.</param>
	/// <param name="resume">The first item, as a previous page's result gave, or <see langword="null"/> to
	/// start.</param>
	/// <param name="context">The layout's state.</param>
	/// <returns>How it went.</returns>
	/// <exception cref="DocumentLayoutException">An item is wider than the panel.</exception>
	internal static LayoutResult LayoutVertically(PanelElement panel, LayoutRegion region, object? resume, LayoutContext context)
	{
		int first = resume is FlowResume from ? from.Index : 0;
		double used = 0;
		double height = 0;
		bool placed = false;

		while (first < panel.Items.Count)
		{
			double gap = placed ? panel.LineSpacing.Points : 0;
			double most = FlowLayout.TallestItem(region, placed);
			(double width, IReadOnlyList<double> heights) = FlowLayout.FillColumn(panel, first, region, region.Width - used - gap, most, context);

			if (heights.Count == 0)
			{
				return FlowLayout.Stop(panel.Items[first], FlowLayout.WidthOf(panel, panel.Items[first], region, most, context), first, placed, height, used, region, context);
			}

			double y = 0;

			for (int offset = 0; offset < heights.Count; offset++)
			{
				PanelItem item = panel.Items[first + offset];
				LayoutRegion drawing = new LayoutRegion(region.X + used + gap, region.Y + y, FlowLayout.Roomy(FlowLayout.InColumn(item, width), region), most, 0, false, false);
				ElementLayout.Layout(item.Content, drawing, null, context);
				y += heights[offset] + panel.Spacing.Points;
			}

			used += gap + width;
			height = Math.Max(height, y - panel.Spacing.Points);
			first += heights.Count;
			placed = true;
		}

		return LayoutResult.Complete(height, Math.Min(used, region.Width));
	}

	/// <summary>
	/// Finds how many items go on a line, at least one, and how wide each is.
	/// </summary>
	private static List<double> FillLine(PanelElement panel, int first, LayoutRegion region, double most, LayoutContext context)
	{
		List<double> widths = new List<double>();
		double used = 0;

		for (int index = first; index < panel.Items.Count; index++)
		{
			double width = FlowLayout.WidthOf(panel, panel.Items[index], region, most, context);
			double gap = widths.Count > 0 ? panel.Spacing.Points : 0;

			if (widths.Count > 0 && used + gap + width > region.Width + ElementLayout.Tolerance)
			{
				break;
			}

			widths.Add(width);
			used += gap + width;
		}

		return widths;
	}

	/// <summary>
	/// Finds how many items go down a column, none when the next fits neither its height nor the width left, and the
	/// height of each. An item with no width of its own takes the column's, so one that widens the column has those
	/// before it measured again.
	/// </summary>
	/// <remarks>
	/// Each item's own width is measured once, and the column's length found by trying twice as many items each time
	/// until they don't fit, then halving the difference: measuring the column again for each item that widens it
	/// would make work that grows with the square of the items.
	/// </remarks>
	private static (double Width, IReadOnlyList<double> Heights) FillColumn(PanelElement panel, int first, LayoutRegion region, double room, double most, LayoutContext context)
	{
		int left = panel.Items.Count - first;
		List<double> widest = new List<double>();
		Dictionary<(int Index, double Width), double> measured = new Dictionary<(int Index, double Width), double>();

		// The column's width with the first count items in it
		double widthFor(int count)
		{
			while (widest.Count < count)
			{
				double own = FlowLayout.NaturalWidth(panel.Items[first + widest.Count], region, most, context);
				widest.Add(widest.Count == 0 ? own : Math.Max(widest[^1], own));
			}

			return widest[count - 1];
		}

		// The heights of the first count items in their column, or null if they don't fit its width or height
		List<double>? heightsFor(int count)
		{
			double width = widthFor(count);

			if (width > room + ElementLayout.Tolerance)
			{
				return null;
			}

			List<double> heights = new List<double>(count);
			double total = panel.Spacing.Points * (count - 1);

			for (int offset = 0; offset < count; offset++)
			{
				double inColumn = FlowLayout.InColumn(panel.Items[first + offset], width);

				if (!measured.TryGetValue((offset, inColumn), out double height))
				{
					height = FlowLayout.HeightOf(panel.Items[first + offset], inColumn, region, most, context);
					measured.Add((offset, inColumn), height);
				}

				heights.Add(height);
				total += height;

				if (total > region.MaxHeight + ElementLayout.Tolerance)
				{
					return null;
				}
			}

			return heights;
		}

		if (left == 0 || heightsFor(1) is not List<double> fitting)
		{
			return (0, []);
		}

		int good = 1;
		int bad = left + 1;

		for (int trying = 2; good < left; trying = Math.Min(left, good * 2))
		{
			if (heightsFor(trying) is List<double> heights)
			{
				(good, fitting) = (trying, heights);
			}
			else
			{
				bad = trying;

				break;
			}
		}

		while (bad - good > 1)
		{
			int trying = good + ((bad - good) / 2);

			if (heightsFor(trying) is List<double> heights)
			{
				(good, fitting) = (trying, heights);
			}
			else
			{
				bad = trying;
			}
		}

		return (widthFor(good), fitting);
	}

	/// <summary>
	/// Gets an item's width, as <see cref="WidthOf"/> does, but one wider than the panel as more than any column has
	/// room for rather than refused: the item is refused when it's the next to be placed, as before.
	/// </summary>
	private static double NaturalWidth(PanelItem item, LayoutRegion region, double most, LayoutContext context)
	{
		if (item.Width is { Sizing: ItemSizing.Fixed } width)
		{
			return width.FixedWidth.Points > region.Width + ElementLayout.Tolerance ? double.PositiveInfinity : width.FixedWidth.Points;
		}

		return Math.Min(region.Width, ElementLayout.Measure(item.Content, new LayoutRegion(region.X, region.Y, region.Width, most, 0, false, false), null, context).Width);
	}

	/// <summary>
	/// Ends the flow where the next line or column doesn't fit: on the next page where there can be one, or, in a space
	/// that can't continue there, cut at what's placed.
	/// </summary>
	private static LayoutResult Stop(PanelItem item, double itemWidth, int index, bool placed, double height, double width, LayoutRegion region, LayoutContext context)
	{
		if (!region.CanSplit)
		{
			return LayoutResult.Complete(height, Math.Min(width, region.Width));
		}

		if (placed)
		{
			return LayoutResult.Partial(height, Math.Min(width, region.Width), new FlowResume(index));
		}

		// On a page of its own it still doesn't fit: the message names the item, not the panel
		if (region.IsTopOfPage)
		{
			context.TooLarge ??= (item.Content, FlowLayout.Roomy(itemWidth, region));
		}

		return LayoutResult.NothingFits;
	}

	/// <summary>
	/// Gets the most height an item may take: any, so that one that doesn't fit is found, but for the first in a space
	/// that can't continue on another page, which is cut to it, as a horizontal stack's items are.
	/// </summary>
	private static double TallestItem(LayoutRegion region, bool placed)
	{
		return region.CanSplit || placed ? double.PositiveInfinity : region.MaxHeight;
	}

	/// <summary>
	/// Gets an item's width: its own, or what its content needs, up to the panel's.
	/// </summary>
	private static double WidthOf(PanelElement panel, PanelItem item, LayoutRegion region, double most, LayoutContext context)
	{
		if (item.Width is { Sizing: ItemSizing.Fixed } width)
		{
			if (width.FixedWidth.Points > region.Width + ElementLayout.Tolerance)
			{
				throw new DocumentLayoutException(ExceptionMessages.FormatLayoutTooWide(ElementDescriber.Describe(panel), width.FixedWidth, Length.FromPoints(region.Width)));
			}

			return width.FixedWidth.Points;
		}

		return Math.Min(region.Width, ElementLayout.Measure(item.Content, new LayoutRegion(region.X, region.Y, region.Width, most, 0, false, false), null, context).Width);
	}

	/// <summary>
	/// Gets an item's width in a column: its own, or the column's.
	/// </summary>
	private static double InColumn(PanelItem item, double column)
	{
		return item.Width is { Sizing: ItemSizing.Fixed } width ? width.FixedWidth.Points : column;
	}

	/// <summary>
	/// Measures an item's height at a width.
	/// </summary>
	private static double HeightOf(PanelItem item, double width, LayoutRegion region, double most, LayoutContext context)
	{
		return ElementLayout.Measure(item.Content, new LayoutRegion(region.X, region.Y, FlowLayout.Roomy(width, region), most, 0, false, false), null, context).Height;
	}

	/// <summary>
	/// Gives a width the little more that keeps text measured at it from wrapping again for rounding.
	/// </summary>
	private static double Roomy(double width, LayoutRegion region)
	{
		return Math.Min(region.Width, width + ElementLayout.Tolerance);
	}

	/// <summary>
	/// Where a flow carries on.
	/// </summary>
	/// <param name="Index">Its first item not yet placed.</param>
	private sealed record FlowResume(int Index);
}
