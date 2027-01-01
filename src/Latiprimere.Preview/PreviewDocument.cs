using System.Buffers;
using Latiprimere.Ipp.Raster;
using Latiprimere.Preview.Resources;
using Latiprimere.Rendering;

namespace Latiprimere.Preview;

/// <summary>
/// A document as Latiprimere would print it: each page the paper, white, with the document's page placed on it by
/// the code that prints it (ADR 0074). Opened with <see cref="PrintPreview.OpenAsync(PrintContent, PrintOptions, PrinterCapabilities?, CancellationToken)"/>.
/// </summary>
/// <remarks>
/// <para>
/// <b>Each page is shown upright,</b> as the reader holds it: a landscape page is on landscape paper, not turned on
/// portrait paper as the printer receives it. The reverse orientations, which change only which edge feeds first,
/// look the same as their forward ones.
/// </para>
/// <para>
/// <b>Every page of the document is in the preview,</b> whatever the job's page ranges;
/// <see cref="IsPrinted(int)"/> says which ones print.
/// </para>
/// <para>
/// <b>As an <see cref="IRasterDocument"/>,</b> its pages render a band at a time, at any size, so a page at a
/// printer's resolution is never held whole. A band the size the paper has at a whole resolution, as libcups counts
/// it, is rendered at that resolution, so it matches Latiprimere's raster jobs pixel for pixel.
/// </para>
/// <para>
/// Not thread-safe, as <see cref="IRasterDocument"/> isn't. Dispose it when finished.
/// </para>
/// </remarks>
public sealed class PreviewDocument : IRasterDocument
{
	/// <summary>The most bytes <see cref="RenderPage"/> gives an image: about a letter-size page at 400 dpi in
	/// colour.</summary>
	public const long MaxImageBytes = 64L * 1024 * 1024;

	private const byte White = 0xFF;          // White in grey and in each colour channel, and the unused byte
	private const int QuarterTurns = 4;       // Turns in a whole turn
	private const int UnitsPerPoint = 100;    // How finely GetSheet places pages

	private readonly IRasterDocument document; // The document as printed: the PDF, or the image or text laid out as one
	private readonly IRasterDocument source;   // The document read, the same unless its pages are placed on sheets
	private readonly PreviewPage[] pages;      // The pages, as shown
	private readonly bool isBiLevel;           // Whether the job prints in black and white only
	private bool canTurnOffSmoothing = true;   // Cleared once the rasteriser says it can't
	private bool isDisposed;                   // Whether Dispose has run

	/// <summary>
	/// Initialises a new instance of the <see cref="PreviewDocument"/> class.
	/// </summary>
	/// <param name="document">The document as printed, which this takes ownership of.</param>
	/// <param name="pages">The pages, as shown.</param>
	/// <param name="paper">The job's paper.</param>
	/// <param name="pixelFormat">The format the job prints in.</param>
	/// <param name="isBiLevel">Whether it prints in black and white only.</param>
	/// <param name="source">The document read, which this takes ownership of, when <paramref name="document"/> places
	/// its pages on sheets (ADR 0083); otherwise <see langword="null"/>.</param>
	internal PreviewDocument(IRasterDocument document, IReadOnlyList<PreviewPage> pages, MediaSize paper, RasterPixelFormat pixelFormat, bool isBiLevel, IRasterDocument? source = null)
	{
		this.document = document;
		this.source = source ?? document;
		this.pages = [.. pages];
		this.Paper = paper;
		this.PixelFormat = pixelFormat;
		this.isBiLevel = isBiLevel;
	}

	/// <summary>
	/// Gets the number of pages, all of the document's, including those the page ranges leave out.
	/// </summary>
	public int PageCount
	{
		get
		{
			return this.pages.Length;
		}
	}

	/// <summary>
	/// Gets the paper the job prints on, as given or the printer's default, before any page is turned to show it.
	/// </summary>
	public MediaSize Paper { get; }

	/// <summary>
	/// Gets the format the job prints in: <see cref="RasterPixelFormat.Gray8"/> for monochrome and black and white
	/// only, <see cref="RasterPixelFormat.Bgra32"/> otherwise. <see cref="RenderPage"/> renders in it, and
	/// <see cref="RenderBand"/> shows grey in either format.
	/// </summary>
	public RasterPixelFormat PixelFormat { get; }

	/// <summary>
	/// Gets the size of a page as shown: the paper, turned when the page is landscape on portrait paper, or the other
	/// way round.
	/// </summary>
	/// <param name="pageIndex">The zero-based page index.</param>
	/// <returns>The size in points (1/72 inch).</returns>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="pageIndex"/> is not a valid page
	/// index.</exception>
	/// <exception cref="ObjectDisposedException">The document has been disposed.</exception>
	public PageSize GetPageSize(int pageIndex)
	{
		return this.GetPage(pageIndex).Size;
	}

	/// <summary>
	/// Checks whether the job's page ranges include a page, so a preview can dim the others.
	/// </summary>
	/// <param name="pageIndex">The zero-based page index.</param>
	/// <returns>Whether the page prints: always, when the job has no page ranges.</returns>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="pageIndex"/> is not a valid page
	/// index.</exception>
	/// <exception cref="ObjectDisposedException">The document has been disposed.</exception>
	public bool IsPrinted(int pageIndex)
	{
		return this.GetPage(pageIndex).IsPrinted;
	}

	/// <summary>
	/// Gets the printer's margins on a page as shown: the edges of the paper it can't print on, turned with the paper,
	/// so a preview can mark them. The preview doesn't draw them: what a PDF has there is cut off on paper.
	/// </summary>
	/// <param name="pageIndex">The zero-based page index.</param>
	/// <returns>The margins, <see cref="PageMargins.None"/> for a borderless job, or <see langword="null"/> when the
	/// capabilities don't give them for the paper.</returns>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="pageIndex"/> is not a valid page
	/// index.</exception>
	/// <exception cref="ObjectDisposedException">The document has been disposed.</exception>
	public PageMargins? GetPrinterMargins(int pageIndex)
	{
		return this.GetPage(pageIndex).PrinterMargins;
	}

	/// <summary>
	/// Renders part of a page: the paper, white, with the document's page on it.
	/// </summary>
	/// <param name="pageIndex">The zero-based page index.</param>
	/// <param name="band">The size the whole page is rendered at, and which rows of it to produce. Any size: the
	/// page keeps its place and proportions on the paper whatever the paper's are drawn at.</param>
	/// <param name="pixels">Receives the band's pixels; at least <see cref="RasterBand.Stride"/> ×
	/// <see cref="RasterBand.Height"/> bytes.</param>
	/// <param name="options">How to render, such as whether to smooth text; <see langword="null"/> for
	/// <see cref="RasterRenderOptions.Default"/>. A black and white job is rendered without smoothing, as it
	/// prints.</param>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="pageIndex"/> or <paramref name="band"/> is
	/// invalid.</exception>
	/// <exception cref="ArgumentException"><paramref name="pixels"/> is too small for the band.</exception>
	/// <exception cref="NotSupportedException">The band's pixel format or rotation, or one of the options, is one the
	/// rasteriser can't render.</exception>
	/// <exception cref="ObjectDisposedException">The document has been disposed.</exception>
	/// <exception cref="PrintException">The rasteriser failed to render the page.</exception>
	public void RenderBand(int pageIndex, RasterBand band, Span<byte> pixels, RasterRenderOptions? options = null)
	{
		PreviewPage page = this.GetPage(pageIndex);
		PreviewDocument.CheckBand(band, pixels);
		int turns = PreviewDocument.ToQuarterTurns(band.Rotation);
		int bytesPerPixel = band.BytesPerPixel;

		// The paper, white
		for (int row = 0; row < band.Height; row++)
		{
			pixels.Slice(row * band.Stride, band.PageWidth * bytesPerPixel).Fill(PreviewDocument.White);
		}

		// The page placed on the paper as it lies unturned, at the resolution the band's size gives, then turned with
		// the band
		bool quarter = turns % 2 == 1;
		int paperWidth = quarter ? band.PageHeight : band.PageWidth;
		int paperHeight = quarter ? band.PageWidth : band.PageHeight;
		double dpiAcross = PreviewDocument.ResolveDpi(paperWidth, page.WidthMillimeters);
		double dpiDown = PreviewDocument.ResolveDpi(paperHeight, page.HeightMillimeters);

		(RasterRotation placed, int x, int y, int width, int height) = PagePlacement.Place
		(
			page.ContentSize, page.Placement, paperWidth, paperHeight, dpiAcross, dpiDown
		);

		(int left, int top, int contentWidth, int contentHeight) = PreviewDocument.Turn(x, y, width, height, paperWidth, paperHeight, turns);

		// The rows of the band the page covers
		int first = Math.Max(band.Top, top);
		int end = Math.Min(band.Top + band.Height, top + contentHeight);

		if (first >= end)
		{
			return;
		}

		// Grey jobs render in grey, as they print, and are widened to colour if the band asks for it
		RasterPixelFormat renderFormat = this.PixelFormat == RasterPixelFormat.Gray8 ? RasterPixelFormat.Gray8 : band.PixelFormat;
		int renderBytesPerPixel = RasterBand.GetBytesPerPixel(renderFormat);
		int renderStride = checked(contentWidth * renderBytesPerPixel);
		int rows = end - first;
		byte[] rendered = ArrayPool<byte>.Shared.Rent(checked(renderStride * rows));

		try
		{
			RasterBand area = new RasterBand(contentWidth, contentHeight, first - top, rows, renderStride)
			{
				Rotation    = PreviewDocument.ToRotation((PreviewDocument.ToQuarterTurns(placed) + turns) % PreviewDocument.QuarterTurns),
				PixelFormat = renderFormat
			};

			this.RenderContent(pageIndex, area, rendered, options);

			for (int row = 0; row < rows; row++)
			{
				ReadOnlySpan<byte> source = rendered.AsSpan(row * renderStride, renderStride);
				Span<byte> target = pixels.Slice(((first - band.Top + row) * band.Stride) + (left * bytesPerPixel), contentWidth * bytesPerPixel);

				if (renderFormat == band.PixelFormat)
				{
					source.CopyTo(target);
				}
				else
				{
					PreviewDocument.GreyToColour(source, target);
				}
			}
		}
		finally
		{
			ArrayPool<byte>.Shared.Return(rendered);
		}
	}

	/// <summary>
	/// Renders a whole page as an image, in <see cref="PixelFormat"/>, its height following the paper's shape.
	/// </summary>
	/// <param name="pageIndex">The zero-based page index.</param>
	/// <param name="width">The image's width in pixels.</param>
	/// <returns>The image.</returns>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="pageIndex"/> is not a valid page index,
	/// <paramref name="width"/> is less than 1, or the image would need more than <see cref="MaxImageBytes"/>: render
	/// it with <see cref="RenderBand"/> instead.</exception>
	/// <exception cref="ObjectDisposedException">The document has been disposed.</exception>
	/// <exception cref="PrintException">The rasteriser failed to render the page.</exception>
	public PreviewImage RenderPage(int pageIndex, int width)
	{
		PageSize size = this.GetPage(pageIndex).Size;
		ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);

		long height = Math.Max(1, (long)Math.Round(width * size.HeightPoints / size.WidthPoints));
		long stride = (long)width * RasterBand.GetBytesPerPixel(this.PixelFormat);
		long bytes = stride * height;

		if (bytes > PreviewDocument.MaxImageBytes)
		{
			string message = ExceptionMessages.FormatImageTooLarge(width, height, bytes, PreviewDocument.MaxImageBytes);

			throw new ArgumentOutOfRangeException(nameof(width), width, message);
		}

		byte[] pixels = new byte[bytes];
		RasterBand band = RasterBand.Create(width, (int)height, 0, (int)height, this.PixelFormat);
		this.RenderBand(pageIndex, band, pixels);

		return new PreviewImage(width, (int)height, (int)stride, this.PixelFormat, pixels);
	}

	/// <summary>
	/// Closes the document and frees what the rasteriser holds for it.
	/// </summary>
	public void Dispose()
	{
		if (this.isDisposed)
		{
			return;
		}

		this.isDisposed = true;
		this.document.Dispose();

		if (!ReferenceEquals(this.source, this.document))
		{
			this.source.Dispose();
		}
	}

	/// <summary>
	/// Describes a page as shown, for the document's pages to be placed on a page of a new PDF: with the code that places
	/// them to be drawn, so the two can't differ.
	/// </summary>
	/// <param name="pageIndex">The zero-based page index.</param>
	/// <returns>The page's size, and where each of the document's pages on it goes.</returns>
	internal PdfSheet GetSheet(int pageIndex)
	{
		PreviewPage page = this.GetPage(pageIndex);
		double resolution = Units.PointsPerInch * PreviewDocument.UnitsPerPoint;

		(RasterRotation placed, int x, int y, int width, int height) = PagePlacement.Place
		(
			page.ContentSize,
			page.Placement,
			(int)Math.Round(page.Size.WidthPoints * PreviewDocument.UnitsPerPoint),
			(int)Math.Round(page.Size.HeightPoints * PreviewDocument.UnitsPerPoint),
			resolution
		);

		IEnumerable<SheetDocument.Cell> cells = this.document is SheetDocument sheet
			? sheet.GetCells(pageIndex, width, height, placed)
			: [new SheetDocument.Cell(pageIndex, 0, 0, width, height, placed)];

		return new PdfSheet
		{
			Size = page.Size,
			Placements =
			[
				.. cells.Select(cell => new PdfPlacement
				(
					cell.PageIndex,
					(double)(x + cell.X) / PreviewDocument.UnitsPerPoint,
					(double)(y + cell.Y) / PreviewDocument.UnitsPerPoint,
					(double)cell.Width / PreviewDocument.UnitsPerPoint,
					(double)cell.Height / PreviewDocument.UnitsPerPoint,
					cell.Rotation
				))
			]
		};
	}

	/// <summary>
	/// Works out the resolution a length on paper is drawn at, from its size in pixels: the whole resolution that
	/// gives that size as libcups counts it, if there is one, so a band at a printer's resolution matches a raster
	/// job's; otherwise the exact resolution.
	/// </summary>
	/// <param name="pixels">The length in pixels.</param>
	/// <param name="millimetres">The length on paper.</param>
	/// <returns>The resolution in dots per inch.</returns>
	internal static double ResolveDpi(int pixels, double millimetres)
	{
		double exact = pixels * Units.MillimetresPerInch / millimetres;
		int nearest = (int)Math.Round(exact);

		foreach (int dpi in (ReadOnlySpan<int>)[nearest, nearest - 1, nearest + 1])
		{
			if (dpi >= 1 && RasterDocumentEncoder.ToPixels(millimetres, dpi) == pixels)
			{
				return dpi;
			}
		}

		return exact;
	}

	/// <summary>
	/// Works out where the page goes on the paper when both are turned: centred again on the turned paper, as printing
	/// centres a turned page, so a band turned as the printer receives the page matches the raster job to the pixel.
	/// </summary>
	/// <param name="x">The page's left on the unturned paper.</param>
	/// <param name="y">Its top.</param>
	/// <param name="width">Its width.</param>
	/// <param name="height">Its height.</param>
	/// <param name="paperWidth">The unturned paper's width.</param>
	/// <param name="paperHeight">Its height.</param>
	/// <param name="turns">Quarter turns clockwise.</param>
	/// <returns>The page on the turned paper.</returns>
	internal static (int Left, int Top, int Width, int Height) Turn(int x, int y, int width, int height, int paperWidth, int paperHeight, int turns)
	{
		// The page is centred, so turning it half way round leaves it where it is
		return turns % 2 == 1
			? ((paperHeight - height) / 2, (paperWidth - width) / 2, height, width)
			: (x, y, width, height);
	}

	/// <summary>
	/// Counts a rotation in quarter turns clockwise.
	/// </summary>
	/// <param name="rotation">The rotation.</param>
	/// <returns>0 to 3.</returns>
	/// <exception cref="NotSupportedException">The rotation isn't one this version knows.</exception>
	internal static int ToQuarterTurns(RasterRotation rotation)
	{
		return rotation switch
		{
			RasterRotation.None               => 0,
			RasterRotation.Clockwise90        => 1,
			RasterRotation.Half               => 2,
			RasterRotation.Counterclockwise90 => 3,
			_                                 => throw new NotSupportedException(),
		};
	}

	/// <summary>
	/// Gives the rotation for a number of quarter turns clockwise.
	/// </summary>
	/// <param name="turns">0 to 3.</param>
	/// <returns>The rotation.</returns>
	private static RasterRotation ToRotation(int turns)
	{
		return turns switch
		{
			1 => RasterRotation.Clockwise90,
			2 => RasterRotation.Half,
			3 => RasterRotation.Counterclockwise90,
			_ => RasterRotation.None,
		};
	}

	/// <summary>
	/// Checks a band and its buffer.
	/// </summary>
	/// <param name="band">The band.</param>
	/// <param name="pixels">The buffer.</param>
	/// <exception cref="ArgumentOutOfRangeException">The band's size, rows or stride are invalid.</exception>
	/// <exception cref="ArgumentException">The buffer is too small.</exception>
	/// <exception cref="NotSupportedException">The band's pixel format isn't one this version knows.</exception>
	private static void CheckBand(RasterBand band, Span<byte> pixels)
	{
		ArgumentOutOfRangeException.ThrowIfLessThan(band.PageWidth, 1, nameof(band));
		ArgumentOutOfRangeException.ThrowIfLessThan(band.PageHeight, 1, nameof(band));
		ArgumentOutOfRangeException.ThrowIfLessThan(band.Height, 1, nameof(band));

		if (band.Top < 0 || band.Top + band.Height > band.PageHeight)
		{
			string message = ExceptionMessages.FormatBandOutsidePage(band.Top, band.Top + band.Height, band.PageHeight);

			throw new ArgumentOutOfRangeException(nameof(band), band, message);
		}

		ArgumentOutOfRangeException.ThrowIfLessThan((long)band.Stride, (long)band.PageWidth * band.BytesPerPixel, nameof(band));

		if (pixels.Length < band.ByteCount)
		{
			throw new ArgumentException(ExceptionMessages.FormatPixelsTooSmall(pixels.Length, band.ByteCount), nameof(pixels));
		}
	}

	/// <summary>
	/// Widens grey pixels to 32-bit colour.
	/// </summary>
	/// <param name="grey">One byte a pixel.</param>
	/// <param name="colour">Four bytes a pixel, B, G, R and unused.</param>
	private static void GreyToColour(ReadOnlySpan<byte> grey, Span<byte> colour)
	{
		for (int x = 0; x < grey.Length; x++)
		{
			byte value = grey[x];
			int at = x * 4;
			colour[at] = value;
			colour[at + 1] = value;
			colour[at + 2] = value;
			colour[at + 3] = PreviewDocument.White;
		}
	}

	/// <summary>
	/// Renders the document's page, as printing does: black and white only without smoothing, then thresholded.
	/// </summary>
	/// <param name="pageIndex">The page.</param>
	/// <param name="area">The page's size and the rows to render.</param>
	/// <param name="pixels">Receives the rows.</param>
	/// <param name="options">The caller's options, for jobs that aren't black and white.</param>
	private void RenderContent(int pageIndex, RasterBand area, Span<byte> pixels, RasterRenderOptions? options)
	{
		if (!this.isBiLevel)
		{
			this.document.RenderBand(pageIndex, area, pixels, options);

			return;
		}

		if (this.canTurnOffSmoothing)
		{
			try
			{
				this.document.RenderBand(pageIndex, area, pixels, BiLevelRendering.SharpEdges);
			}
			catch (NotSupportedException)
			{
				// Rendered with the defaults instead, as printing does
				this.document.RenderBand(pageIndex, area, pixels);
				this.canTurnOffSmoothing = false;
			}
		}
		else
		{
			this.document.RenderBand(pageIndex, area, pixels);
		}

		for (int row = 0; row < area.Height; row++)
		{
			BiLevelRendering.Threshold(pixels.Slice(row * area.Stride, area.PageWidth * area.BytesPerPixel), area.PixelFormat);
		}
	}

	/// <summary>
	/// Gets a page, checking the index and that the document is open.
	/// </summary>
	/// <param name="pageIndex">The zero-based page index.</param>
	/// <returns>The page.</returns>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="pageIndex"/> is not a valid page
	/// index.</exception>
	/// <exception cref="ObjectDisposedException">The document has been disposed.</exception>
	private PreviewPage GetPage(int pageIndex)
	{
		ObjectDisposedException.ThrowIf(this.isDisposed, this);
		ArgumentOutOfRangeException.ThrowIfNegative(pageIndex);
		ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(pageIndex, this.pages.Length);

		return this.pages[pageIndex];
	}
}
