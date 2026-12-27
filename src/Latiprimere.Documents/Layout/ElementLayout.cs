using Latiprimere.Documents.Elements;
using Latiprimere.Documents.Resources;
using Latiprimere.Documents.Text;

namespace Latiprimere.Documents.Layout;

/// <summary>
/// Lays elements out (ADR 0078, D1): each is given a space, places as much of itself as fits, adding its draw
/// commands to the page, and says whether it is complete, placed in part with a point to carry on from, or doesn't
/// fit at all, in which case it adds nothing.
/// </summary>
internal static class ElementLayout
{
	/// <summary>How far a sum of lengths may overrun, in points, for rounding.</summary>
	internal const double Tolerance = 1e-6;

	/// <summary>
	/// Lays an element out.
	/// </summary>
	/// <param name="element">The element.</param>
	/// <param name="region">Its space.</param>
	/// <param name="resume">Where to carry on from, as a previous page's result gave, or <see langword="null"/> to
	/// start.</param>
	/// <param name="context">The layout's state.</param>
	/// <returns>How it went.</returns>
	/// <exception cref="DocumentLayoutException">The element is wider than its space.</exception>
	internal static LayoutResult Layout(DocumentElement element, LayoutRegion region, object? resume, LayoutContext context)
	{
		context.CountStep();

		LayoutResult result = element switch
		{
			PanelElement panel                => ElementLayout.LayoutPanel(panel, region, resume, context),
			TableElement table                => TableLayout.Layout(table, region, resume, context),
			TextElement text                  => ElementLayout.LayoutText(text, region, resume, context),
			ImageElement image                => ShapeLayout.LayoutImage(image, region, context),
			BarcodeElement barcode            => BarcodeLayout.Layout(barcode, region, context),
			LineElement line                  => ShapeLayout.LayoutLine(line, region, context),
			ShapeElement shape                => ShapeLayout.LayoutShape(shape, region, context),
			SpacerElement spacer              => LayoutResult.Complete(Math.Min(spacer.Height.Points, Math.Max(0, region.MaxHeight)), spacer.Width.Points),
			PageBreakElement                  => LayoutResult.Complete(0, 0),
			PaddingElement padding            => ElementLayout.LayoutInset(padding.Content, padding.Padding, region, resume, context),
			BorderElement border              => ElementLayout.LayoutBorder(border, region, resume, context),
			BackgroundElement background      => ElementLayout.LayoutBackground(background, region, resume, context),
			AlignElement align                => ElementLayout.LayoutAlign(align, region, resume, context),
			SizeElement size                  => ElementLayout.LayoutSize(size, region, resume, context),
			KeepTogetherElement keep          => ElementLayout.LayoutKeepTogether(keep, region, resume, context),
			ShowOnceElement once              => context.IsRepeat ? LayoutResult.Complete(0, 0) : ElementLayout.Layout(once.Content, region, resume, context),
			DefaultTextStyleElement styled    => ElementLayout.LayoutStyled(styled, region, resume, context),
			_                                 => throw new NotSupportedException(element.GetType().Name),
		};

		// The innermost element that can't go anywhere, for the message
		if (result.Status == LayoutStatus.NothingFits && region.IsTopOfPage && region.CanSplit)
		{
			context.TooLarge ??= (element, region.Width);
		}

		// Where it landed, for the designer; dropped with the rest when a measurement is rolled back
		if (context.MarksElements && result.Status != LayoutStatus.NothingFits)
		{
			// A size element with a width is as wide as that, whatever space it's given
			double width = element is SizeElement { Width: Length fixedWidth }
			    ? fixedWidth.Points
				: double.IsFinite(region.Width) ? region.Width : result.Width;

			// A panel is as tall as it's stretched to, such as by a least height or its row, so its blank space is its own
			double height = element is PanelElement && result.Status == LayoutStatus.Complete
				? Math.Max(result.Height, Math.Min(region.MinHeight, region.MaxHeight))
				: result.Height;

			context.Commands.Add(new ElementMark(element, region.X, region.Y, width, height));
		}

		return result;
	}

	/// <summary>
	/// Lays an element out to measure it, then takes its draw commands back.
	/// </summary>
	/// <param name="element">The element.</param>
	/// <param name="region">Its space.</param>
	/// <param name="resume">Where to carry on from.</param>
	/// <param name="context">The layout's state.</param>
	/// <returns>How it went.</returns>
	internal static LayoutResult Measure(DocumentElement element, LayoutRegion region, object? resume, LayoutContext context)
	{
		int mark = context.Mark;
		(DocumentElement Element, double Width)? tooLarge = context.TooLarge;
		LayoutResult result = ElementLayout.Layout(element, region, resume, context);
		context.Rollback(mark);
		context.TooLarge = tooLarge;

		return result;
	}

	/// <summary>
	/// Lays a panel out as its mode says (ADR 0078, D1 as amended on 2026-12-20, one Panel, with modes).
	/// </summary>
	private static LayoutResult LayoutPanel(PanelElement panel, LayoutRegion region, object? resume, LayoutContext context)
	{
		return panel.Mode switch
		{
			PanelMode.StackHorizontally => ElementLayout.LayoutAcross(panel, region, context),
			PanelMode.Absolute          => ElementLayout.LayoutAbsolute(panel, region, context),
			PanelMode.FlowHorizontally  => FlowLayout.LayoutHorizontally(panel, region, resume, context),
			PanelMode.FlowVertically    => FlowLayout.LayoutVertically(panel, region, resume, context),
			_                           => ElementLayout.LayoutDown(panel, region, resume, context),
		};
	}

	/// <summary>
	/// Lays a panel stacked vertically out: its items one under another, until one doesn't fit, where it splits.
	/// </summary>
	private static LayoutResult LayoutDown(PanelElement panel, LayoutRegion region, object? resume, LayoutContext context)
	{
		StackResume? from = resume as StackResume;
		int index = from?.Index ?? 0;
		object? childResume = from?.Child;
		double spacing = panel.Spacing.Points;
		double used = 0;
		double width = 0;
		bool placed = false;

		for (; index < panel.Items.Count; index++, childResume = null)
		{
			DocumentElement child = panel.Items[index].Content;

			if (child is PageBreakElement)
			{
				if (region.CanSplit)
				{
					return LayoutResult.Partial(used, width, new StackResume(index + 1, null));
				}

				continue;
			}

			double gap = placed ? spacing : 0;
			double room = region.MaxHeight - used - gap;
			int mark = context.Mark;
			LayoutResult result = room < -ElementLayout.Tolerance
				? LayoutResult.NothingFits
				: ElementLayout.Layout(child, region with { Y = region.Y + used + gap, MaxHeight = Math.Max(0, room), MinHeight = 0, IsTopOfPage = region.IsTopOfPage && used + gap <= ElementLayout.Tolerance }, childResume, context);

			switch (result.Status)
			{
				case LayoutStatus.Complete:
					used += gap + result.Height;
					width = Math.Max(width, result.Width);
					placed = true;
					break;

				case LayoutStatus.Partial:
					used += gap + result.Height;
					width = Math.Max(width, result.Width);

					return LayoutResult.Partial(used, width, new StackResume(index, result.Resume));

				default:
					context.Rollback(mark);

					// In a space that can't continue on another page, the panel is cut at its last whole item
					if (!region.CanSplit)
					{
						return LayoutResult.Complete(used, width);
					}

					return placed ? LayoutResult.Partial(used, width, new StackResume(index, childResume)) : LayoutResult.NothingFits;
			}
		}

		return LayoutResult.Complete(used, width);
	}

	/// <summary>
	/// Lays a panel stacked horizontally out: widths for its items, then each item in its space, all as tall as the
	/// tallest.
	/// </summary>
	private static LayoutResult LayoutAcross(PanelElement panel, LayoutRegion region, LayoutContext context)
	{
		IReadOnlyList<PanelItem> items = panel.Items;

		if (items.Count == 0)
		{
			return LayoutResult.Complete(0, 0);
		}

		// An item with no width of its own has a share of 1
		ItemWidth[] sizes = items.Select(item => item.Width ?? ItemWidth.Relative(1)).ToArray();
		double spacing = panel.Spacing.Points * (items.Count - 1);
		double childMax = region.CanSplit ? double.PositiveInfinity : region.MaxHeight;
		double[] widths = new double[items.Count];
		double fixedWidth = sizes.Where(size => size.Sizing == ItemSizing.Fixed).Sum(size => size.FixedWidth.Points);

		if (fixedWidth + spacing > region.Width + ElementLayout.Tolerance)
		{
			throw new DocumentLayoutException(ExceptionMessages.FormatLayoutTooWide(ElementDescriber.Describe(panel), Length.FromPoints(fixedWidth + spacing), Length.FromPoints(region.Width)));
		}

		// Fixed items take their widths, automatic ones what their content needs of what's left, relative ones shares
		// of the rest
		double left = region.Width - fixedWidth - spacing;

		for (int index = 0; index < items.Count; index++)
		{
			if (sizes[index].Sizing == ItemSizing.Fixed)
			{
				widths[index] = sizes[index].FixedWidth.Points;
			}
			else if (sizes[index].Sizing == ItemSizing.Auto)
			{
				LayoutRegion measuring = new LayoutRegion(region.X, region.Y, Math.Max(0, left), childMax, 0, false, false);
				widths[index] = Math.Min(Math.Max(0, left), ElementLayout.Measure(items[index].Content, measuring, null, context).Width + ElementLayout.Tolerance);
				left -= widths[index];
			}
		}

		double shares = sizes.Where(size => size.Sizing == ItemSizing.Relative).Sum(size => size.Share);

		for (int index = 0; index < items.Count; index++)
		{
			if (sizes[index].Sizing == ItemSizing.Relative)
			{
				widths[index] = Math.Max(0, left) * sizes[index].Share / shares;
			}
		}

		// Measure each item, then draw it as tall as the tallest
		double height = 0;
		double x = region.X;
		double[] lefts = new double[items.Count];

		for (int index = 0; index < items.Count; index++)
		{
			lefts[index] = x;
			LayoutRegion measuring = new LayoutRegion(x, region.Y, widths[index], childMax, 0, false, false);
			height = Math.Max(height, ElementLayout.Measure(items[index].Content, measuring, null, context).Height);
			x += widths[index] + panel.Spacing.Points;
		}

		if (height > region.MaxHeight + ElementLayout.Tolerance)
		{
			return LayoutResult.NothingFits;
		}

		height = Math.Min(Math.Max(height, region.MinHeight), Math.Max(height, region.MaxHeight));
		double natural = spacing;

		for (int index = 0; index < items.Count; index++)
		{
			LayoutRegion drawing = new LayoutRegion(lefts[index], region.Y, widths[index], Math.Min(childMax, height), height, false, false);
			LayoutResult result = ElementLayout.Layout(items[index].Content, drawing, null, context);
			natural += sizes[index].Sizing == ItemSizing.Fixed ? widths[index] : result.Width;
		}

		return LayoutResult.Complete(height, Math.Min(natural, region.Width));
	}

	/// <summary>
	/// Lays a panel of items placed absolutely out: each measured at its position, the panel's height found from them,
	/// then each drawn in order, the last on top, those that fill the panel covering all of it.
	/// </summary>
	private static LayoutResult LayoutAbsolute(PanelElement panel, LayoutRegion region, LayoutContext context)
	{
		double width = region.Width;
		double open = region.CanSplit ? double.PositiveInfinity : region.MaxHeight;
		double bottom = 0;

		// Where each item goes, and how far down it reaches
		(double X, double Y, double Width, double MaxHeight, double MinHeight)[] places = new (double, double, double, double, double)[panel.Items.Count];

		for (int index = 0; index < panel.Items.Count; index++)
		{
			PanelItem item = panel.Items[index];

			if (item.Fill)
			{
				LayoutRegion covering = new LayoutRegion(region.X, region.Y, width, open, 0, false, false);
				bottom = Math.Max(bottom, ElementLayout.Measure(item.Content, covering, null, context).Height);

				continue;
			}

			double x = item.X?.Points ?? 0;
			double y = item.Y?.Points ?? 0;
			double room = Math.Max(0, width - x);
			double maxHeight = item.Height?.Points ?? Math.Max(0, open - y);
			double itemWidth = item.Width switch
			{
				{ Sizing: ItemSizing.Fixed } fixedWidth => fixedWidth.FixedWidth.Points,
				{ Sizing: ItemSizing.Auto } => Math.Min(room, ElementLayout.Measure(item.Content, new LayoutRegion(region.X + x, region.Y + y, room, maxHeight, 0, false, false), null, context).Width + ElementLayout.Tolerance),
				_ => room,
			};

			places[index] = (x, y, itemWidth, maxHeight, item.Height?.Points ?? 0);
			LayoutResult measured = ElementLayout.Measure(item.Content, new LayoutRegion(region.X + x, region.Y + y, itemWidth, maxHeight, item.Height?.Points ?? 0, false, false), null, context);
			bottom = Math.Max(bottom, y + (item.Height?.Points ?? measured.Height));
		}

		double height = Math.Max(bottom, Math.Min(region.MinHeight, region.MaxHeight));

		if (bottom > region.MaxHeight + ElementLayout.Tolerance)
		{
			return LayoutResult.NothingFits;
		}

		for (int index = 0; index < panel.Items.Count; index++)
		{
			PanelItem item = panel.Items[index];
			(double x, double y, double itemWidth, double maxHeight, double minHeight) = places[index];

			LayoutRegion placing = item.Fill
				? new LayoutRegion(region.X, region.Y, width, height, height, false, false)
				: new LayoutRegion(region.X + x, region.Y + y, itemWidth, maxHeight, minHeight, false, false);

			ElementLayout.Layout(item.Content, placing, null, context);
		}

		return LayoutResult.Complete(height, width);
	}

	/// <summary>
	/// Lays a paragraph out: as many of its lines as fit, keeping its rule for lines at a page break where it splits,
	/// or cut at its last whole line where it can't.
	/// </summary>
	private static LayoutResult LayoutText(TextElement text, LayoutRegion region, object? resume, LayoutContext context)
	{
		int start = resume is TextResume from ? from.Line : 0;
		TextBlock block = context.GetBlock(text, region.Width);
		IReadOnlyList<TextLine> lines = block.Lines;
		int remaining = lines.Count - start;
		int fitting = 0;
		double height = 0;

		while (fitting < remaining && height + lines[start + fitting].Height <= region.MaxHeight + ElementLayout.Tolerance)
		{
			height += lines[start + fitting].Height;
			fitting++;
		}

		if (fitting == remaining)
		{
			return ElementLayout.DrawLines(text, lines, start, fitting, region, context, LayoutResult.Complete);
		}

		if (!region.CanSplit)
		{
			// Cut at the last whole line, ending it with an ellipsis if asked
			List<TextLine> kept = lines.Skip(start).Take(fitting).ToList();

			if (text.Ellipsis && kept.Count > 0)
			{
				kept[^1] = TextLayout.Ellipsize(kept[^1], region.Width);
			}

			return ElementLayout.DrawLines(text, kept, 0, kept.Count, region, context, LayoutResult.Complete);
		}

		int least = text.MinimumLinesAtPageBreak;

		if (!region.IsTopOfPage)
		{
			// Too few lines left at the bottom, or carried to the top: move it all
			fitting = Math.Min(fitting, remaining - least);

			if (fitting < least)
			{
				return LayoutResult.NothingFits;
			}
		}
		else if (fitting == 0)
		{
			return LayoutResult.NothingFits;
		}
		else if (remaining - fitting < least && remaining - least >= 1)
		{
			fitting = Math.Min(fitting, remaining - least);
		}

		return ElementLayout.DrawLines(text, lines, start, fitting, region, context, (placed, width) => LayoutResult.Partial(placed, width, new TextResume(start + fitting)));
	}

	/// <summary>
	/// Draws some of a paragraph's lines.
	/// </summary>
	private static LayoutResult DrawLines(TextElement text, IReadOnlyList<TextLine> lines, int start, int count, LayoutRegion region, LayoutContext context, Func<double, double, LayoutResult> result)
	{
		List<TextLine> drawn = lines.Skip(start).Take(count).ToList();
		TextBlock block = new TextBlock(drawn);

		if (drawn.Count > 0)
		{
			context.Commands.Add(new TextCommand(block, region.X, region.Y, region.Width, text.Alignment));
		}

		return result(block.Height, block.Width);
	}

	/// <summary>
	/// Lays an element out inside insets on each side, as padding, a border or a table's cell leaves.
	/// </summary>
	/// <param name="content">The element.</param>
	/// <param name="insets">The insets.</param>
	/// <param name="region">The space they are inside.</param>
	/// <param name="resume">Where the element carries on from.</param>
	/// <param name="context">The layout's state.</param>
	/// <returns>How it went, the insets included.</returns>
	internal static LayoutResult LayoutInset(DocumentElement content, Edges insets, LayoutRegion region, object? resume, LayoutContext context)
	{
		double left = insets.Left.Points;
		double top = insets.Top.Points;
		double horizontal = insets.Horizontal.Points;
		double vertical = insets.Vertical.Points;

		if (region.MaxHeight - vertical < -ElementLayout.Tolerance)
		{
			return LayoutResult.NothingFits;
		}

		LayoutRegion inner = region with
		{
			X = region.X + left,
			Y = region.Y + top,
			Width = Math.Max(0, region.Width - horizontal),
			MaxHeight = Math.Max(0, region.MaxHeight - vertical),
			MinHeight = Math.Max(0, region.MinHeight - vertical),
		};
		LayoutResult result = ElementLayout.Layout(content, inner, resume, context);

		return result.Status == LayoutStatus.NothingFits ? result : result with { Height = result.Height + vertical, Width = result.Width + horizontal };
	}

	/// <summary>
	/// Lays an element out inside its border, then draws the border's four sides over its space.
	/// </summary>
	private static LayoutResult LayoutBorder(BorderElement border, LayoutRegion region, object? resume, LayoutContext context)
	{
		LayoutResult result = ElementLayout.LayoutInset(border.Content, border.Thickness, region, resume, context);

		if (result.Status == LayoutStatus.NothingFits)
		{
			return result;
		}

		double height = Math.Max(result.Height, Math.Min(region.MinHeight, region.MaxHeight));
		double left = border.Thickness.Left.Points;
		double top = border.Thickness.Top.Points;
		double right = border.Thickness.Right.Points;
		double bottom = border.Thickness.Bottom.Points;

		ElementLayout.Fill(context, region.X, region.Y, region.Width, top, border.Color);
		ElementLayout.Fill(context, region.X, region.Y + height - bottom, region.Width, bottom, border.Color);
		ElementLayout.Fill(context, region.X, region.Y + top, left, height - top - bottom, border.Color);
		ElementLayout.Fill(context, region.X + region.Width - right, region.Y + top, right, height - top - bottom, border.Color);

		return result with { Height = height };
	}

	/// <summary>
	/// Lays an element out, then puts its background underneath it, as wide as its space.
	/// </summary>
	private static LayoutResult LayoutBackground(BackgroundElement background, LayoutRegion region, object? resume, LayoutContext context)
	{
		int mark = context.Mark;
		LayoutResult result = ElementLayout.Layout(background.Content, region, resume, context);

		if (result.Status == LayoutStatus.NothingFits)
		{
			return result;
		}

		double height = Math.Max(result.Height, Math.Min(region.MinHeight, region.MaxHeight));

		if (region.Width > 0 && height > 0)
		{
			context.Commands.Insert(mark, new FillCommand(region.X, region.Y, region.Width, height, background.Color));
		}

		return result with { Height = height };
	}

	/// <summary>
	/// Lays an element out in the width its content needs, placed across its space, and down a space taller than it.
	/// </summary>
	private static LayoutResult LayoutAlign(AlignElement align, LayoutRegion region, object? resume, LayoutContext context)
	{
		LayoutRegion placed = region;

		if (align.Horizontal is HorizontalAlignment horizontal)
		{
			LayoutResult measured = ElementLayout.Measure(align.Content, region, resume, context);

			if (measured.Status == LayoutStatus.NothingFits)
			{
				return measured;
			}

			double width = Math.Min(region.Width, measured.Width + ElementLayout.Tolerance);
			double spare = region.Width - width;
			placed = placed with { X = region.X + (horizontal == HorizontalAlignment.Center ? spare / 2 : horizontal == HorizontalAlignment.Right ? spare : 0), Width = width };
		}

		double offset = 0;

		if (align.Vertical is VerticalAlignment vertical and not VerticalAlignment.Top && region.MinHeight > 0)
		{
			LayoutResult measured = ElementLayout.Measure(align.Content, placed with { MinHeight = 0 }, resume, context);

			if (measured.Status == LayoutStatus.NothingFits)
			{
				return measured;
			}

			double spare = Math.Max(0, Math.Min(region.MinHeight, region.MaxHeight) - measured.Height);
			offset = vertical == VerticalAlignment.Middle ? spare / 2 : spare;
			placed = placed with { Y = region.Y + offset, MaxHeight = region.MaxHeight - offset, MinHeight = 0 };
		}

		LayoutResult result = ElementLayout.Layout(align.Content, placed, resume, context);

		return result.Status == LayoutStatus.NothingFits ? result : result with { Height = result.Height + offset };
	}

	/// <summary>
	/// Lays an element out in a box of a fixed size, or between a minimum and a maximum.
	/// </summary>
	private static LayoutResult LayoutSize(SizeElement size, LayoutRegion region, object? resume, LayoutContext context)
	{
		double width;

		if (size.Width is Length fixedWidth)
		{
			width = fixedWidth.Points;
		}
		else
		{
			width = Math.Min(region.Width, size.MaxWidth?.Points ?? double.PositiveInfinity);
			width = Math.Max(width, size.MinWidth?.Points ?? 0);
		}

		if (width > region.Width + ElementLayout.Tolerance)
		{
			throw new DocumentLayoutException(ExceptionMessages.FormatLayoutTooWide(ElementDescriber.Describe(size), Length.FromPoints(width), Length.FromPoints(region.Width)));
		}

		double minHeight = size.MinHeight?.Points ?? 0;
		LayoutRegion inner = region with { Width = width };

		if (size.Height is null && size.MaxHeight is null)
		{
			// Only a minimum height: the box can still split
			int mark = context.Mark;
			LayoutResult flowing = ElementLayout.Layout(size.Content, inner with { MinHeight = Math.Max(region.MinHeight, minHeight) }, resume, context);

			if (flowing.Status == LayoutStatus.Complete && minHeight > region.MaxHeight + ElementLayout.Tolerance)
			{
				context.Rollback(mark);

				return LayoutResult.NothingFits;
			}

			double flowingHeight = flowing.Status == LayoutStatus.Complete ? Math.Max(flowing.Height, minHeight) : flowing.Height;

			return flowing.Status == LayoutStatus.NothingFits ? flowing : flowing with { Height = flowingHeight, Width = ElementLayout.NaturalWidth(size, flowing.Width, width) };
		}

		// A fixed or largest height: the box is placed whole, and what it holds can't go past it
		double limit = size.Height?.Points ?? size.MaxHeight!.Value.Points;
		int start = context.Mark;
		double stretch = Math.Min(limit, size.Height?.Points ?? Math.Max(minHeight, region.MinHeight));
		LayoutResult result = ElementLayout.Layout(size.Content, inner with { MaxHeight = limit, MinHeight = stretch, CanSplit = false, IsTopOfPage = false }, null, context);
		double contentHeight = result.Status == LayoutStatus.NothingFits ? 0 : result.Height;
		double height = size.Height?.Points ?? Math.Min(limit, Math.Max(contentHeight, minHeight));

		if (height > region.MaxHeight + ElementLayout.Tolerance)
		{
			context.Rollback(start);

			return LayoutResult.NothingFits;
		}

		return LayoutResult.Complete(height, ElementLayout.NaturalWidth(size, result.Width, width));
	}

	/// <summary>
	/// Gets the width a box's content needs, within its limits.
	/// </summary>
	private static double NaturalWidth(SizeElement size, double contentWidth, double width)
	{
		if (size.Width is not null)
		{
			return width;
		}

		double natural = Math.Min(contentWidth, size.MaxWidth?.Points ?? double.PositiveInfinity);

		return Math.Min(width, Math.Max(natural, size.MinWidth?.Points ?? 0));
	}

	/// <summary>
	/// Lays an element out whole, or not at all, unless it starts a page, where it splits as it would anyway.
	/// </summary>
	private static LayoutResult LayoutKeepTogether(KeepTogetherElement keep, LayoutRegion region, object? resume, LayoutContext context)
	{
		if (!region.CanSplit || region.IsTopOfPage || resume is not null)
		{
			return ElementLayout.Layout(keep.Content, region, resume, context);
		}

		int mark = context.Mark;
		LayoutResult result = ElementLayout.Layout(keep.Content, region, null, context);

		if (result.Status != LayoutStatus.Complete)
		{
			context.Rollback(mark);

			return LayoutResult.NothingFits;
		}

		return result;
	}

	/// <summary>
	/// Lays an element out with a text style for the runs inside it that give none.
	/// </summary>
	private static LayoutResult LayoutStyled(DefaultTextStyleElement styled, LayoutRegion region, object? resume, LayoutContext context)
	{
		TextStyle saved = context.DefaultStyle;
		context.DefaultStyle = styled.Style;

		try
		{
			return ElementLayout.Layout(styled.Content, region, resume, context);
		}
		finally
		{
			context.DefaultStyle = saved;
		}
	}

	/// <summary>
	/// Adds a side of a border, if it has any size.
	/// </summary>
	private static void Fill(LayoutContext context, double x, double y, double width, double height, Color color)
	{
		if (width > 0 && height > 0)
		{
			context.Commands.Add(new FillCommand(x, y, width, height, color) { IsLine = true });
		}
	}

	/// <summary>
	/// Where a column carries on: its element, and where that element carries on.
	/// </summary>
	/// <param name="Index">The element's index.</param>
	/// <param name="Child">Where it carries on, or <see langword="null"/> to start it.</param>
	private sealed record StackResume(int Index, object? Child);

	/// <summary>
	/// Where a paragraph carries on.
	/// </summary>
	/// <param name="Line">Its first line not yet placed.</param>
	private sealed record TextResume(int Line);
}
