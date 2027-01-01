using System.Diagnostics;
using Latiprimere.Ipp.Documents;
using Latiprimere.Ipp.Raster;
using Latiprimere.Preview.Resources;
using Latiprimere.Rendering;

namespace Latiprimere.Preview;

/// <summary>
/// Shows what a job will print, without a UI framework: each page of a PDF, image or text as Latiprimere would print
/// it, laid out by the code that prints it, as pixels or PNG (ADR 0074).
/// </summary>
/// <remarks>
/// <para>
/// <b>Exact where Latiprimere lays the document out:</b> on Windows, and for what direct IPP converts or sends as
/// raster. Where CUPS or the printer lays it out, such as a PDF to a printer that takes PDF, the preview is close, as
/// they fit pages much the same way, but not the same.
/// </para>
/// <para>
/// <b>Every format needs the rasteriser,</b> images and text too, as they are drawn through the PDF they're laid out
/// in. Raw data, in the printer's own language, can't be previewed.
/// </para>
/// <para>
/// <b>What opens, prints:</b> a preview fails as printing would, for text with a character Courier can't show, an
/// image too large, a PDF's wrong password, or page ranges that select no page.
/// </para>
/// <para>
/// <b>Several pages on each sheet</b> (<see cref="PrintOptions.PagesPerSheet"/>) are shown as the sheets, placed as
/// Latiprimere places them, with only the pages the page ranges choose (ADR 0083). <b>A booklet</b>
/// (<see cref="PrintOptions.Booklet"/>) is shown as its sides, in the order they print, as Latiprimere lays it out;
/// one a printer makes itself may differ in its margins (ADR 0084).
/// </para>
/// <para>
/// Thread-safe. The rasteriser takes one call at a time in a process, so previews and PDF jobs wait for each other.
/// </para>
/// </remarks>
public sealed partial class PrintPreview
{
	private const double SizeTolerance = 0.5;       // Millimetres a printer's paper may differ from the job's and match

	/// <summary>
	/// The most pages a preview may have: 10,000, as many as a document Latiprimere lays out. Each is described when
	/// the preview opens, so a PDF of millions of pages would otherwise take its time and memory then.
	/// </summary>
	internal const int MaxPages = 10_000;

	private readonly IPdfRasterizer rasterizer; // Draws every page

	/// <summary>
	/// Initialises a new instance of the <see cref="PrintPreview"/> class.
	/// </summary>
	/// <param name="rasterizer">The PDF rasteriser, such as Latiprimere.Rendering.Pdfium's.</param>
	/// <exception cref="ArgumentNullException"><paramref name="rasterizer"/> is <see langword="null"/>.</exception>
	public PrintPreview(IPdfRasterizer rasterizer)
	{
		ArgumentNullException.ThrowIfNull(rasterizer);

		this.rasterizer = rasterizer;
	}

	/// <summary>
	/// Opens a preview of a job on a printer, reading the printer's capabilities for its default paper, its margins and
	/// whether it prints in colour.
	/// </summary>
	/// <param name="content">What to print. Its stream is read from its position to its end, and isn't needed once
	/// this returns.</param>
	/// <param name="printer">The printer it is for.</param>
	/// <param name="options">How it is to be printed: <see cref="PrintOptions.Default"/> for the printer's
	/// defaults.</param>
	/// <param name="cancellationToken">A token to cancel reading the capabilities, and reading and laying out the content.</param>
	/// <returns>The preview. Dispose it when finished.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="content"/>, <paramref name="printer"/> or
	/// <paramref name="options"/> is <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException">Neither the options nor the printer give the paper, or the page ranges
	/// select no page.</exception>
	/// <exception cref="NotSupportedException">The content is raw data, or text with a character that can't be
	/// shown without an embedded font.</exception>
	/// <exception cref="PrintException">The printer couldn't be asked, or the content can't be read: a PDF that
	/// isn't one, or whose password is missing or wrong, or an image that is unreadable or too large; or a document of
	/// more than 10,000 pages.</exception>
	/// <exception cref="OperationCanceledException">The token was cancelled.</exception>
	/// <remarks>
	/// Neither overload has optional parameters, so more can be added later without breaking compiled callers (RS0026
	/// and RS0027 of the public API analyzer).
	/// </remarks>
	public async Task<PreviewDocument> OpenAsync(PrintContent content, IPrinter printer, PrintOptions options, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(content);
		ArgumentNullException.ThrowIfNull(printer);
		ArgumentNullException.ThrowIfNull(options);

		PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync(cancellationToken).ConfigureAwait(false);

		return await this.OpenAsync(content, options, capabilities, cancellationToken).ConfigureAwait(false);
	}

	/// <summary>
	/// Opens a preview of a job.
	/// </summary>
	/// <param name="content">What to print. Its stream is read from its position to its end, and isn't needed once
	/// this returns.</param>
	/// <param name="options">How it is to be printed, such as <see cref="PrintOptions.Default"/>. Its paper is needed,
	/// unless the capabilities give a default.</param>
	/// <param name="capabilities">The printer's capabilities, for its default paper, its margins and whether it
	/// prints in colour; or <see langword="null"/> when there is no printer, and the options give the paper.</param>
	/// <param name="cancellationToken">A token to cancel reading and laying out the content.</param>
	/// <returns>The preview. Dispose it when finished.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="content"/> or <paramref name="options"/> is
	/// <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException">Neither the options nor the capabilities give the paper, or the page
	/// ranges select no page.</exception>
	/// <exception cref="NotSupportedException">The content is raw data, or text with a character that can't be
	/// shown without an embedded font.</exception>
	/// <exception cref="PrintException">The content can't be read: a PDF that isn't one, or whose password is missing
	/// or wrong, or an image that is unreadable or too large; or a document of more than 10,000 pages.</exception>
	/// <exception cref="OperationCanceledException">The token was cancelled.</exception>
	/// <remarks>
	/// Neither overload has optional parameters, so more can be added later without breaking compiled callers (RS0026
	/// and RS0027 of the public API analyzer).
	/// </remarks>
	public async Task<PreviewDocument> OpenAsync(PrintContent content, PrintOptions options, PrinterCapabilities? capabilities, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(content);
		ArgumentNullException.ThrowIfNull(options);

		using Activity? span = PreviewTelemetry.StartOpenSpan(content.Format);

		try
		{
			PrintPreview.CheckFormat(content.Format);
			MediaSize paper = PrintPreview.FindPaper(options, capabilities);

			// Reading and laying out are blocking and CPU-bound, so they run off the caller's thread
			PreviewDocument document = await Task.Run(() => this.Open(content, options, capabilities, paper, cancellationToken), cancellationToken).ConfigureAwait(false);
			PreviewTelemetry.RecordOpened(span, document.PageCount);

			return document;
		}
		catch (Exception exception)
		{
			PreviewTelemetry.RecordException(span, exception, cancellationToken);
			throw;
		}
	}

	/// <summary>
	/// Works out the margins a printer can't print on for a paper, from its capabilities.
	/// </summary>
	/// <param name="capabilities">The capabilities, or <see langword="null"/>.</param>
	/// <param name="paper">The paper.</param>
	/// <returns>The margins, or <see langword="null"/> when not given for a paper of that size.</returns>
	internal static PageMargins? FindMargins(PrinterCapabilities? capabilities, MediaSize paper)
	{
		// By size, as a size from a name and the printer's own may differ in name, and a hair in size
		return capabilities?.PrintableAreas.FirstOrDefault
		(
			area => Math.Abs(area.Size.WidthMillimeters - paper.WidthMillimeters) < PrintPreview.SizeTolerance
				&& Math.Abs(area.Size.HeightMillimeters - paper.HeightMillimeters) < PrintPreview.SizeTolerance
		)?.Margins;
	}

	/// <summary>
	/// Works out the colour mode a job prints in.
	/// </summary>
	/// <param name="requested">The job's colour mode.</param>
	/// <param name="capabilities">The printer's capabilities, or <see langword="null"/>.</param>
	/// <returns>The mode: the job's, or for the printer's default, the printer's default, or grey or black and white
	/// for a printer that lists no colour; colour otherwise.</returns>
	internal static ColorMode ResolveColorMode(ColorMode requested, PrinterCapabilities? capabilities)
	{
		if (requested != ColorMode.PrinterDefault)
		{
			return requested;
		}

		if (capabilities?.DefaultColorMode is ColorMode mode and not ColorMode.PrinterDefault)
		{
			return mode;
		}

		IReadOnlyList<ColorMode> modes = capabilities?.ColorModes ?? [];

		if (modes.Count == 0 || modes.Contains(ColorMode.Color) || modes.Contains(ColorMode.Auto))
		{
			return ColorMode.Color;
		}

		return modes.Contains(ColorMode.Monochrome) ? ColorMode.Monochrome : ColorMode.BiLevel;
	}

	/// <summary>
	/// Turns a printer's margins as the paper is turned to show a page upright.
	/// </summary>
	/// <param name="margins">The margins on the paper as it feeds.</param>
	/// <param name="turn">How far the page is turned on the paper as it prints.</param>
	/// <returns>The margins on the page as shown.</returns>
	internal static PageMargins TurnMargins(PageMargins margins, RasterRotation turn)
	{
		return turn switch
		{
			// The page's top is along the paper's left edge
			RasterRotation.Counterclockwise90 => new PageMargins
			{
				TopMillimeters    = margins.LeftMillimeters,
				RightMillimeters  = margins.TopMillimeters,
				BottomMillimeters = margins.RightMillimeters,
				LeftMillimeters   = margins.BottomMillimeters
			},

			// Its top is along the right edge
			RasterRotation.Clockwise90 => new PageMargins
			{
				TopMillimeters    = margins.RightMillimeters,
				RightMillimeters  = margins.BottomMillimeters,
				BottomMillimeters = margins.LeftMillimeters,
				LeftMillimeters   = margins.TopMillimeters
			},

			// Upside down
			RasterRotation.Half => new PageMargins
			{
				TopMillimeters    = margins.BottomMillimeters,
				RightMillimeters  = margins.LeftMillimeters,
				BottomMillimeters = margins.TopMillimeters,
				LeftMillimeters   = margins.RightMillimeters
			},

			_ => margins,
		};
	}

	/// <summary>
	/// Refuses content that can't be previewed.
	/// </summary>
	/// <param name="format">The content's format.</param>
	/// <exception cref="NotSupportedException">It is raw data, or a format this version doesn't know.</exception>
	private static void CheckFormat(DocumentFormat format)
	{
		if (format == DocumentFormat.Raw)
		{
			throw new NotSupportedException(ExceptionMessages.RawContentNotPreviewed);
		}

		if (format != DocumentFormat.Pdf && !DocumentConverter.CanConvert(format))
		{
			throw new NotSupportedException(ExceptionMessages.FormatContentFormatNotPreviewed(format));
		}
	}

	/// <summary>
	/// Finds the paper a job prints on.
	/// </summary>
	/// <param name="options">The job's options.</param>
	/// <param name="capabilities">The printer's capabilities, or <see langword="null"/>.</param>
	/// <returns>The job's paper, or else the printer's default.</returns>
	/// <exception cref="ArgumentException">Neither gives one.</exception>
	private static MediaSize FindPaper(PrintOptions options, PrinterCapabilities? capabilities)
	{
		return options.MediaSize
			?? capabilities?.DefaultMediaSize
			?? throw new ArgumentException(ExceptionMessages.PaperUnknown, nameof(options));
	}

	/// <summary>
	/// Lays an image or text out as a PDF, as printing does.
	/// </summary>
	/// <param name="content">The image or text.</param>
	/// <param name="options">The job's options.</param>
	/// <param name="capabilities">The printer's capabilities, or <see langword="null"/>.</param>
	/// <param name="paper">The paper.</param>
	/// <returns>The PDF, from its start.</returns>
	private static MemoryStream LayOut(PrintContent content, PrintOptions options, PrinterCapabilities? capabilities, MediaSize paper)
	{
		// A booklet that couldn't print can't be previewed either, and is refused before any work (ADR 0084)
		Latiprimere.Ipp.BookletRules.Check(options, content.Format);

		// Laid out in the forward orientation, as Windows does, so the page is upright: a reverse orientation only
		// turns it on the paper (ADR 0067)
		PrintOptions forward = options with { Orientation = PageTurns.ToForward(options.Orientation) };

		return DocumentConverter.ToPdf(content, paper, forward, PrintPreview.FindMargins(capabilities, paper)).Pdf;
	}

	/// <summary>
	/// Reads the content and lays it out, as printing does.
	/// </summary>
	/// <param name="content">The content.</param>
	/// <param name="options">The job's options.</param>
	/// <param name="capabilities">The printer's capabilities, or <see langword="null"/>.</param>
	/// <param name="paper">The paper.</param>
	/// <param name="cancellationToken">Cancels it, between converting, opening and describing each page.</param>
	/// <returns>The preview.</returns>
	private PreviewDocument Open(PrintContent content, PrintOptions options, PrinterCapabilities? capabilities, MediaSize paper, CancellationToken cancellationToken)
	{
		cancellationToken.ThrowIfCancellationRequested();

		if (content.Format == DocumentFormat.Pdf)
		{
			return this.Open(content.Content, content.Format, content.Password, options, capabilities, paper, cancellationToken);
		}

		using MemoryStream pdf = PrintPreview.LayOut(content, options, capabilities, paper);
		cancellationToken.ThrowIfCancellationRequested();

		return this.Open(pdf, content.Format, null, options, capabilities, paper, cancellationToken);
	}

	/// <summary>
	/// Reads a PDF and places its pages on the paper, as printing does.
	/// </summary>
	/// <param name="pdf">The PDF, or the image or text laid out as one.</param>
	/// <param name="format">The format the content had.</param>
	/// <param name="password">The PDF's password, or <see langword="null"/>.</param>
	/// <param name="options">The job's options.</param>
	/// <param name="capabilities">The printer's capabilities, or <see langword="null"/>.</param>
	/// <param name="paper">The paper.</param>
	/// <param name="cancellationToken">Cancels it, between opening and describing each page.</param>
	/// <returns>The preview.</returns>
	private PreviewDocument Open
	(
		Stream               pdf,
		DocumentFormat       format,
		string?              password,
		PrintOptions         options,
		PrinterCapabilities? capabilities,
		MediaSize            paper,
		CancellationToken    cancellationToken
	)
	{
		// A booklet that couldn't print can't be previewed either (ADR 0084)
		Latiprimere.Ipp.BookletRules.Check(options, format);

		PageMargins? margins = PrintPreview.FindMargins(capabilities, paper);
		bool isReverse = PageTurns.IsReverse(options.Orientation);
		PageOrientation forward = PageTurns.ToForward(options.Orientation);
		bool isPdf = format == DocumentFormat.Pdf;
		IRasterDocument source = this.rasterizer.Open(pdf, new PdfOpenOptions { Password = password });

		try
		{
			cancellationToken.ThrowIfCancellationRequested();

			if (source.PageCount > PrintPreview.MaxPages)
			{
				throw new PrintException(ExceptionMessages.FormatTooManyPages(source.PageCount, PrintPreview.MaxPages));
			}

			// Several pages on each sheet are shown as the sheets, of the pages chosen, as they print: an image's or
			// text's sheet takes its laid-out page's orientation (ADR 0083)
			PageOrientation sheetOrientation = isPdf || source.PageCount == 0
				? options.Orientation
				: PageTurns.ToOrientation(source.GetPageSize(0).IsLandscape, isReverse);

			// A booklet is shown as its sides, the paper as it is fed, two pages on each, in the order they print (ADR 0084)
			IRasterDocument document = options.Booklet
				? SheetDocument.CreateBooklet(source, options.PageRanges, PrintPreview.ToPoints(paper.WidthMillimeters, paper.HeightMillimeters))
				: options.PagesPerSheet > 1
				? SheetDocument.Create(source, options.PageRanges, options.PagesPerSheet, PrintPreview.ToPoints(paper.WidthMillimeters, paper.HeightMillimeters), sheetOrientation)
				: source;

			HashSet<int> printed = ReferenceEquals(document, source)
				? [.. PageSelection.Select(options.PageRanges, document.PageCount)]
				: [.. Enumerable.Range(0, document.PageCount)];

			bool isLandscapePaper = paper.WidthMillimeters > paper.HeightMillimeters;
			List<PreviewPage> pages = new List<PreviewPage>(document.PageCount);

			for (int pageIndex = 0; pageIndex < document.PageCount; pageIndex++)
			{
				cancellationToken.ThrowIfCancellationRequested();
				PageSize contentSize = document.GetPageSize(pageIndex);

				// A PDF's page is placed in the job's orientation; an image's or text's page is laid out in it already
				// A booklet's side is the paper as it is fed, never turned again
				PageOrientation placement = isPdf && !options.Booklet ? forward : PageOrientation.PrinterDefault;
				PageOrientation printedIn = options.Booklet
					? PageOrientation.PrinterDefault
					: isPdf ? options.Orientation : PageTurns.ToOrientation(contentSize.IsLandscape, isReverse);

				// The paper turned, if need be, so the page is upright on it
				bool turns = PagePlacement.WantsLandscape(contentSize, placement) != isLandscapePaper;
				double widthMillimetres = turns ? paper.HeightMillimeters : paper.WidthMillimeters;
				double heightMillimetres = turns ? paper.WidthMillimeters : paper.HeightMillimeters;

				PageMargins? shownMargins = options.Borderless
					? PageMargins.None
					: margins is null ? null : PrintPreview.TurnMargins(margins, PagePlacement.Turn(contentSize, printedIn, isLandscapePaper));

				pages.Add(new PreviewPage
				(
					PrintPreview.ToPoints(widthMillimetres, heightMillimetres),
					widthMillimetres,
					heightMillimetres,
					contentSize,
					placement,
					printed.Contains(pageIndex),
					shownMargins
				));
			}

			ColorMode colorMode = PrintPreview.ResolveColorMode(options.ColorMode, capabilities);
			bool isGrey = colorMode is ColorMode.Monochrome or ColorMode.BiLevel;
			RasterPixelFormat pixelFormat = isGrey ? RasterPixelFormat.Gray8 : RasterPixelFormat.Bgra32;

			return new PreviewDocument(document, pages, paper, pixelFormat, colorMode == ColorMode.BiLevel, source);
		}
		catch
		{
			source.Dispose();
			throw;
		}
	}

	/// <summary>
	/// Converts a size on paper to points.
	/// </summary>
	/// <param name="widthMillimetres">The width.</param>
	/// <param name="heightMillimetres">The height.</param>
	/// <returns>The size in points.</returns>
	private static PageSize ToPoints(double widthMillimetres, double heightMillimetres)
	{
		return new PageSize
		(
			Units.MillimetresToPoints(widthMillimetres),
			Units.MillimetresToPoints(heightMillimetres)
		);
	}
}
