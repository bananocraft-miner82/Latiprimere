using System.Runtime.CompilerServices;
using Latiprimere.Documents.Barcodes;
using Latiprimere.Documents.Elements;
using Latiprimere.Documents.Resources;
using Latiprimere.Documents.Text;

namespace Latiprimere.Documents.Layout;

/// <summary>
/// Lays barcodes out (ADR 0078, D8): the symbol and its quiet zone at a module width given or fitted to the space, its
/// dark modules drawn as filled rectangles, a linear symbol's human-readable line under it.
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
		double module = BarcodeLayout.GetModule(barcode, across, region, context);
		double width = across * module;

		if (module <= 0)
		{
			return LayoutResult.Complete(0, 0);
		}

		// Fitted to its space in whole dots, a symbol can leave some over, shared either side
		double x = region.X;

		if (context.Dot is not null && barcode.ModuleWidth is null)
		{
			x += Math.Max(0, region.Width - width) / 2;
			width = region.Width;
		}

		double left = x + (quietLeft * module);

		if (symbol.IsLinear)
		{
			double barHeight = (barcode.Height ?? BarcodeLayout.DefaultHeight).Points;
			TextBlock? text = barcode.ShowText && symbol.Text is not null ? context.GetBlock(BarcodeLayout.Texts.GetValue(barcode, element => BarcodeLayout.TextOf(symbol)), width) : null;
			double height = barHeight + (text?.Height ?? 0);

			if (height > region.MaxHeight + ElementLayout.Tolerance)
			{
				return LayoutResult.NothingFits;
			}

			context.Commands.Add(new BarcodeCommand(symbol, left, region.Y, module, barHeight));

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

		context.Commands.Add(new BarcodeCommand(symbol, left, region.Y + (quietTop * module), module, rowHeight));

		return LayoutResult.Complete(total, width);
	}

	/// <summary>
	/// Gets the width of a symbol's modules: as given, or fitted to its space; for a printer, a whole number of its
	/// dots, the nearest to the width given that fits, or the most that fit (ADR 0090, D2).
	/// </summary>
	/// <param name="barcode">The barcode.</param>
	/// <param name="across">The symbol's modules across, its quiet zone included.</param>
	/// <param name="region">Its space.</param>
	/// <param name="context">The layout's state.</param>
	/// <returns>The width, in points; 0 or less where there's no space.</returns>
	/// <exception cref="DocumentLayoutException">The width given makes the symbol wider than its space, or a dot a
	/// module does.</exception>
	private static double GetModule(BarcodeElement barcode, int across, LayoutRegion region, LayoutContext context)
	{
		double module = barcode.ModuleWidth?.Points ?? region.Width / across;

		if (across * module > region.Width + ElementLayout.Tolerance)
		{
			throw BarcodeLayout.TooWide(barcode, across * module, region);
		}

		if (context.Dot is not double dot || module <= 0)
		{
			return module;
		}

		double most = Math.Floor((region.Width + ElementLayout.Tolerance) / (across * dot));

		if (most < 1)
		{
			throw BarcodeLayout.TooWide(barcode, across * dot, region);
		}

		double dots = barcode.ModuleWidth is null ? most : Math.Clamp(Math.Round(module / dot, MidpointRounding.AwayFromZero), 1, most);

		return dots * dot;
	}

	/// <summary>
	/// Makes the exception for a symbol wider than its space.
	/// </summary>
	private static DocumentLayoutException TooWide(BarcodeElement barcode, double width, LayoutRegion region)
	{
		return new DocumentLayoutException(ExceptionMessages.FormatLayoutTooWide(ElementDescriber.Describe(barcode), Length.FromPoints(width), Length.FromPoints(region.Width)));
	}

	/// <summary>
	/// Makes a linear symbol's human-readable line, centred under it.
	/// </summary>
	private static TextElement TextOf(BarcodeSymbol symbol)
	{
		return new TextElement { Runs = [new PlainTextRun { Text = symbol.Text! }], Alignment = TextAlignment.Center };
	}
}
