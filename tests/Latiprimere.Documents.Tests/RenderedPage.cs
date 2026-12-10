using Latiprimere.Ipp.Documents;
using Latiprimere.Rendering;
using Latiprimere.Rendering.Pdfium;

namespace Latiprimere.Documents.Tests;

/// <summary>
/// A page written with the PDF writer and rendered by PDFium, at a number of pixels a point, so PDF's own reader
/// checks what was drawn. Pixels are counted from the page's top left.
/// </summary>
internal sealed class RenderedPage
{
	private readonly byte[] pixels; // Four bytes a pixel: blue, green, red, alpha; top row first
	private readonly int stride;    // Bytes in each row

	/// <summary>
	/// Initialises a new instance of the <see cref="RenderedPage"/> class.
	/// </summary>
	/// <param name="pixels">The pixels.</param>
	/// <param name="stride">The bytes in each row.</param>
	/// <param name="width">The width in pixels.</param>
	/// <param name="height">The height in pixels.</param>
	/// <param name="scale">Pixels a point.</param>
	private RenderedPage(byte[] pixels, int stride, int width, int height, int scale)
	{
		this.pixels = pixels;
		this.stride = stride;
		this.Width = width;
		this.Height = height;
		this.Scale = scale;
	}

	/// <summary>Gets the width in pixels.</summary>
	public int Width { get; }

	/// <summary>Gets the height in pixels.</summary>
	public int Height { get; }

	/// <summary>Gets the pixels a point.</summary>
	public int Scale { get; }

	/// <summary>
	/// Writes a one-page PDF and renders it.
	/// </summary>
	/// <param name="widthPoints">The page's width, in points.</param>
	/// <param name="heightPoints">Its height, in points.</param>
	/// <param name="draw">Draws on the page.</param>
	/// <param name="scale">Pixels a point.</param>
	/// <returns>The page as rendered.</returns>
	public static RenderedPage Render(double widthPoints, double heightPoints, Action<PdfDocumentWriter> draw, int scale = 4)
	{
		using MemoryStream output = new MemoryStream();

		using (PdfDocumentWriter writer = new PdfDocumentWriter(output))
		{
			writer.BeginPage(widthPoints, heightPoints);
			draw(writer);
			writer.EndPage();
			writer.Complete();
		}

		return RenderedPage.FromPdf(output.ToArray(), 0, widthPoints, heightPoints, scale);
	}

	/// <summary>
	/// Renders a page of a PDF.
	/// </summary>
	/// <param name="pdf">The PDF.</param>
	/// <param name="pageIndex">The page, from 0.</param>
	/// <param name="widthPoints">The page's width, in points.</param>
	/// <param name="heightPoints">Its height, in points.</param>
	/// <param name="scale">Pixels a point.</param>
	/// <returns>The page as rendered.</returns>
	public static RenderedPage FromPdf(byte[] pdf, int pageIndex, double widthPoints, double heightPoints, int scale = 2)
	{
		using MemoryStream input = new MemoryStream(pdf);
		using IRasterDocument document = new PdfiumRasterizer().Open(input);

		int width = (int)Math.Round(widthPoints * scale);
		int height = (int)Math.Round(heightPoints * scale);
		RasterBand band = RasterBand.Create(width, height, 0, height);
		byte[] pixels = new byte[band.ByteCount];
		document.RenderBand(pageIndex, band, pixels);

		return new RenderedPage(pixels, band.Stride, width, height, scale);
	}

	/// <summary>
	/// Counts a PDF's pages, as PDFium reads them.
	/// </summary>
	/// <param name="pdf">The PDF.</param>
	/// <returns>How many pages it has.</returns>
	public static int CountPages(byte[] pdf)
	{
		using MemoryStream input = new MemoryStream(pdf);
		using IRasterDocument document = new PdfiumRasterizer().Open(input);

		return document.PageCount;
	}

	/// <summary>
	/// Gets a pixel's colour.
	/// </summary>
	/// <param name="x">Its column.</param>
	/// <param name="y">Its row, from the top.</param>
	/// <returns>Its red, green and blue.</returns>
	public (int R, int G, int B) GetRgb(int x, int y)
	{
		int index = (y * this.stride) + (x * 4);

		return (this.pixels[index + 2], this.pixels[index + 1], this.pixels[index]);
	}

	/// <summary>
	/// Gets the page's pixels as grey levels, a byte each, top row first, for a barcode reader.
	/// </summary>
	/// <returns>The grey levels.</returns>
	public byte[] ToGrey()
	{
		byte[] grey = new byte[this.Width * this.Height];

		for (int y = 0; y < this.Height; y++)
		{
			for (int x = 0; x < this.Width; x++)
			{
				(int r, int g, int b) = this.GetRgb(x, y);
				grey[(y * this.Width) + x] = (byte)(((r * 299) + (g * 587) + (b * 114)) / 1000);
			}
		}

		return grey;
	}

	/// <summary>
	/// Gets whether a pixel is dark: every component below 128.
	/// </summary>
	/// <param name="x">Its column.</param>
	/// <param name="y">Its row.</param>
	/// <returns>Whether it is.</returns>
	public bool IsDark(int x, int y)
	{
		(int r, int g, int b) = this.GetRgb(x, y);

		return r < 128 && g < 128 && b < 128;
	}

	/// <summary>
	/// Finds the columns of the leftmost and rightmost pixels that aren't white, in a band of rows.
	/// </summary>
	/// <param name="top">The band's top row.</param>
	/// <param name="bottom">The row after its last.</param>
	/// <returns>The columns, or <see langword="null"/> if the band is all white.</returns>
	public (int Left, int Right)? FindInk(int top, int bottom)
	{
		int left = int.MaxValue;
		int right = -1;

		for (int y = Math.Max(0, top); y < Math.Min(this.Height, bottom); y++)
		{
			for (int x = 0; x < this.Width; x++)
			{
				(int r, int g, int b) = this.GetRgb(x, y);

				if (r < 200 || g < 200 || b < 200)
				{
					left = Math.Min(left, x);
					right = Math.Max(right, x);
				}
			}
		}

		return right < 0 ? null : (left, right);
	}

	/// <summary>
	/// Finds the rows of the topmost and bottommost pixels that aren't white.
	/// </summary>
	/// <returns>The rows, or <see langword="null"/> if the page is all white.</returns>
	public (int Top, int Bottom)? FindInkRows()
	{
		int top = int.MaxValue;
		int bottom = -1;

		for (int y = 0; y < this.Height; y++)
		{
			for (int x = 0; x < this.Width; x++)
			{
				(int r, int g, int b) = this.GetRgb(x, y);

				if (r < 200 || g < 200 || b < 200)
				{
					top = Math.Min(top, y);
					bottom = Math.Max(bottom, y);
					break;
				}
			}
		}

		return bottom < 0 ? null : (top, bottom);
	}
}
