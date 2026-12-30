using Latiprimere.Rendering;
using Latiprimere.Rendering.Pdfium;

namespace Latiprimere.Scanning.Tests.Fixtures;

/// <summary>
/// Reads a PDF made from scans back with PDFium.
/// </summary>
internal static class ScannedPdf
{
	/// <summary>
	/// Reads the sizes of its pages, as they are shown.
	/// </summary>
	/// <param name="pdf">The PDF.</param>
	/// <returns>Each page's size, in whole points.</returns>
	internal static List<(int Width, int Height)> GetPageSizes(byte[] pdf)
	{
		using IRasterDocument document = new PdfiumRasterizer().Open(new MemoryStream(pdf));

		return Enumerable.Range(0, document.PageCount)
			.Select(document.GetPageSize)
			.Select(size => ((int)Math.Round(size.WidthPoints), (int)Math.Round(size.HeightPoints)))
			.ToList();
	}

	/// <summary>
	/// Renders a page small, and reads the grey in its middle.
	/// </summary>
	/// <param name="pdf">The PDF.</param>
	/// <param name="pageIndex">The page, from 0.</param>
	/// <returns>The grey.</returns>
	internal static int GetMiddleGrey(byte[] pdf, int pageIndex)
	{
		return ScannedPdf.GetPixel(pdf, pageIndex, 0.5, 0.5).Blue;
	}

	/// <summary>
	/// Renders a page small, and reads one place on it.
	/// </summary>
	/// <param name="pdf">The PDF.</param>
	/// <param name="pageIndex">The page, from 0.</param>
	/// <param name="x">How far across, from 0 to 1.</param>
	/// <param name="y">How far down, from 0 to 1.</param>
	/// <returns>Its colour.</returns>
	internal static (int Red, int Green, int Blue) GetPixel(byte[] pdf, int pageIndex, double x, double y)
	{
		using IRasterDocument document = new PdfiumRasterizer().Open(new MemoryStream(pdf));
		RasterBand band = RasterBand.Create(50, 50, 0, 50);
		byte[] pixels = new byte[band.ByteCount];
		document.RenderBand(pageIndex, band, pixels);
		int start = ((int)(50 * y) * band.Stride) + ((int)(50 * x) * 4);

		return (pixels[start + 2], pixels[start + 1], pixels[start]);
	}
}
