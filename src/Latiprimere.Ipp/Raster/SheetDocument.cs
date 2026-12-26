using Latiprimere.Ipp.Documents;
using Latiprimere.Rendering;

namespace Latiprimere.Ipp.Raster;

/// <summary>
/// A document whose pages are sheets with several of another document's pages on each, placed by
/// <see cref="SheetLayout"/> (ADR 0083). Whatever renders a document's pages, the raster encoder, the Windows spooler's
/// GDI path or the preview, renders sheets through it without knowing.
/// </summary>
/// <remarks>
/// The pages chosen are placed in order, so page ranges are applied before, and copies and two-sided printing count
/// the sheets. It doesn't own the document it places: the caller disposes that.
/// </remarks>
internal class SheetDocument : IRasterDocument
{
	private readonly IReadOnlyList<int> pages; // The document's pages chosen, zero-based, in the order placed; -1 is blank
	private byte[] cellBand = [];              // A cell's rows, rendered before they are copied to the sheet

	/// <summary>
	/// Initialises a new instance of the <see cref="SheetDocument"/> class.
	/// </summary>
	/// <param name="document">The document whose pages are placed.</param>
	/// <param name="pages">Its pages chosen, zero-based, in the order placed; at least one.</param>
	/// <param name="layout">How they are placed.</param>
	protected SheetDocument(IRasterDocument document, IReadOnlyList<int> pages, SheetLayout layout)
	{
		this.Document = document;
		this.pages = pages;
		this.Layout = layout;
	}

	/// <inheritdoc/>
	public int PageCount
	{
		get
		{
			return (this.pages.Count + this.Layout.PagesPerSheet - 1) / this.Layout.PagesPerSheet;
		}
	}

	/// <summary>Gets the document whose pages are placed.</summary>
	protected IRasterDocument Document { get; }

	/// <summary>Gets how the pages are placed.</summary>
	protected SheetLayout Layout { get; }

	/// <summary>
	/// Places a document's pages on sheets, or gives the document back when there is one page per sheet.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="pageRanges">The pages to print, applied before they are placed; empty for all.</param>
	/// <param name="pagesPerSheet">The pages on each sheet.</param>
	/// <param name="paper">The paper's size, as it is fed.</param>
	/// <param name="orientation">The job's orientation, which decides the sheet's shape.</param>
	/// <returns>The sheets, which draw on a Windows device context too when the document does; or the document.
	/// </returns>
	/// <exception cref="ArgumentException">The page ranges leave no pages.</exception>
	internal static IRasterDocument Create
	(
		IRasterDocument          document,
		IReadOnlyList<PageRange> pageRanges,
		int                      pagesPerSheet,
		PageSize                 paper,
		PageOrientation          orientation
	)
	{
		ArgumentNullException.ThrowIfNull(document);

		if (pagesPerSheet <= 1)
		{
			return document;
		}

		IReadOnlyList<int> pages = PageSelection.Select(pageRanges, document.PageCount);

		if (pages.Count == 0)
		{
			// An empty document stays empty
			return document;
		}

		return SheetDocument.Create(document, pages, pagesPerSheet, SheetLayout.GetSheetSize(paper, orientation));
	}

	/// <summary>
	/// Lays out a document's pages as a booklet: two on each side of a sheet, in the order that reads right when the
	/// sheets are printed two-sided on the short edge, folded and stacked (ADR 0084).
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="pageRanges">The pages to print, before they are laid out; empty for all of them.</param>
	/// <param name="paper">The paper, as it is fed.</param>
	/// <returns>The sides, one page each; the document itself when it has no pages to print.</returns>
	internal static IRasterDocument CreateBooklet(IRasterDocument document, IReadOnlyList<PageRange> pageRanges, PageSize paper)
	{
		ArgumentNullException.ThrowIfNull(document);

		return SheetDocument.CreateBookletOfPages(document, PageSelection.Select(pageRanges, document.PageCount), paper);
	}

	/// <summary>
	/// Lays out chosen pages of a document as a booklet.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="pages">The pages, zero-based, in reading order.</param>
	/// <param name="paper">The paper, as it is fed.</param>
	/// <returns>The sides; the document itself when there are no pages.</returns>
	internal static IRasterDocument CreateBookletOfPages(IRasterDocument document, IReadOnlyList<int> pages, PageSize paper)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(pages);

		if (pages.Count == 0)
		{
			return document;
		}

		int[] placed = SheetDocument.BookletOrder(pages.Count).Select(slot => slot < 0 ? -1 : pages[slot]).ToArray();
		SheetLayout layout = SheetLayout.ForBooklet(paper);

		return document is IPdfPageDrawer
			? new DrawingSheetDocument(document, placed, layout)
			: new SheetDocument(document, placed, layout);
	}

	/// <summary>
	/// Orders a booklet's pages: each sheet's front holds the last page not yet placed and the first, and its back the
	/// second and the second to last, so the folded sheets, stacked, read in order.
	/// </summary>
	/// <param name="count">The pages, padded to a multiple of four with blank pages.</param>
	/// <returns>For each side, its left page then its right, as read; -1 for a blank page.</returns>
	internal static int[] BookletOrder(int count)
	{
		ArgumentOutOfRangeException.ThrowIfNegative(count);

		int padded = (count + 3) / 4 * 4;
		int[] order = new int[padded];

		for (int sheet = 0; sheet < padded / 4; sheet++)
		{
			order[(sheet * 4) + 0] = padded - 1 - (sheet * 2);
			order[(sheet * 4) + 1] = sheet * 2;
			order[(sheet * 4) + 2] = (sheet * 2) + 1;
			order[(sheet * 4) + 3] = padded - 2 - (sheet * 2);
		}

		return order.Select(page => page < count ? page : -1).ToArray();
	}

	/// <summary>
	/// Places the pages chosen of a document on sheets of a given size, or gives the document back when there is one
	/// page per sheet or none chosen.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="pages">Its pages chosen, zero-based, in the order placed.</param>
	/// <param name="pagesPerSheet">The pages on each sheet.</param>
	/// <param name="sheet">The sheet's size, the way up it is printed.</param>
	/// <returns>The sheets, which draw on a Windows device context too when the document does; or the document.
	/// </returns>
	internal static IRasterDocument Create(IRasterDocument document, IReadOnlyList<int> pages, int pagesPerSheet, PageSize sheet)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(pages);

		if (pagesPerSheet <= 1 || pages.Count == 0)
		{
			return document;
		}

		SheetLayout layout = SheetLayout.Choose(sheet, document.GetPageSize(pages[0]), pagesPerSheet);

		return document is IPdfPageDrawer
			? new DrawingSheetDocument(document, pages, layout)
			: new SheetDocument(document, pages, layout);
	}

	/// <inheritdoc/>
	public PageSize GetPageSize(int pageIndex)
	{
		this.CheckSheet(pageIndex);

		return this.Layout.Sheet;
	}

	/// <inheritdoc/>
	public void RenderBand(int pageIndex, RasterBand band, Span<byte> pixels, RasterRenderOptions? options = null)
	{
		this.CheckSheet(pageIndex);
		ArgumentOutOfRangeException.ThrowIfNegative(band.Top, nameof(band));
		ArgumentOutOfRangeException.ThrowIfLessThan(band.Height, 1, nameof(band));

		int bytesPerPixel = band.BytesPerPixel;
		int bandBytes = band.Stride * band.Height;

		if (pixels.Length < bandBytes)
		{
			throw new ArgumentException(null, nameof(pixels));
		}

		// White where no page is, as a rasteriser leaves a page's background
		pixels[..bandBytes].Fill(byte.MaxValue);

		foreach (Cell cell in this.GetCells(pageIndex, band.PageWidth, band.PageHeight, band.Rotation))
		{
			int top = Math.Max(band.Top, cell.Y);
			int bottom = Math.Min(band.Top + band.Height, cell.Y + cell.Height);

			if (top >= bottom || cell.X >= band.PageWidth)
			{
				continue;
			}

			// The cell's rows in this band, rendered as a page of the cell's size, then copied across
			int stride = cell.Width * bytesPerPixel;
			int rows = bottom - top;
			RasterBand cellBand = new RasterBand(cell.Width, cell.Height, top - cell.Y, rows, stride)
			{
				Rotation    = cell.Rotation,
				PixelFormat = band.PixelFormat
			};

			Span<byte> rendered = this.GetCellBand(stride * rows);
			this.Document.RenderBand(cell.PageIndex, cellBand, rendered, options);

			int copyWidth = Math.Min(cell.Width, band.PageWidth - cell.X) * bytesPerPixel;

			for (int row = 0; row < rows; row++)
			{
				int target = ((top - band.Top + row) * band.Stride) + (cell.X * bytesPerPixel);
				rendered.Slice(row * stride, copyWidth).CopyTo(pixels[target..]);
			}
		}
	}

	/// <inheritdoc/>
	/// <remarks>Does nothing: the document placed is the caller's.</remarks>
	public void Dispose()
	{
		GC.SuppressFinalize(this);
	}

	/// <summary>
	/// Works out where each page of a sheet goes, in pixels of the sheet as it is rendered.
	/// </summary>
	/// <param name="sheetIndex">The sheet, from 0.</param>
	/// <param name="width">The sheet's width as rendered, once turned.</param>
	/// <param name="height">The sheet's height as rendered, once turned.</param>
	/// <param name="rotation">How far the sheet is turned as it is rendered.</param>
	/// <returns>The pages and their places.</returns>
	internal IEnumerable<Cell> GetCells(int sheetIndex, int width, int height, RasterRotation rotation)
	{
		bool isQuarter = rotation is RasterRotation.Clockwise90 or RasterRotation.Counterclockwise90;

		// The sheet's size in pixels before it is turned
		int sheetWidth = isQuarter ? height : width;
		int sheetHeight = isQuarter ? width : height;
		double scaleX = sheetWidth / this.Layout.Sheet.WidthPoints;
		double scaleY = sheetHeight / this.Layout.Sheet.HeightPoints;
		int first = sheetIndex * this.Layout.PagesPerSheet;
		int count = Math.Min(this.Layout.PagesPerSheet, this.pages.Count - first);

		for (int slot = 0; slot < count; slot++)
		{
			int pageIndex = this.pages[first + slot];

			// A booklet's blank page: the sheet is white there
			if (pageIndex < 0)
			{
				continue;
			}

			(double x, double y, double w, double h, RasterRotation turn) = this.Layout.Place(slot, this.Document.GetPageSize(pageIndex));

			// Whole pixels, edges rounded so neighbouring cells meet
			int left = (int)Math.Round(x * scaleX);
			int top = (int)Math.Round(y * scaleY);
			int right = Math.Max(left + 1, (int)Math.Round((x + w) * scaleX));
			int bottom = Math.Max(top + 1, (int)Math.Round((y + h) * scaleY));

			(int cellX, int cellY, int cellWidth, int cellHeight) = SheetDocument.TurnRectangle
			(
				left, top, right - left, bottom - top, sheetWidth, sheetHeight, rotation
			);

			RasterRotation combined = (RasterRotation)(((int)turn + (int)rotation) % 4);

			yield return new Cell(pageIndex, cellX, cellY, cellWidth, cellHeight, combined);
		}
	}

	/// <summary>
	/// Works out where a rectangle on the sheet goes once the sheet is turned clockwise by a rotation.
	/// </summary>
	/// <param name="x">The rectangle's left on the sheet.</param>
	/// <param name="y">Its top.</param>
	/// <param name="width">Its width.</param>
	/// <param name="height">Its height.</param>
	/// <param name="sheetWidth">The sheet's width before it is turned.</param>
	/// <param name="sheetHeight">The sheet's height before it is turned.</param>
	/// <param name="rotation">The turn.</param>
	/// <returns>The rectangle on the turned sheet.</returns>
	internal static (int X, int Y, int Width, int Height) TurnRectangle
	(
		int            x,
		int            y,
		int            width,
		int            height,
		int            sheetWidth,
		int            sheetHeight,
		RasterRotation rotation
	)
	{
		return rotation switch
		{
			RasterRotation.Clockwise90 => (sheetHeight - y - height, x, height, width),
			RasterRotation.Half => (sheetWidth - x - width, sheetHeight - y - height, width, height),
			RasterRotation.Counterclockwise90 => (y, sheetWidth - x - width, height, width),
			_ => (x, y, width, height),
		};
	}

	/// <summary>
	/// Checks a sheet's index.
	/// </summary>
	/// <param name="sheetIndex">The index.</param>
	/// <exception cref="ArgumentOutOfRangeException">There is no such sheet.</exception>
	protected void CheckSheet(int sheetIndex)
	{
		ArgumentOutOfRangeException.ThrowIfNegative(sheetIndex);
		ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(sheetIndex, this.PageCount);
	}

	/// <summary>
	/// Gets the buffer a cell's rows are rendered into, of at least a size.
	/// </summary>
	/// <param name="length">The bytes needed.</param>
	/// <returns>The buffer, that long.</returns>
	private Span<byte> GetCellBand(int length)
	{
		if (this.cellBand.Length < length)
		{
			this.cellBand = new byte[length];
		}

		return this.cellBand.AsSpan(0, length);
	}

	/// <summary>
	/// A page of a sheet, and where it goes on the sheet as rendered.
	/// </summary>
	/// <param name="PageIndex">The page in the document placed, from 0.</param>
	/// <param name="X">Its left on the sheet, in pixels.</param>
	/// <param name="Y">Its top.</param>
	/// <param name="Width">Its width, once turned.</param>
	/// <param name="Height">Its height, once turned.</param>
	/// <param name="Rotation">How far it is turned.</param>
	internal readonly record struct Cell(int PageIndex, int X, int Y, int Width, int Height, RasterRotation Rotation);

	/// <summary>
	/// Sheets whose pages draw themselves on a Windows device context, for a document that does (ADR 0071).
	/// </summary>
	private sealed class DrawingSheetDocument : SheetDocument, IPdfPageDrawer
	{
		/// <summary>
		/// Initialises a new instance of the <see cref="DrawingSheetDocument"/> class.
		/// </summary>
		/// <param name="document">The document whose pages are placed; it draws them.</param>
		/// <param name="pages">Its pages chosen, zero-based, in the order placed.</param>
		/// <param name="layout">How they are placed.</param>
		internal DrawingSheetDocument(IRasterDocument document, IReadOnlyList<int> pages, SheetLayout layout)
			: base(document, pages, layout)
		{
		}

		/// <inheritdoc/>
		public void DrawPage(int pageIndex, nint deviceContext, int x, int y, int width, int height, RasterRotation rotation, bool grayscale)
		{
			this.CheckSheet(pageIndex);
			IPdfPageDrawer drawer = (IPdfPageDrawer)this.Document;

			foreach (Cell cell in this.GetCells(pageIndex, width, height, rotation))
			{
				drawer.DrawPage(cell.PageIndex, deviceContext, x + cell.X, y + cell.Y, cell.Width, cell.Height, cell.Rotation, grayscale);
			}
		}
	}
}
