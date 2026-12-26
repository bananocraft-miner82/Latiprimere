using Latiprimere.Documents.Commands;
using Latiprimere.Rendering;
using Xunit;

namespace Latiprimere.Documents.Rendering.Tests;

/// <summary>
/// Makes one-page documents in a printer's dots, and reads the dots they print.
/// </summary>
internal static class Dots
{
	/// <summary>
	/// Gives a length of a number of dots.
	/// </summary>
	/// <param name="dots">The dots.</param>
	/// <param name="dpi">The resolution.</param>
	/// <returns>The length.</returns>
	public static Length Of(double dots, int dpi = 203)
	{
		return Length.FromPoints(dots * 72 / dpi);
	}

	/// <summary>
	/// Renders a page of 102 by 76 mm without margins.
	/// </summary>
	/// <param name="build">Describes its content, placed absolutely.</param>
	/// <param name="dpi">The resolution.</param>
	/// <param name="rotation">How far it is turned.</param>
	/// <param name="options">How its images become dots.</param>
	/// <param name="rasterizer">Renders it, or <see langword="null"/> for PDFium.</param>
	/// <returns>The page's dots.</returns>
	public static MonochromeImage Render(Action<AbsoluteBuilder> build, int dpi = 203, RasterRotation rotation = RasterRotation.None, DocumentRasterOptions? options = null, IPdfRasterizer? rasterizer = null)
	{
		PageSettings page = PageSettings.For(MediaSize.Custom(102, 76)).WithMargins(Length.Zero);
		Document document = Document.Create(page, builder => builder.Content(content => content.Absolute(build)));

		return Assert.Single(DocumentRasterizer.Render(DocumentRasterizer.LayOut(document, dpi), rasterizer ?? new RecordingRasterizer(), rotation, options ?? DocumentRasterOptions.Default));
	}

	/// <summary>
	/// Finds the smallest rectangle holding every black dot.
	/// </summary>
	/// <param name="image">The dots.</param>
	/// <returns>Its left, top, width and height; all 0 if every dot is white.</returns>
	public static (int Left, int Top, int Width, int Height) Ink(MonochromeImage image)
	{
		int left = int.MaxValue;
		int top = int.MaxValue;
		int right = -1;
		int bottom = -1;

		for (int y = 0; y < image.Height; y++)
		{
			for (int x = 0; x < image.Width; x++)
			{
				if (image.IsBlack(x, y))
				{
					left = Math.Min(left, x);
					right = Math.Max(right, x);
					top = Math.Min(top, y);
					bottom = y;
				}
			}
		}

		return right < 0 ? default : (left, top, right - left + 1, bottom - top + 1);
	}

	/// <summary>
	/// Counts the black dots in a rectangle.
	/// </summary>
	/// <param name="image">The dots.</param>
	/// <param name="left">Its left.</param>
	/// <param name="top">Its top.</param>
	/// <param name="width">Its width.</param>
	/// <param name="height">Its height.</param>
	/// <returns>How many.</returns>
	public static int Count(MonochromeImage image, int left, int top, int width, int height)
	{
		int count = 0;

		for (int y = top; y < top + height; y++)
		{
			for (int x = left; x < left + width; x++)
			{
				count += image.IsBlack(x, y) ? 1 : 0;
			}
		}

		return count;
	}
}
