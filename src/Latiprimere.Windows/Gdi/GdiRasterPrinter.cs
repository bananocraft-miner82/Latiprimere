using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Latiprimere.Ipp.Documents;
using Latiprimere.Ipp.Raster;
using Latiprimere.Rendering;
using Latiprimere.Windows.Interop;
using Latiprimere.Windows.PrintTickets;
using Latiprimere.Windows.Resources;
using Latiprimere.Windows.Spooler;

namespace Latiprimere.Windows.Gdi;

/// <summary>
/// Prints rendered documents by drawing each page, band by band, onto a printer device context.
/// </summary>
/// <remarks>
/// For a monochrome job, each band is rendered in grey and drawn as an 8-bit bitmap of greys, in a quarter of the
/// memory, as well as the DEVMODE asking the driver for monochrome: some drivers ignore that setting (ADR 0054). A
/// black and white job is rendered so too, without smoothing, and each pixel made black or white; an auto job sets
/// each page to colour or monochrome as it has colour or not; and the reverse orientations are drawn upside down on
/// the driver's portrait or landscape page (ADR 0067). With <see cref="WindowsPdfRendering.Vector"/>, a document that
/// can draw onto a device context draws each page itself, as text, shapes and images, in the same place; the DEVMODE,
/// copies, page order and colour switching are the same either way (ADR 0071).
/// </remarks>
[SupportedOSPlatform("windows")]
internal sealed unsafe class GdiRasterPrinter : IGdiPrinter
{
	private readonly int maxRenderDpi;                 // Highest resolution pages are rendered at before GDI scales them to the device
	private readonly WindowsPdfRendering pdfRendering; // Whether pages are drawn as pixels or by the document itself
	private int isVectorFallbackLogged;                // 1 once the fallback to pixels has been logged

	/// <summary>
	/// Initialises a new instance of the <see cref="GdiRasterPrinter"/> class.
	/// </summary>
	/// <param name="maxRenderDpi">
	/// The highest resolution to render pages at. Lower values send fewer pixels to the driver, which scales them up.
	/// </param>
	/// <param name="pdfRendering">Whether pages are drawn as pixels or, where the document can, as its drawing.</param>
	public GdiRasterPrinter(int maxRenderDpi = GdiRenderSettings.UnlimitedRenderDpi, WindowsPdfRendering pdfRendering = WindowsPdfRendering.Raster)
	{
		ArgumentOutOfRangeException.ThrowIfLessThan(maxRenderDpi, 1);
		this.maxRenderDpi = maxRenderDpi;
		this.pdfRendering = pdfRendering;
	}

	/// <summary>
	/// Gets whether pages are drawn as pixels or, where the document can, as its drawing.
	/// </summary>
	internal WindowsPdfRendering PdfRendering
	{
		get
		{
			return this.pdfRendering;
		}
	}

	/// <summary>
	/// Gets the highest resolution pages are rendered at, or <see cref="GdiRenderSettings.UnlimitedRenderDpi"/> for
	/// the device's own.
	/// </summary>
	internal int MaxRenderDpi
	{
		get
		{
			return this.maxRenderDpi;
		}
	}

	/// <inheritdoc/>
	public int PrintRasterDocument(GdiPrintRequest request, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(request);

		this.CheckRenderLimit(request);

		// Settings go in the DEVMODE before the device context exists; the driver may adjust them. Sheets of several
		// pages are the paper's own shape unless the job says otherwise, as on IPP (ADR 0083)
		bool isFirstPageLandscape = request.Options.PagesPerSheet == 1
									&& !request.Options.Booklet
									&& request.Pages.Count > 0
									&& request.Document.GetPageSize(request.Pages[0]).IsLandscape;

		(_, byte[] devModeBuffer) = GdiRasterPrinter.CreateDevMode(request, isFirstPageLandscape);

		fixed (byte* devModeData = devModeBuffer)
		{
			DevMode* devMode = (DevMode*)devModeData;

			// Before the device context exists, so a driver that capped the count is set to one copy when the
			// copies are rendered here
			int manualCopies = DevModeEditor.TakeOverCopies(ref *devMode, request.Options.Copies);

			using SafeDeviceContextHandle deviceContext = GdiNative.CreateDC
			(
				GdiConstants.PrinterDriverName,
				request.PrinterName,
				IntPtr.Zero,
				devMode
			);

			SpoolerErrors.ThrowIfFailed(!deviceContext.IsInvalid, nameof(GdiNative.CreateDC), request.PrinterName);

			// An auto job sets each page's colour through the driver, which needs its printer open (ADR 0067)
			using SafePrinterHandle? printerHandle = request.Options.ColorMode == ColorMode.Auto ? PrinterHandles.Open(request.PrinterName) : null;

			return this.PrintJob(deviceContext, request, manualCopies, devModeBuffer, printerHandle, cancellationToken);
		}
	}

	/// <inheritdoc/>
	public PageMargins? ReadMargins(string printerName, short? paperId, (short Width, short Length)? customPaper)
	{
		ArgumentNullException.ThrowIfNull(printerName);

		using SafePrinterHandle printerHandle = PrinterHandles.Open(printerName);
		int size = WinSpoolNative.DocumentProperties(IntPtr.Zero, printerHandle, printerName, null, null, 0);
		SpoolerErrors.ThrowIfFailed(size > 0, nameof(WinSpoolNative.DocumentProperties), printerName);

		// The paper set as a job's is, in portrait, and checked by the driver, which may adjust it
		byte[] requested = GdiRasterPrinter.ReadDefaultDevMode(printerHandle, printerName, size);
		byte[] validated = new byte[size];

		fixed (byte* requestedData = requested)
		fixed (byte* validatedData = validated)
		{
			DevMode* requestedMode = (DevMode*)requestedData;
			DevModeEditor.Apply(ref *requestedMode, PrintOptions.Default, paperId, binId: null, isFirstPageLandscape: false, customPaper);

			int result = WinSpoolNative.DocumentProperties
			(
				IntPtr.Zero, printerHandle, printerName, (DevMode*)validatedData, requestedMode,
				DevModeConstants.ModeInBuffer | DevModeConstants.ModeOutBuffer
			);

			SpoolerErrors.ThrowIfFailed(result > 0, nameof(WinSpoolNative.DocumentProperties), printerName);

			using SafeDeviceContextHandle context = GdiNative.CreateIC(GdiConstants.PrinterDriverName, printerName, IntPtr.Zero, (DevMode*)validatedData);

			if (context.IsInvalid)
			{
				return null;
			}

			DeviceGeometry geometry = GdiRasterPrinter.ReadDeviceGeometry(context);
			int printableWidth = GdiNative.GetDeviceCaps(context, GdiConstants.HorizontalResolution);
			int printableHeight = GdiNative.GetDeviceCaps(context, GdiConstants.VerticalResolution);

			return GdiRasterPrinter.ToMargins(geometry, printableWidth, printableHeight);
		}
	}

	/// <summary>
	/// Works out the margins on each side from a paper's geometry: the offsets give the left and top, and what is
	/// left of the paper beyond the printable area gives the right and bottom.
	/// </summary>
	/// <param name="geometry">The paper's geometry, in device pixels.</param>
	/// <param name="printableWidth">The printable width, in device pixels (<c>HORZRES</c>).</param>
	/// <param name="printableHeight">The printable height, in device pixels (<c>VERTRES</c>).</param>
	/// <returns>The margins in millimetres, or <see langword="null"/> for a driver that reports no resolution.</returns>
	internal static PageMargins? ToMargins(DeviceGeometry geometry, int printableWidth, int printableHeight)
	{
		if (geometry.DpiX <= 0 || geometry.DpiY <= 0)
		{
			return null;
		}

		double toMillimetresX = Units.MillimetresPerInch / geometry.DpiX;
		double toMillimetresY = Units.MillimetresPerInch / geometry.DpiY;

		return new PageMargins
		{
			TopMillimeters    = Math.Max(0, geometry.OffsetY) * toMillimetresY,
			BottomMillimeters = Math.Max(0, geometry.PaperHeight - printableHeight - geometry.OffsetY) * toMillimetresY,
			LeftMillimeters   = Math.Max(0, geometry.OffsetX) * toMillimetresX,
			RightMillimeters  = Math.Max(0, geometry.PaperWidth - printableWidth - geometry.OffsetX) * toMillimetresX
		};
	}

	/// <summary>
	/// Runs the job on an open device context, abandoning it if anything fails.
	/// </summary>
	/// <param name="deviceContext">The printer device context.</param>
	/// <param name="request">What to print.</param>
	/// <param name="copies">How many times to render the document.</param>
	/// <param name="devMode">The device context's DEVMODE, changed between pages for an auto job.</param>
	/// <param name="printerHandle">The printer, open for an auto job, to merge each page's colour through its driver;
	/// otherwise <see langword="null"/>.</param>
	/// <param name="cancellationToken">A token to abandon spooling.</param>
	/// <returns>The spooler's job ID.</returns>
	private int PrintJob
	(
		SafeDeviceContextHandle deviceContext,
		GdiPrintRequest         request,
		int                     copies,
		byte[]                  devMode,
		SafePrinterHandle?      printerHandle,
		CancellationToken       cancellationToken
	)
	{
		DeviceGeometry area = GdiRasterPrinter.ReadDeviceGeometry(deviceContext);

		// Several pages on each sheet, placed here on the paper the driver chose, so it works with any driver; copies
		// and two-sided printing then count the sheets (ADR 0083)
		request = GdiRasterPrinter.PlaceSheets(request, area);

		int jobId = GdiRasterPrinter.StartDocument(deviceContext, request);

		try
		{
			// Paused, or given its priority, before any page is drawn, so a held job can't start printing (ADR 0077)
			WindowsJobStart start = WindowsJobStart.From(request.Options);

			if (start.IsSet)
			{
				using SafePrinterHandle startHandle = PrinterHandles.Open(request.PrinterName);
				WinSpoolApi.ApplyJobStart(startHandle, (uint)jobId, start, request.PrinterName);
			}

			// Copies outermost, so the output is collated, unless the job asks for each page's copies together; only
			// the pages chosen (ADR 0056)
			BandBuffer buffer = new BandBuffer();
			IPdfPageDrawer? drawer = this.GetDrawer(request);
			BiLevelRendering rendering = new BiLevelRendering(request.Options.ColorMode == ColorMode.BiLevel);
			Dictionary<int, bool> pageHasColor = new Dictionary<int, bool>();
			bool canSetColor = printerHandle is not null;

			foreach (int pageIndex in GdiRasterPrinter.PrintOrder(request.Pages, copies, request.Options.Collate != false))
			{
				cancellationToken.ThrowIfCancellationRequested();

				// Grey before the driver sees it, since drivers may ignore the DEVMODE's colour setting; an auto job's
				// page in colour only if it has colour, the driver told so between pages (ADR 0067)
				RasterPixelFormat pixelFormat = request.Options.ColorMode is ColorMode.Monochrome or ColorMode.BiLevel
					? RasterPixelFormat.Gray8
					: RasterPixelFormat.Bgra32;

				if (request.Options.ColorMode == ColorMode.Auto)
				{
					if (!pageHasColor.TryGetValue(pageIndex, out bool hasColor))
					{
						hasColor = PageColorCheck.HasColor(request.Document, pageIndex);
						pageHasColor[pageIndex] = hasColor;
					}

					pixelFormat = hasColor ? RasterPixelFormat.Bgra32 : RasterPixelFormat.Gray8;

					// A driver that won't switch keeps its setting for the rest of the job, rather than failing it
					canSetColor = canSetColor && GdiRasterPrinter.SetPageColor(deviceContext, printerHandle!, request, devMode, hasColor);
				}

				if (drawer is not null)
				{
					GdiRasterPrinter.DrawPage(deviceContext, request, drawer, pageIndex, area, pixelFormat == RasterPixelFormat.Gray8);
				}
				else
				{
					this.PrintPage(deviceContext, request, pageIndex, area, buffer, pixelFormat, rendering);
				}
			}

			SpoolerErrors.ThrowIfFailed
			(
				GdiNative.EndDoc(deviceContext) > 0,
				nameof(GdiNative.EndDoc),
				request.PrinterName
			);
		}
		catch
		{
			// Remove the partial job from the queue, then report the original failure
			GdiNative.AbortDoc(deviceContext);

			throw;
		}

		return jobId;
	}

	/// <summary>
	/// Refuses a resolution above the render cap when the pages are rendered as pixels, which are rendered at no more
	/// than the cap, so would print at less than asked; the driver draws vectors itself, which the cap doesn't limit
	/// (ADR 0083).
	/// </summary>
	/// <param name="request">What to print.</param>
	/// <exception cref="NotSupportedException">The resolution is above the cap, and the pages are rendered as pixels.
	/// </exception>
	internal void CheckRenderLimit(GdiPrintRequest request)
	{
		if (request.Options.Resolution is PrintResolution resolution
			&& this.maxRenderDpi != GdiRenderSettings.UnlimitedRenderDpi
			&& Math.Max(resolution.Across, resolution.Down) > this.maxRenderDpi
			&& this.GetDrawer(request) is null)
		{
			throw new NotSupportedException(ExceptionMessages.FormatResolutionAboveRenderLimit(resolution, this.maxRenderDpi));
		}
	}

	/// <summary>
	/// Puts the job's pages on sheets of the driver's paper, when the job asks for several on each (ADR 0083) or for a
	/// booklet (ADR 0084).
	/// </summary>
	/// <param name="request">What to print.</param>
	/// <param name="area">The printer's geometry, whose paper is the sheet.</param>
	/// <returns>The request with the sheets as its document and pages, or the request as it was.</returns>
	internal static GdiPrintRequest PlaceSheets(GdiPrintRequest request, DeviceGeometry area)
	{
		if ((request.Options.PagesPerSheet <= 1 && !request.Options.Booklet) || request.Pages.Count == 0 || area.DpiX <= 0 || area.DpiY <= 0)
		{
			return request;
		}

		PageSize sheet = new PageSize(Units.DotsToPoints(area.PaperWidth, area.DpiX), Units.DotsToPoints(area.PaperHeight, area.DpiY));

		IRasterDocument sheets = request.Options.Booklet
			? SheetDocument.CreateBookletOfPages(request.Document, request.Pages, sheet)
			: SheetDocument.Create(request.Document, request.Pages, request.Options.PagesPerSheet, sheet);

		return request with { Document = sheets, Pages = Enumerable.Range(0, sheets.PageCount).ToList() };
	}

	/// <summary>
	/// Gets what draws the job's pages as their drawing: the document, with <see cref="WindowsPdfRendering.Vector"/>
	/// and a document that can; otherwise nothing, and the pages are drawn as pixels. A document that can't is logged,
	/// once (ADR 0071).
	/// </summary>
	/// <param name="request">What to print.</param>
	/// <returns>The drawer, or <see langword="null"/> to draw pixels.</returns>
	internal IPdfPageDrawer? GetDrawer(GdiPrintRequest request)
	{
		if (this.pdfRendering != WindowsPdfRendering.Vector)
		{
			return null;
		}

		if (request.Document is IPdfPageDrawer drawer)
		{
			return drawer;
		}

		if (Interlocked.Exchange(ref this.isVectorFallbackLogged, 1) == 0)
		{
			WindowsLog.VectorRenderingUnavailable(request.Logger, request.Document.GetType().FullName ?? request.Document.GetType().Name);
		}

		return null;
	}

	/// <summary>
	/// Has the document draw one page onto the device context, at actual size or shrunk to fit, centred, where
	/// <see cref="PrintPage"/> would draw its pixels (ADR 0071).
	/// </summary>
	/// <param name="deviceContext">The printer device context.</param>
	/// <param name="request">What to print.</param>
	/// <param name="drawer">The document, drawing its own pages.</param>
	/// <param name="pageIndex">The zero-based page index.</param>
	/// <param name="area">The printer's geometry.</param>
	/// <param name="grayscale">Whether to draw the page in grey, as its pixels would be.</param>
	private static void DrawPage
	(
		SafeDeviceContextHandle deviceContext,
		GdiPrintRequest         request,
		IPdfPageDrawer          drawer,
		int                     pageIndex,
		DeviceGeometry          area,
		bool                    grayscale
	)
	{
		SpoolerErrors.ThrowIfFailed
		(
			GdiNative.StartPage(deviceContext) > 0,
			nameof(GdiNative.StartPage),
			request.PrinterName
		);

		// The reverse orientations upside down, as for pixels (ADR 0067); a half turn keeps the page's size
		RasterRotation rotation = PageTurns.IsReverse(request.Options.Orientation) ? RasterRotation.Half : RasterRotation.None;
		PageLayout layout = PageLayout.Fit(request.Document.GetPageSize(pageIndex), area, GdiRenderSettings.UnlimitedRenderDpi);
		bool isReferenced = false;

		try
		{
			// The handle is held while the document draws on it
			deviceContext.DangerousAddRef(ref isReferenced);
			drawer.DrawPage(pageIndex, deviceContext.DangerousGetHandle(), layout.X, layout.Y, layout.Width, layout.Height, rotation, grayscale);
		}
		finally
		{
			if (isReferenced)
			{
				deviceContext.DangerousRelease();
			}
		}

		SpoolerErrors.ThrowIfFailed
		(
			GdiNative.EndPage(deviceContext) > 0,
			nameof(GdiNative.EndPage),
			request.PrinterName
		);
	}

	/// <summary>
	/// Lists the pages in the order they are printed, for the copies rendered here.
	/// </summary>
	/// <param name="pages">The zero-based pages chosen, in order.</param>
	/// <param name="copies">The copies rendered here: 1 when the driver makes them.</param>
	/// <param name="collate">Whether each copy is whole before the next, or each page's copies come together.</param>
	/// <returns>The pages, each as many times as it is printed.</returns>
	internal static IEnumerable<int> PrintOrder(IReadOnlyList<int> pages, int copies, bool collate)
	{
		return collate
			? Enumerable.Range(0, copies).SelectMany(_ => pages)
			: pages.SelectMany(page => Enumerable.Repeat(page, copies));
	}

	/// <summary>
	/// Renders one page and draws it, band by band.
	/// </summary>
	/// <param name="deviceContext">The printer device context.</param>
	/// <param name="request">What to print.</param>
	/// <param name="pageIndex">The zero-based page index.</param>
	/// <param name="area">The printer's geometry.</param>
	/// <param name="buffer">The reusable band buffer.</param>
	/// <param name="pixelFormat">The pixels to render the page in: grey for monochrome.</param>
	/// <param name="rendering">How bands are rendered: black and white only, or as they are.</param>
	private void PrintPage
	(
		SafeDeviceContextHandle deviceContext,
		GdiPrintRequest         request,
		int                     pageIndex,
		DeviceGeometry          area,
		BandBuffer              buffer,
		RasterPixelFormat       pixelFormat,
		BiLevelRendering        rendering
	)
	{
		SpoolerErrors.ThrowIfFailed
		(
			GdiNative.StartPage(deviceContext) > 0,
			nameof(GdiNative.StartPage),
			request.PrinterName
		);

		// The reverse orientations upside down on the driver's portrait or landscape page (ADR 0067)
		RasterRotation rotation = PageTurns.IsReverse(request.Options.Orientation) ? RasterRotation.Half : RasterRotation.None;

		PageLayout layout = PageLayout.Fit(request.Document.GetPageSize(pageIndex), area, this.maxRenderDpi);
		int rowsPerBand = layout.GetRowsPerBand(GdiRenderSettings.MaxBandBytes, pixelFormat);
		int stride = layout.GetStride(pixelFormat);
		byte[] pixels = buffer.Get((long)rowsPerBand * stride);

		int top = 0;

		while (top < layout.RenderHeight)
		{
			int rows = Math.Min(rowsPerBand, layout.RenderHeight - top);
			RasterBand band = new RasterBand(layout.RenderWidth, layout.RenderHeight, top, rows, stride) { PixelFormat = pixelFormat, Rotation = rotation };
			rendering.RenderBand(request.Document, pageIndex, band, pixels);

			GdiRasterPrinter.DrawBand(deviceContext, request.PrinterName, layout, band, pixels);
			top += band.Height;
		}

		SpoolerErrors.ThrowIfFailed
		(
			GdiNative.EndPage(deviceContext) > 0,
			nameof(GdiNative.EndPage),
			request.PrinterName
		);
	}

	/// <summary>
	/// Sets the device context to colour or monochrome for the next page, when it isn't already: the DEVMODE's colour
	/// is changed and merged through the driver, as a job's settings are, so a driver that keeps its own copy of the
	/// setting takes it, then given to <c>ResetDC</c>, which GDI allows between pages (ADR 0067).
	/// </summary>
	/// <param name="deviceContext">The printer device context, between pages.</param>
	/// <param name="printerHandle">The printer, open.</param>
	/// <param name="request">What is printed, for the printer's name and the logger.</param>
	/// <param name="devMode">The device context's DEVMODE, replaced by the merged one once the device context takes
	/// it.</param>
	/// <param name="color">Whether the page is in colour.</param>
	/// <returns>Whether the device context is set so; <see langword="false"/> when the driver wouldn't merge it or
	/// the device context wouldn't take it, which is logged.</returns>
	private static bool SetPageColor
	(
		SafeDeviceContextHandle deviceContext,
		SafePrinterHandle       printerHandle,
		GdiPrintRequest         request,
		byte[]                  devMode,
		bool                    color
	)
	{
		short wanted = color ? DevModeConstants.ColorColor : DevModeConstants.ColorMonochrome;
		byte[] requested = (byte[])devMode.Clone();
		byte[] merged = new byte[devMode.Length];

		fixed (byte* requestedData = requested)
		fixed (byte* mergedData = merged)
		{
			DevMode* settings = (DevMode*)requestedData;

			if (settings->Color == wanted)
			{
				return true;
			}

			settings->Color = wanted;
			settings->Fields |= DevModeConstants.FieldColor;

			bool isSet = WinSpoolNative.DocumentProperties
						 (
							 IntPtr.Zero, printerHandle, request.PrinterName, (DevMode*)mergedData, settings,
							 DevModeConstants.ModeInBuffer | DevModeConstants.ModeOutBuffer
						 ) > 0
						 && GdiNative.ResetDC(deviceContext, (DevMode*)mergedData) != IntPtr.Zero;

			if (!isSet)
			{
				WindowsLog.PageColorNotSet(request.Logger, request.PrinterName, Marshal.GetLastPInvokeError());

				return false;
			}
		}

		merged.CopyTo(devMode, 0);

		return true;
	}

	/// <summary>
	/// Draws a rendered band at its place on the page.
	/// </summary>
	/// <param name="deviceContext">The printer device context.</param>
	/// <param name="printerName">The printer name, for error messages.</param>
	/// <param name="layout">Where the page goes.</param>
	/// <param name="band">The band that was rendered.</param>
	/// <param name="pixels">The band's pixels.</param>
	private static void DrawBand(SafeDeviceContextHandle deviceContext, string printerName, PageLayout layout, RasterBand band, byte[] pixels)
	{
		// Where this band's rows land on the device, after any scaling
		(int deviceTop, int deviceHeight) = layout.MapBandToDevice(band.Top, band.Height);

		// A negative height marks the bitmap as top-down, matching the rasteriser's row order. Grey needs a colour
		// table of its 256 greys after the header; colour needs none
		GreyBitmapInfo info = band.PixelFormat == RasterPixelFormat.Gray8
			? GreyBitmapInfo.Create(band.PageWidth, band.Height)
			: new GreyBitmapInfo
			{
				Header = new BitmapInfoHeader
				{
					Size        = (uint)sizeof(BitmapInfoHeader),
					Width       = band.PageWidth,
					Height      = -band.Height,
					Planes      = 1,
					BitCount    = GdiConstants.BitsPerPixel,
					Compression = GdiConstants.BitmapUncompressed
				}
			};

		fixed (byte* bits = pixels)
		{
			int rowsDrawn = GdiNative.StretchDIBits
			(
				deviceContext,
				layout.X, deviceTop, layout.Width, deviceHeight,
				0, 0, band.PageWidth, band.Height,
				bits, &info.Header, GdiConstants.DibRgbColors, GdiConstants.SourceCopy
			);

			SpoolerErrors.ThrowIfFailed(rowsDrawn > 0, nameof(GdiNative.StretchDIBits), printerName);
		}
	}

	/// <summary>
	/// Starts the GDI job.
	/// </summary>
	/// <param name="deviceContext">The printer device context.</param>
	/// <param name="request">What to print.</param>
	/// <returns>The spooler's job ID.</returns>
	private static int StartDocument(SafeDeviceContextHandle deviceContext, GdiPrintRequest request)
	{
		fixed (char* documentName = request.DocumentName)
		fixed (char* outputFile = request.OutputFile)
		{
			GdiDocInfo docInfo = new GdiDocInfo
			{
				Size         = sizeof(GdiDocInfo),
				DocumentName = (IntPtr)documentName,
				Output       = (IntPtr)outputFile
			};

			int jobId = GdiNative.StartDoc(deviceContext, &docInfo);
			SpoolerErrors.ThrowIfFailed(jobId > 0, nameof(GdiNative.StartDoc), request.PrinterName);

			return jobId;
		}
	}

	/// <summary>
	/// Reads the printer's resolution, paper size and unprintable margins.
	/// </summary>
	/// <param name="deviceContext">The printer device context.</param>
	/// <returns>The geometry.</returns>
	private static DeviceGeometry ReadDeviceGeometry(SafeDeviceContextHandle deviceContext)
	{
		return new DeviceGeometry
		(
			GdiNative.GetDeviceCaps(deviceContext, GdiConstants.LogicalPixelsX),
			GdiNative.GetDeviceCaps(deviceContext, GdiConstants.LogicalPixelsY),
			GdiNative.GetDeviceCaps(deviceContext, GdiConstants.PhysicalWidth),
			GdiNative.GetDeviceCaps(deviceContext, GdiConstants.PhysicalHeight),
			GdiNative.GetDeviceCaps(deviceContext, GdiConstants.PhysicalOffsetX),
			GdiNative.GetDeviceCaps(deviceContext, GdiConstants.PhysicalOffsetY)
		);
	}

	/// <summary>
	/// Starts from a saved DEVMODE or the printer's default one, merges any Print Ticket onto it, applies the
	/// options, and lets the driver validate the result.
	/// </summary>
	/// <param name="request">The printer, the print options, the paper and tray chosen, and any saved DEVMODE and
	/// Print Ticket.</param>
	/// <param name="isFirstPageLandscape">Whether the first page is landscape.</param>
	/// <returns>The DEVMODE before the options were applied and the one to print with, each with the driver's private
	/// data.</returns>
	private static (byte[] Start, byte[] Merged) CreateDevMode(GdiJobSettings request, bool isFirstPageLandscape)
	{
		string printerName = request.PrinterName;
		using SafePrinterHandle printerHandle = PrinterHandles.Open(printerName);
		int size = WinSpoolNative.DocumentProperties(IntPtr.Zero, printerHandle, printerName, null, null, 0);
		SpoolerErrors.ThrowIfFailed(size > 0, nameof(WinSpoolNative.DocumentProperties), printerName);

		// Start from the saved DEVMODE, or the driver's defaults
		byte[] start = request.SavedDevMode ?? GdiRasterPrinter.ReadDefaultDevMode(printerHandle, printerName, size);

		// Then the Print Tickets, so the typed options still win, as they do over a saved DEVMODE (ADR 0031)
		start = PrintTicketMerger.Merge(printerName, start, request.PrintTickets);

		// A saved or merged DEVMODE may be larger than this driver's, so the buffer holds whichever is bigger
		byte[] requested = new byte[Math.Max(size, start.Length)];
		byte[] merged = new byte[size];
		start.CopyTo(requested, 0);
		int result;

		fixed (byte* requestedData = requested)
		fixed (byte* mergedData = merged)
		{
			DevMode* requestedMode = (DevMode*)requestedData;

			// Merge the changes through the driver, which drops or adjusts anything it can't do
			DevModeEditor.Apply
			(
				ref *requestedMode, request.Options, request.PaperId, request.BinId, isFirstPageLandscape,
				request.CustomPaper, request.MediaTypeId
			);

			result = WinSpoolNative.DocumentProperties
			(
				IntPtr.Zero, printerHandle, printerName, (DevMode*)mergedData, requestedMode,
				DevModeConstants.ModeInBuffer | DevModeConstants.ModeOutBuffer
			);

			SpoolerErrors.ThrowIfFailed(result > 0, nameof(WinSpoolNative.DocumentProperties), printerName);
		}

		return (start, merged);
	}

	/// <inheritdoc/>
	public DriverSettings? ShowSettings(GdiJobSettings settings, nint ownerWindow, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(settings);
		cancellationToken.ThrowIfCancellationRequested();

		string printerName = settings.PrinterName;
		(byte[] start, byte[] before) = GdiRasterPrinter.CreateDevMode(settings, isFirstPageLandscape: false);
		byte[] after = new byte[before.Length];
		using SafePrinterHandle printerHandle = PrinterHandles.Open(printerName);
		using DriverWindowCloser closer = new DriverWindowCloser(cancellationToken);
		int result;

		fixed (byte* beforeData = before)
		fixed (byte* afterData = after)
		{
			result = WinSpoolNative.DocumentProperties
			(
				ownerWindow, printerHandle, printerName, (DevMode*)afterData, (DevMode*)beforeData,
				DevModeConstants.ModeInBuffer | DevModeConstants.ModeInPrompt | DevModeConstants.ModeOutBuffer
			);
		}

		SpoolerErrors.ThrowIfFailed(result > 0, nameof(WinSpoolNative.DocumentProperties), printerName);
		cancellationToken.ThrowIfCancellationRequested();

		return result == DevModeConstants.ResultOk ? new DriverSettings(start, before, after) : null;
	}

	/// <summary>
	/// Reads the driver's default DEVMODE.
	/// </summary>
	/// <param name="printerHandle">The open printer.</param>
	/// <param name="printerName">The printer name.</param>
	/// <param name="size">The driver's DEVMODE size, with its private data.</param>
	/// <returns>The DEVMODE.</returns>
	private static byte[] ReadDefaultDevMode(SafePrinterHandle printerHandle, string printerName, int size)
	{
		byte[] defaults = new byte[size];

		fixed (byte* data = defaults)
		{
			int result = WinSpoolNative.DocumentProperties
			(
				IntPtr.Zero, printerHandle, printerName, (DevMode*)data, null, DevModeConstants.ModeOutBuffer
			);

			SpoolerErrors.ThrowIfFailed(result > 0, nameof(WinSpoolNative.DocumentProperties), printerName);
		}

		return defaults;
	}
}
