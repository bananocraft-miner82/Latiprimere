using Latiprimere.Documents.Elements;
using Latiprimere.Documents.Layout;
using Latiprimere.Documents.Text;

namespace Latiprimere.Documents.Rendering;

/// <summary>
/// Makes a laid-out page's draw commands ones that render as a printer's dots (ADR 0090, D3): lines, areas and barcodes
/// on whole dots, and every colour but an image's black or white. Text and images stay where they are.
/// </summary>
/// <param name="dot">The size of a dot, in points.</param>
internal sealed class DotSnapper(double dot)
{
	/// <summary>
	/// How far inside its dots a rectangle is drawn, in dots. PDFium rounds a rectangle's edges outwards, so one drawn
	/// exactly to the edges of its dots can gain one either side; drawn inside them, it fills just the dots it's in.
	/// </summary>
	private const double Inset = 0.25;

	/// <summary>The grey from which text and lines are white: only the palest, so that grey text still prints.</summary>
	private const int PaleInk = 192;

	/// <summary>The grey from which an area is white, so that pale stripes don't hide the text on them.</summary>
	private const int PaleArea = 128;

	/// <summary>
	/// Makes a page's commands render as dots.
	/// </summary>
	/// <param name="page">The page, laid out.</param>
	/// <returns>The page to write and render.</returns>
	internal PageLayout Snap(PageLayout page)
	{
		return page with { Commands = page.Commands.SelectMany(this.Snap).ToList() };
	}

	/// <summary>
	/// Gives black or white for a colour, whichever is meant.
	/// </summary>
	/// <param name="color">The colour.</param>
	/// <param name="pale">The grey from which it is white.</param>
	/// <returns>Black or white.</returns>
	private static Color ToInk(Color color, int pale)
	{
		// The weights MonochromeImage uses for grey from colour
		int grey = ((77 * color.Red) + (150 * color.Green) + (29 * color.Blue) + 128) >> 8;

		return grey < pale ? Color.Black : Color.White;
	}

	/// <summary>
	/// Makes a command render as dots.
	/// </summary>
	private IEnumerable<DrawCommand> Snap(DrawCommand command)
	{
		return command switch
		{
			TextCommand text       => [text with { Block = DotSnapper.ToInk(text.Block) }],
			FillCommand fill       => [this.SnapFill(fill)],
			BarcodeCommand barcode => this.SnapBarcode(barcode),
			LineCommand line       => this.SnapLine(line),
			ShapeCommand shape     => this.SnapShape(shape),
			_                      => [command]
		};
	}

	/// <summary>
	/// Makes text black or white.
	/// </summary>
	private static TextBlock ToInk(TextBlock block)
	{
		return new TextBlock(block.Lines.Select(line => line with { Fragments = line.Fragments.Select(toInk).ToList() }).ToList());

		static TextFragment toInk(TextFragment fragment)
		{
			return fragment with { Style = fragment.Style.WithColor(DotSnapper.ToInk(fragment.Style.Color, DotSnapper.PaleInk)) };
		}
	}

	/// <summary>
	/// Puts an area on whole dots, or a side of a border, whose thickness is rounded alone, so that a border's sides are
	/// all as thick as each other wherever they fall.
	/// </summary>
	private FillCommand SnapFill(FillCommand fill)
	{
		(int left, int width) = this.Span(fill.X, fill.Width);
		(int top, int height) = this.Span(fill.Y, fill.Height);

		if (!fill.IsLine)
		{
			return this.Rectangle(left, top, width, height, DotSnapper.ToInk(fill.Color, DotSnapper.PaleArea));
		}

		if (fill.Width < fill.Height)
		{
			width = this.Thickness(fill.Width);
		}
		else
		{
			height = this.Thickness(fill.Height);
		}

		return this.Rectangle(left, top, width, height, DotSnapper.ToInk(fill.Color, DotSnapper.PaleInk));
	}

	/// <summary>
	/// Puts a barcode on whole dots: its first module, then every other as many whole dots from it as the layout gave a
	/// module.
	/// </summary>
	private IEnumerable<FillCommand> SnapBarcode(BarcodeCommand barcode)
	{
		int module = this.Thickness(barcode.Module);
		int rowHeight = this.Thickness(barcode.RowHeight);
		BarcodeCommand dots = barcode with { X = this.Round(barcode.X), Y = this.Round(barcode.Y), Module = module, RowHeight = rowHeight };

		foreach (FillCommand bar in dots.ToFills())
		{
			yield return this.Rectangle((int)bar.X, (int)bar.Y, (int)bar.Width, (int)bar.Height, Color.Black);
		}
	}

	/// <summary>
	/// Puts a line on whole dots, a rectangle for each of its dashes. One with round ends stays a line, as its ends
	/// aren't rectangles.
	/// </summary>
	private IEnumerable<DrawCommand> SnapLine(LineCommand line)
	{
		bool isVertical = line.X1 == line.X2;
		int thickness = this.Thickness(line.Thickness);
		Color color = DotSnapper.ToInk(line.Color, DotSnapper.PaleInk);
		double across = isVertical ? line.X1 : line.Y1;
		int side = this.Round(across - (line.Thickness / 2));
		double from = isVertical ? Math.Min(line.Y1, line.Y2) : Math.Min(line.X1, line.X2);
		double to = isVertical ? Math.Max(line.Y1, line.Y2) : Math.Max(line.X1, line.X2);
		(int start, int length) = this.Span(from, to - from);

		if (line.Cap == LineCap.Round)
		{
			double centre = (side + (thickness / 2.0)) * dot;
			double first = start * dot;
			double last = (start + length) * dot;

			yield return isVertical
				? line with { X1 = centre, X2 = centre, Y1 = first, Y2 = last, Thickness = thickness * dot, Color = color }
				: line with { Y1 = centre, Y2 = centre, X1 = first, X2 = last, Thickness = thickness * dot, Color = color };

			yield break;
		}

		// Square ends reach half the thickness past the line's, as PDF draws them
		if (line.Cap == LineCap.Square)
		{
			start -= thickness / 2;
			length += thickness;
		}

		// As long as the PDF's dashes look: three times the thickness, or square dots, each with as much space after it
		int dash = line.Style switch
		{
			LineStyle.Dashed => 3 * thickness,
			LineStyle.Dotted => thickness,
			_                => length
		};

		for (int offset = 0; offset < length; offset += 2 * dash)
		{
			int drawn = Math.Min(dash, length - offset);

			yield return isVertical
				? this.Rectangle(side, start + offset, thickness, drawn, color)
				: this.Rectangle(start + offset, side, drawn, thickness, color);
		}
	}

	/// <summary>
	/// Puts a box or an ellipse on whole dots. A plain box is drawn as rectangles; one with rounded corners or a dashed
	/// outline, and an ellipse, as the shape it is.
	/// </summary>
	private IEnumerable<DrawCommand> SnapShape(ShapeCommand shape)
	{
		(int left, int width) = this.Span(shape.X, shape.Width);
		(int top, int height) = this.Span(shape.Y, shape.Height);
		Color? fill = shape.Fill is Color area ? DotSnapper.ToInk(area, DotSnapper.PaleArea) : null;
		Color? stroke = shape.Stroke is Color outline && shape.StrokeThickness > 0 ? DotSnapper.ToInk(outline, DotSnapper.PaleInk) : null;
		int thickness = this.Thickness(shape.StrokeThickness);

		if (shape.IsEllipse || shape.CornerRadius > 0 || (stroke is not null && shape.StrokeStyle != LineStyle.Solid))
		{
			yield return shape with { X = left * dot, Y = top * dot, Width = width * dot, Height = height * dot, Fill = fill, Stroke = stroke, StrokeThickness = thickness * dot };

			yield break;
		}

		if (fill is Color inside)
		{
			yield return this.Rectangle(left, top, width, height, inside);
		}

		if (stroke is not Color line)
		{
			yield break;
		}

		if (2 * thickness >= Math.Min(width, height))
		{
			yield return this.Rectangle(left, top, width, height, line);

			yield break;
		}

		yield return this.Rectangle(left, top, width, thickness, line);
		yield return this.Rectangle(left, top + height - thickness, width, thickness, line);
		yield return this.Rectangle(left, top + thickness, thickness, height - (2 * thickness), line);
		yield return this.Rectangle(left + width - thickness, top + thickness, thickness, height - (2 * thickness), line);
	}

	/// <summary>
	/// Rounds a position to a whole dot.
	/// </summary>
	private int Round(double points)
	{
		return (int)Math.Round(points / dot, MidpointRounding.AwayFromZero);
	}

	/// <summary>
	/// Rounds a thickness to whole dots, at least one, so a hairline still prints.
	/// </summary>
	private int Thickness(double points)
	{
		return Math.Max(1, this.Round(points));
	}

	/// <summary>
	/// Rounds both ends of a length to whole dots, so that lengths that meet still do, at least one dot apart.
	/// </summary>
	private (int Start, int Length) Span(double start, double length)
	{
		int first = this.Round(start);

		return (first, Math.Max(1, this.Round(start + length) - first));
	}

	/// <summary>
	/// Makes a rectangle that fills whole dots.
	/// </summary>
	private FillCommand Rectangle(int left, int top, int width, int height, Color color)
	{
		return new FillCommand((left + DotSnapper.Inset) * dot, (top + DotSnapper.Inset) * dot, (width - (2 * DotSnapper.Inset)) * dot, (height - (2 * DotSnapper.Inset)) * dot, color);
	}
}
