using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using Latiprimere.Rendering.Pdfium.Interop;
using Latiprimere.Rendering.Pdfium.Resources;

namespace Latiprimere.Rendering.Pdfium;

/// <summary>
/// A PDF opened in PDFium, rendered one band at a time, or drawn onto a Windows device context.
/// </summary>
/// <remarks>
/// The most recently rendered page stays loaded, because banded rendering asks for the same page many times in a row.
/// </remarks>
internal sealed unsafe class PdfiumDocument : IRasterDocument, IPdfPageDrawer
{
	private readonly IntPtr data;            // Native copy of the PDF bytes, read by PDFium until it closes
	private IntPtr document;                 // PDFium document handle
	private IntPtr loadedPage = IntPtr.Zero; // The page kept loaded between bands
	private int loadedPageIndex = -1;        // Index of the loaded page, or -1
	private bool isDisposed = false;         // Whether Dispose has run

	/// <summary>
	/// Initialises a new instance of the <see cref="PdfiumDocument"/> class.
	/// </summary>
	/// <param name="document">The PDFium document handle. The new instance owns it.</param>
	/// <param name="data">The native memory holding the PDF bytes. The new instance owns it.</param>
	/// <param name="pageCount">The number of pages.</param>
	internal PdfiumDocument(IntPtr document, IntPtr data, int pageCount)
	{
		this.document = document;
		this.data = data;
		this.PageCount = pageCount;
	}

	/// <summary>
	/// Finalises an instance of the <see cref="PdfiumDocument"/> class, releasing PDFium resources if Dispose was not
	/// called.
	/// </summary>
	~PdfiumDocument()
	{
		this.ReleaseWithoutWaiting();
	}

	/// <inheritdoc/>
	public int PageCount { get; }

	/// <summary>
	/// Gets the longest a band may take to render before it is abandoned, or <see cref="Timeout.InfiniteTimeSpan"/>
	/// for no limit (<see cref="PdfiumOptions.RenderTimeout"/>, ADR 0058).
	/// </summary>
	internal TimeSpan RenderTimeout { get; init; } = PdfiumOptions.DefaultRenderTimeout;

	/// <summary>
	/// Gets the PDFium document handle, for pages to be imported from it. Use it while holding
	/// <see cref="PdfiumLibrary.Lock"/>, before the document is disposed.
	/// </summary>
	internal IntPtr Handle
	{
		get
		{
			ObjectDisposedException.ThrowIf(this.isDisposed, this);

			return this.document;
		}
	}

	/// <summary>
	/// Gets the budget the PDF bytes were reserved from, or <see langword="null"/> if there is none
	/// (<see cref="PdfiumOptions.MaxOpenDocumentBytes"/>, ADR 0060).
	/// </summary>
	internal PdfiumMemoryBudget? Budget { get; init; }

	/// <summary>
	/// Gets the bytes reserved from <see cref="Budget"/> for the PDF, released once they are freed.
	/// </summary>
	internal long ReservedBytes { get; init; }

	/// <inheritdoc/>
	public PageSize GetPageSize(int pageIndex)
	{
		this.ValidatePageIndex(pageIndex);

		lock (PdfiumLibrary.Lock)
		{
			PdfiumLibrary.ReleasePending();

			// Again under the lock: Dispose on another thread may have closed the document since the first check
			ObjectDisposedException.ThrowIf(this.isDisposed, this);
			PdfiumNative.GetPageSizeByIndex(this.document, pageIndex, out PdfiumSize size);

			return new PageSize(size.Width, size.Height);
		}
	}

	/// <inheritdoc/>
	public void RenderBand(int pageIndex, RasterBand band, Span<byte> pixels, RasterRenderOptions? options = null)
	{
		this.ValidatePageIndex(pageIndex);
		PdfiumDocument.ValidateBand(band);

		if (pixels.Length < band.ByteCount)
		{
			string message = ExceptionMessages.FormatPixelBufferTooSmall(pixels.Length, band.ByteCount);

			throw new ArgumentException(message, nameof(pixels));
		}

		// The pixels stay pinned while PDFium writes into them
		fixed (byte* firstRow = pixels)
		{
			lock (PdfiumLibrary.Lock)
			{
				PdfiumLibrary.ReleasePending();

				// Again under the lock: Dispose on another thread may have closed the document since the first check
				ObjectDisposedException.ThrowIf(this.isDisposed, this);
				IntPtr page = this.LoadPage(pageIndex);
				PdfiumDocument.RenderInto(page, pageIndex, band, firstRow, options ?? RasterRenderOptions.Default, this.RenderTimeout);
			}
		}
	}

	/// <inheritdoc/>
	/// <remarks>
	/// PDFium draws in its EMF print mode, as Chromium prints (ADR 0071). It can't be paused, so
	/// <see cref="PdfiumOptions.RenderTimeout"/> doesn't apply: a page takes as long as it takes, and holds up every
	/// other PDF rendered in the process meanwhile, as PDFium renders one page at a time.
	/// </remarks>
	public void DrawPage(int pageIndex, nint deviceContext, int x, int y, int width, int height, RasterRotation rotation, bool grayscale)
	{
		this.ValidatePageIndex(pageIndex);

		ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
		ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);

		if (rotation is < RasterRotation.None or > RasterRotation.Counterclockwise90)
		{
			throw new ArgumentOutOfRangeException(nameof(rotation), rotation, null);
		}

		if (deviceContext == 0)
		{
			throw new ArgumentException(ExceptionMessages.DeviceContextRequired, nameof(deviceContext));
		}

		// FPDF_RenderPage and FPDF_SetPrintMode exist only in PDFium's Windows builds
		if (!OperatingSystem.IsWindows())
		{
			throw new PlatformNotSupportedException(ExceptionMessages.DrawingNeedsWindows);
		}

		lock (PdfiumLibrary.Lock)
		{
			PdfiumLibrary.ReleasePending();

			// Again under the lock: Dispose on another thread may have closed the document since the first check
			ObjectDisposedException.ThrowIf(this.isDisposed, this);
			IntPtr page = this.LoadPage(pageIndex);

			// The print mode is PDFium's, not the document's, so it is set each time, under the lock. It can't fail
			// for a mode PDFium has
			_ = PdfiumNative.SetPrintMode(PdfiumConstants.PrintModeEmf);

			int flags = PdfiumConstants.RenderAnnotations | PdfiumConstants.RenderPrinting;

			if (grayscale)
			{
				// Grey before the driver sees it, as for pixels, since drivers may ignore the DEVMODE's colour setting
				flags |= PdfiumConstants.RenderGrayscale;
			}

			PdfiumNative.RenderPage(deviceContext, page, x, y, width, height, (int)rotation, flags);
		}
	}

	/// <summary>
	/// Closes the document and frees its memory.
	/// </summary>
	public void Dispose()
	{
		this.Release();
		GC.SuppressFinalize(this);
	}

	/// <summary>
	/// Renders a band of a loaded page into the caller's pixels. Call while holding the PDFium lock.
	/// </summary>
	/// <param name="page">The loaded page.</param>
	/// <param name="pageIndex">The page's index, for the message if it takes too long.</param>
	/// <param name="band">The band.</param>
	/// <param name="firstRow">The first byte of the pixel buffer.</param>
	/// <param name="options">How to render.</param>
	/// <param name="timeout">The longest the band may take, or <see cref="Timeout.InfiniteTimeSpan"/>.</param>
	/// <exception cref="PrintException">PDFium could not create the bitmap, or the band took longer than
	/// <paramref name="timeout"/>.</exception>
	internal static void RenderInto
	(
		IntPtr              page,
		int                 pageIndex,
		RasterBand          band,
		byte*               firstRow,
		RasterRenderOptions options,
		TimeSpan            timeout
	)
	{
		// PDFium turns colours to grey itself when it draws into a grey bitmap
		int format = band.PixelFormat == RasterPixelFormat.Gray8
			? PdfiumConstants.BitmapFormatGray
			: PdfiumConstants.BitmapFormatBgrx;

		IntPtr bitmap = PdfiumNative.CreateBitmap(band.PageWidth, band.Height, format, firstRow, band.Stride);

		if (bitmap == IntPtr.Zero)
		{
			throw new PrintException(ExceptionMessages.BitmapCreateFailed);
		}

		try
		{
			// Paint white, then draw the page shifted up so only this band's rows land in the bitmap
			// The result is ignored: filling a valid bitmap can't fail
			_ = PdfiumNative.FillRect(bitmap, 0, 0, band.PageWidth, band.Height, PdfiumConstants.White);

			// PDFium turns the page itself, in quarter turns clockwise, into the band's (turned) page size
			PdfiumDocument.RenderWithDeadline(page, pageIndex, bitmap, band, PdfiumDocument.GetRenderFlags(options), timeout);
		}
		finally
		{
			PdfiumNative.DestroyBitmap(bitmap);
		}
	}

	/// <summary>
	/// Checks a band's geometry.
	/// </summary>
	/// <param name="band">The band.</param>
	/// <exception cref="ArgumentOutOfRangeException">The band's geometry is invalid.</exception>
	/// <exception cref="NotSupportedException">The band's pixel format isn't one this version knows.</exception>
	private static void ValidateBand(RasterBand band)
	{
		// First, as the stride check below needs the format's size
		int bytesPerPixel = band.BytesPerPixel;

		bool isInsidePage = band.PageWidth > 0
								&& band.PageHeight > 0
								&& band.Top >= 0
								&& band.Height > 0
								&& band.Top + band.Height <= band.PageHeight
								&& band.Rotation is >= RasterRotation.None and <= RasterRotation.Counterclockwise90;

		if (!isInsidePage)
		{
			throw new ArgumentOutOfRangeException(nameof(band), band, ExceptionMessages.BandOutsidePage);
		}

		// In long: a page wider than about 537 million pixels would wrap an int negative and let any stride through, so
		// PDFium alone would stand between the band and a write past the caller's pixels
		if (band.Stride < (long)band.PageWidth * bytesPerPixel)
		{
			throw new ArgumentOutOfRangeException(nameof(band), band, ExceptionMessages.StrideTooSmall);
		}
	}

	/// <summary>
	/// Renders a band progressively, pausing once the timeout has run out, so a page built to keep the renderer busy
	/// is abandoned rather than holding the PDFium lock, and so every other document, for good (ADR 0058). Call while
	/// holding the PDFium lock.
	/// </summary>
	/// <param name="page">The loaded page.</param>
	/// <param name="pageIndex">The page's index, for the message.</param>
	/// <param name="bitmap">The bitmap over the caller's pixels.</param>
	/// <param name="band">The band.</param>
	/// <param name="flags">The FPDF_* render flags.</param>
	/// <param name="timeout">The longest the band may take, or <see cref="Timeout.InfiniteTimeSpan"/>.</param>
	/// <exception cref="PrintException">The band took longer than <paramref name="timeout"/>.</exception>
	private static void RenderWithDeadline(IntPtr page, int pageIndex, IntPtr bitmap, RasterBand band, int flags, TimeSpan timeout)
	{
		// A local, so it stays put while PDFium holds a pointer to it
		long deadline = timeout == Timeout.InfiniteTimeSpan
			? long.MaxValue
			: Stopwatch.GetTimestamp() + (long)(timeout.TotalSeconds * Stopwatch.Frequency);

		PdfiumPause pause = PdfiumPause.Create(&deadline);

		try
		{
			int status = PdfiumNative.RenderPageBitmapStart
			(
				bitmap, page, 0, -band.Top, band.PageWidth, band.PageHeight, (int)band.Rotation, flags, &pause
			);

			// It pauses only once the deadline has passed, so a pause means the time is up. A failure leaves the
			// bitmap as drawn so far, as FPDF_RenderPageBitmap, which says nothing, did.
			if (status == PdfiumConstants.RenderToBeContinued)
			{
				string seconds = timeout.TotalSeconds.ToString("0.###", CultureInfo.CurrentCulture);

				throw new PrintException(ExceptionMessages.FormatPageRenderTimedOut(pageIndex + 1, seconds));
			}
		}
		finally
		{
			// Frees the progressive state, finished or not, so the page can be rendered again
			PdfiumNative.RenderPageClose(page);
		}
	}

	/// <summary>
	/// Gets PDFium's render flags for the options, always with annotations and for printing, as for paper.
	/// </summary>
	/// <param name="options">How to render.</param>
	/// <returns>The FPDF_* flags.</returns>
	private static int GetRenderFlags(RasterRenderOptions options)
	{
		int flags = PdfiumConstants.RenderAnnotations | PdfiumConstants.RenderPrinting;

		if (!options.SmoothText)
		{
			flags |= PdfiumConstants.RenderNoSmoothText;
		}

		if (!options.SmoothLines)
		{
			flags |= PdfiumConstants.RenderNoSmoothPath;
		}

		if (!options.SmoothImages)
		{
			flags |= PdfiumConstants.RenderNoSmoothImage;
		}

		return flags;
	}

	/// <summary>
	/// Returns the requested page, loading it if it isn't the one already loaded. Call while holding the PDFium lock.
	/// </summary>
	/// <param name="pageIndex">The zero-based page index.</param>
	/// <returns>The page handle.</returns>
	/// <exception cref="PrintException">PDFium could not load the page, or its form fields took too long.</exception>
	private IntPtr LoadPage(int pageIndex)
	{
		if (this.loadedPageIndex == pageIndex)
		{
			return this.loadedPage;
		}

		this.CloseLoadedPage();
		IntPtr page = PdfiumNative.LoadPage(this.document, pageIndex);

		if (page == IntPtr.Zero)
		{
			string message = ExceptionMessages.FormatPageLoadFailed(pageIndex + 1);

			throw new PrintException(message);
		}

		try
		{
			_ = PdfiumFields.Show(page, pageIndex, this.RenderTimeout);
		}
		catch
		{
			PdfiumNative.ClosePage(page);

			throw;
		}

		this.loadedPage = page;
		this.loadedPageIndex = pageIndex;

		return page;
	}

	/// <summary>
	/// Closes the loaded page, if any. Call while holding the PDFium lock.
	/// </summary>
	private void CloseLoadedPage()
	{
		if (this.loadedPage != IntPtr.Zero)
		{
			PdfiumNative.ClosePage(this.loadedPage);
			this.loadedPage = IntPtr.Zero;
			this.loadedPageIndex = -1;
		}
	}

	/// <summary>
	/// Checks the document is open and the page index is valid.
	/// </summary>
	/// <param name="pageIndex">The zero-based page index.</param>
	/// <exception cref="ObjectDisposedException">The document has been disposed.</exception>
	/// <exception cref="ArgumentOutOfRangeException">The page index is out of range.</exception>
	private void ValidatePageIndex(int pageIndex)
	{
		ObjectDisposedException.ThrowIf(this.isDisposed, this);
		ArgumentOutOfRangeException.ThrowIfNegative(pageIndex);
		ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(pageIndex, this.PageCount);
	}

	/// <summary>
	/// Releases the page, the document and the PDF bytes, once.
	/// </summary>
	private void Release()
	{
		bool isClosed;

		lock (PdfiumLibrary.Lock)
		{
			PdfiumLibrary.ReleasePending();
			isClosed = this.Close();
		}

		// PDFium may read the bytes until the document is closed, so free them last
		if (isClosed)
		{
			this.FreeData();
		}
	}

	/// <summary>
	/// Frees the PDF bytes and gives their reservation back to the budget. Call once, after closing the document.
	/// </summary>
	private void FreeData()
	{
		NativeMemory.Free((void*)this.data);
		this.Budget?.Release(this.ReservedBytes);
	}

	/// <summary>
	/// Releases the document without waiting for the PDFium lock, as the finaliser must: the finaliser thread serves
	/// the whole process, and another thread may be rendering. If the lock is held, the document is left for the
	/// next PDFium call to close. Call only when no other thread can use the document.
	/// </summary>
	/// <returns><see langword="true"/> if it was released now; <see langword="false"/> if it was left for later.</returns>
	internal bool ReleaseWithoutWaiting()
	{
		if (PdfiumLibrary.Lock.TryEnter())
		{
			bool isClosed;

			try
			{
				PdfiumLibrary.ReleasePending();
				isClosed = this.Close();
			}
			finally
			{
				PdfiumLibrary.Lock.Exit();
			}

			if (isClosed)
			{
				this.FreeData();
			}

			return true;
		}

		if (!this.isDisposed)
		{
			PdfiumLibrary.QueueRelease(this.document, this.loadedPage, this.data, this.Budget, this.ReservedBytes);
			this.document = IntPtr.Zero;
			this.loadedPage = IntPtr.Zero;
			this.loadedPageIndex = -1;
			this.isDisposed = true;
		}

		return false;
	}

	/// <summary>
	/// Closes the loaded page and the document, but leaves their bytes. Call while holding the PDFium lock.
	/// </summary>
	/// <returns><see langword="true"/> if it closed them; <see langword="false"/> if they were already closed.</returns>
	private bool Close()
	{
		if (this.isDisposed)
		{
			return false;
		}

		this.CloseLoadedPage();
		PdfiumNative.CloseDocument(this.document);
		this.document = IntPtr.Zero;
		this.isDisposed = true;

		return true;
	}
}
