using Latiprimere.Rendering;
using Latiprimere.Rendering.Pdfium;

namespace Latiprimere.Documents.Designer.Canvas;

/// <summary>
/// Draws a layout's pages with PDFium (ADR 0081, D6), as the preview and the print path draw them, at the canvas's
/// zoom.
/// </summary>
internal static class PageDrawer
{
	/// <summary>The most pixels drawn for all the pages together; past it, they're drawn smaller and scaled up.</summary>
	internal const long MaxPixels = 48_000_000;

	/// <summary>The rasterizer, which may be shared between threads.</summary>
	private static readonly Lazy<PdfiumRasterizer> Rasterizer = new Lazy<PdfiumRasterizer>(() => new PdfiumRasterizer());

	/// <summary>
	/// Draws every page.
	/// </summary>
	/// <param name="layout">The layout.</param>
	/// <param name="pixelsPerPoint">How many pixels a point is drawn across.</param>
	/// <param name="cancellationToken">Stops drawing between pages.</param>
	/// <returns>The pages with their pixels.</returns>
	public static IReadOnlyList<CanvasPage> Draw(CanvasLayout layout, double pixelsPerPoint, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(layout);
		ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pixelsPerPoint);

		double area = layout.Pages.Sum(page => page.Width * page.Height) * pixelsPerPoint * pixelsPerPoint;

		if (area > PageDrawer.MaxPixels)
		{
			pixelsPerPoint *= Math.Sqrt(PageDrawer.MaxPixels / area);
		}

		using MemoryStream pdf = new MemoryStream(layout.Pdf, writable: false);
		using IRasterDocument document = PageDrawer.Rasterizer.Value.Open(pdf);
		List<CanvasPage> drawn = new List<CanvasPage>(layout.Pages.Count);

		for (int index = 0; index < layout.Pages.Count; index++)
		{
			cancellationToken.ThrowIfCancellationRequested();

			CanvasPage page = layout.Pages[index];
			int width = Math.Max(1, (int)Math.Round(page.Width * pixelsPerPoint));
			int height = Math.Max(1, (int)Math.Round(page.Height * pixelsPerPoint));
			byte[] pixels = new byte[(long)width * height * 4];
			document.RenderBand(index, RasterBand.Create(width, height, 0, height), pixels);
			drawn.Add(page with { Pixels = pixels, PixelWidth = width, PixelHeight = height });
		}

		return drawn;
	}
}
