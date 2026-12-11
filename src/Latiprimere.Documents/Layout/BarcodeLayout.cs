using System.Runtime.CompilerServices;
using Latiprimere.Documents.Barcodes;
using Latiprimere.Documents.Elements;
using Latiprimere.Documents.Resources;
using Latiprimere.Documents.Text;

namespace Latiprimere.Documents.Layout;

/// <summary>
/// Lays barcodes out (ADR 0078, D8): the symbol and its quiet zone at a module width given or fitted to the space, its
/// dark modules as filled rectangles, a linear symbol's human-readable line under it.
/// </summary>
internal static class BarcodeLayout
{
	/// <summary>A linear symbol's bars' height when none is given: 15 mm.</summary>
	private static readonly Length DefaultHeight = Length.FromMillimeters(15);

	/// <summary>Each linear symbol's human-readable line, as a paragraph, so its wrapping is kept.</summary>
	private static readonly ConditionalWeakTable<BarcodeElement, TextElement> Texts = new ConditionalWeakTable<BarcodeElement, TextElement>();

	/// <summary>
	/// Lays a barcode out.
	/// </summary>
	/// <param name="barcode">The barcode.</param>
	/// <param name="region">Its space.</param>
	/// <param name="context">The layout's state.</param>
	/// <returns>How it went.</returns>
	/// <exception cref="DocumentLayoutException">Its module width makes it wider than its space.</exception>
	internal static LayoutResult Layout(BarcodeElement barcode, LayoutRegion region, LayoutContext context)
	{
		BarcodeSymbol symbol = BarcodeEncoder.Encode(barcode);
		(int quietLeft, int quietTop, int quietRight, int quietBottom) = symbol.QuietZone;
		int across = quietLeft + symbol.Columns + quietRight;
		double module = barcode.ModuleWidth?.Points ?? region.Width / across;
		double width = across * module;

		if (width > region.Width + ElementLayout.Tolerance)
		{
			throw new DocumentLayoutException(ExceptionMessages.FormatLayoutTooWide(ElementDescriber.Describe(barcode), Length.FromPoints(width), Length.FromPoints(region.Width)));
		}

		if (module <= 0)
		{
			return LayoutResult.Complete(0, 0);
		}

		double left = region.X + (quietLeft * module);

		if (symbol.IsLinear)
		{
			double barHeight = (barcode.Height ?? BarcodeLayout.DefaultHeight).Points;
			TextBlock? text = barcode.ShowText && symbol.Text is not null ? context.GetBlock(BarcodeLayout.Texts.GetValue(barcode, element => BarcodeLayout.TextOf(symbol)), width) : null;
			double height = barHeight + (text?.Height ?? 0);

			if (height > region.MaxHeight + ElementLayout.Tolerance)
			{
				return LayoutResult.NothingFits;
			}

			BarcodeLayout.DrawRow(symbol, 0, left, region.Y, module, barHeight, context);

			if (text is not null)
			{
				context.Commands.Add(new TextCommand(text, region.X, region.Y + barHeight, width, TextAlignment.Center));
			}

			return LayoutResult.Complete(height, width);
		}

		double rowHeight = symbol.RowHeight * module;
		double total = ((quietTop + quietBottom) * module) + (symbol.Rows * rowHeight);

		if (total > region.MaxHeight + ElementLayout.Tolerance)
		{
			return LayoutResult.NothingFits;
		}

		double top = region.Y + (quietTop * module);

		for (int row = 0; row < symbol.Rows; row++)
		{
			BarcodeLayout.DrawRow(symbol, row, left, top + (row * rowHeight), module, rowHeight, context);
		}

		return LayoutResult.Complete(total, width);
	}

	/// <summary>
	/// Draws a row's dark modules, each run of them as one rectangle.
	/// </summary>
	private static void DrawRow(BarcodeSymbol symbol, int row, double left, double top, double module, double height, LayoutContext context)
	{
		for (int column = 0; column < symbol.Columns;)
		{
			if (!symbol.IsDark(row, column))
			{
				column++;
				continue;
			}

			int start = column;

			while (column < symbol.Columns && symbol.IsDark(row, column))
			{
				column++;
			}

			context.Commands.Add(new FillCommand(left + (start * module), top, (column - start) * module, height, Color.Black));
		}
	}

	/// <summary>
	/// Makes a linear symbol's human-readable line, centred under it.
	/// </summary>
	private static TextElement TextOf(BarcodeSymbol symbol)
	{
		return new TextElement { Runs = [new PlainTextRun { Text = symbol.Text! }], Alignment = TextAlignment.Center };
	}
}
