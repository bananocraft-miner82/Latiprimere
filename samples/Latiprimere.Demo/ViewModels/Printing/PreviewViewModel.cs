using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Latiprimere.Demo.Presentation;
using Latiprimere.Demo.Resources;
using Latiprimere.Preview;
using Latiprimere.Rendering;

namespace Latiprimere.Demo.ViewModels.Printing;

/// <summary>
/// The Print tab's Preview: each page as it would print, on the chosen paper in the chosen orientation, with where
/// the printer can print on it. Latiprimere.Preview lays the document out with the code that prints it, so a PDF,
/// an image or text looks as the printout will (ADR 0074).
/// </summary>
internal sealed partial class PreviewViewModel : ObservableObject, IDisposable
{
	/// <summary>The width a page is rendered at, in pixels; the view scales it.</summary>
	public const int RenderWidth = 600;

	/// <summary>The most raw data shown as text.</summary>
	public const int MaxRawBytes = 4096;

	private const double MillimetresPerPoint = 25.4 / 72;
	private const byte LineFeed = 0x0A;                    // Kept as a line break when raw data is shown
	private const byte CarriageReturn = 0x0D;              // Left out when raw data is shown

	private readonly Func<IPdfRasterizer?> rasterizer;    // Latiprimere's rasteriser, or null without PDFium
	private PreviewDocument? document;                     // The document shown, open while it is

	/// <summary>
	/// Initialises a new instance of the <see cref="PreviewViewModel"/> class.
	/// </summary>
	/// <param name="rasterizer">Gives Latiprimere's rasteriser, or null when PDFium is turned off.</param>
	public PreviewViewModel(Func<IPdfRasterizer?> rasterizer)
	{
		ArgumentNullException.ThrowIfNull(rasterizer);

		this.rasterizer = rasterizer;
	}

	/// <summary>Gets or sets the page shown, or null when there is nothing to show.</summary>
	[ObservableProperty]
	public partial PreviewPicture? Picture { get; set; }

	/// <summary>Gets or sets the page shown, from 1.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(PageText))]
	[NotifyCanExecuteChangedFor(nameof(PreviousPageCommand), nameof(NextPageCommand))]
	public partial int PageNumber { get; set; }

	/// <summary>Gets or sets the number of pages.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(PageText))]
	[NotifyCanExecuteChangedFor(nameof(PreviousPageCommand), nameof(NextPageCommand))]
	public partial int PageCount { get; set; }

	/// <summary>Gets "Page 2 of 5", or empty with one page or none.</summary>
	public string PageText
	{
		get
		{
			return this.PageCount > 1 ? DemoStrings.FormatPreviewPage(this.PageNumber, this.PageCount) : string.Empty;
		}
	}

	/// <summary>Gets or sets why there is no preview, such as there being no PDFium, or null.</summary>
	[ObservableProperty]
	public partial string? Message { get; set; }

	/// <summary>Gets or sets a remark about the preview, such as raw data's being shown as text, or null.</summary>
	[ObservableProperty]
	public partial string? Note { get; set; }

	/// <summary>Gets or sets raw data, shown as text with its control characters escaped, or null.</summary>
	[ObservableProperty]
	public partial string? RawText { get; set; }

	/// <summary>
	/// Shows a document, from its first page.
	/// </summary>
	/// <param name="request">The document and the options that change how it looks.</param>
	/// <param name="cancellationToken">Cancelled when another preview is asked for, or the tab closes.</param>
	/// <returns>A task that completes once the first page is shown.</returns>
	public async Task ShowAsync(PreviewRequest request, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(request);

		this.Clear();

		try
		{
			if (request.Kind == ContentKind.Raw)
			{
				// The printer's own language, which only the printer can lay out
				this.RawText = request.Open == null ? null : PreviewViewModel.Escape(await PreviewViewModel.ReadAsync(request.Open, PreviewViewModel.MaxRawBytes, cancellationToken));
				this.Note = DemoStrings.PreviewRaw;
			}
			else
			{
				await this.OpenAsync(request, cancellationToken);
			}
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			this.Message = exception.Message;
		}
		catch (Exception exception) when (exception is PrintException or NotSupportedException)
		{
			// Not a document the rasteriser reads, or a PDF's password missing or wrong
			this.Message = ErrorPresenter.Describe(exception).Message;
		}

		this.PageNumber = this.PageCount > 0 ? 1 : 0;
		await this.ShowPageAsync(cancellationToken);
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		this.Clear();
	}

	/// <summary>
	/// Shows the page before.
	/// </summary>
	/// <returns>A task that completes once it is shown.</returns>
	[RelayCommand(CanExecute = nameof(HasPreviousPage))]
	private Task PreviousPageAsync()
	{
		this.PageNumber--;

		return this.ShowPageAsync(CancellationToken.None);
	}

	/// <summary>
	/// Shows the page after.
	/// </summary>
	/// <returns>A task that completes once it is shown.</returns>
	[RelayCommand(CanExecute = nameof(HasNextPage))]
	private Task NextPageAsync()
	{
		this.PageNumber++;

		return this.ShowPageAsync(CancellationToken.None);
	}

	/// <summary>Says whether there is a page before.</summary>
	/// <returns>Whether there is.</returns>
	private bool HasPreviousPage()
	{
		return this.PageNumber > 1;
	}

	/// <summary>Says whether there is a page after.</summary>
	/// <returns>Whether there is.</returns>
	private bool HasNextPage()
	{
		return this.PageNumber < this.PageCount;
	}

	/// <summary>
	/// Opens the document's preview with the job's options: its paper, orientation, colour, scaling, borders and page
	/// ranges, and the printer's capabilities for its margins.
	/// </summary>
	/// <param name="request">The document.</param>
	/// <param name="cancellationToken">Cancels opening it.</param>
	/// <returns>A task that completes once it is open.</returns>
	private async Task OpenAsync(PreviewRequest request, CancellationToken cancellationToken)
	{
		IPdfRasterizer? pdf = this.rasterizer();

		if (pdf == null)
		{
			// Images and text are laid out as PDF, as they print, so every preview needs the renderer
			this.Message = DemoStrings.PreviewNeedsPdfium;

			return;
		}

		string? typed = request.Kind == ContentKind.Text ? request.Text : null;

		if (typed == null && request.Open == null)
		{
			return;
		}

		PrintOptions options = new PrintOptions
		{
			MediaSize   = request.Paper ?? MediaSize.A4,
			Orientation = request.Orientation,
			ColorMode   = request.ColorMode,
			Scaling     = request.Scaling,
			Borderless  = request.Borderless,
			PageRanges  = request.PageRanges,
		};

		// Read while the preview opens; it doesn't need the stream after
		await using Stream? stream = typed == null ? request.Open!() : null;

		PrintContent content = request.Kind switch
		{
			ContentKind.Pdf when !string.IsNullOrEmpty(request.Password) => PrintContent.FromPdf(stream!, request.Password),
			ContentKind.Pdf or ContentKind.Document => PrintContent.FromPdf(stream!),
			ContentKind.Png  => PrintContent.FromPng(stream!),
			ContentKind.Jpeg => PrintContent.FromJpeg(stream!),
			_                => typed != null ? PrintContent.FromText(typed) : PrintContent.FromText(stream!, request.Encoding),
		};

		this.document = await new PrintPreview(pdf).OpenAsync(content, options, request.Capabilities, cancellationToken);
		this.PageCount = this.document.PageCount;
	}

	/// <summary>
	/// Draws the page chosen: rendered upright on its paper, in grey for monochrome and in black and white only
	/// without smoothing, as the printer gets it; faded when the page ranges leave it out.
	/// </summary>
	/// <param name="cancellationToken">Cancels rendering it.</param>
	/// <returns>A task that completes once it is drawn.</returns>
	private async Task ShowPageAsync(CancellationToken cancellationToken)
	{
		if (this.document is not PreviewDocument shown || this.PageNumber < 1)
		{
			this.Picture = null;

			return;
		}

		int index = this.PageNumber - 1;
		PageSize size = shown.GetPageSize(index);
		int width = PreviewViewModel.RenderWidth;
		int height = Math.Max(1, (int)Math.Round(width * size.HeightPoints / size.WidthPoints));

		// 32-bit whatever the job's colour, which the view draws; a grey page is widened. Rendering is CPU-bound and
		// synchronous, so off the UI thread
		RasterBand band = RasterBand.Create(width, height, 0, height, RasterPixelFormat.Bgra32);
		byte[] pixels = await Task.Run(
			() =>
			{
				byte[] rendered = new byte[band.ByteCount];

				shown.RenderBand(index, band, rendered);

				return rendered;
			},
			cancellationToken);

		this.Picture = new PreviewPicture
		{
			PaperWidth = size.WidthPoints * PreviewViewModel.MillimetresPerPoint,
			PaperHeight = size.HeightPoints * PreviewViewModel.MillimetresPerPoint,
			Margins = shown.GetPrinterMargins(index),
			Pixels = pixels,
			PixelWidth = width,
			PixelHeight = height,
			Dimmed = !shown.IsPrinted(index),
		};
	}

	/// <summary>
	/// Reads at most so many bytes of a document.
	/// </summary>
	/// <param name="open">Opens the document.</param>
	/// <param name="limit">The most to read.</param>
	/// <param name="cancellationToken">Cancels reading.</param>
	/// <returns>The bytes read.</returns>
	private static async Task<byte[]> ReadAsync(Func<Stream> open, int limit, CancellationToken cancellationToken)
	{
		await using Stream stream = open();
		byte[] buffer = new byte[limit];
		int total = 0;
		int read;

		while (total < limit && (read = await stream.ReadAsync(buffer.AsMemory(total, limit - total), cancellationToken)) > 0)
		{
			total += read;
		}

		return buffer[..total];
	}

	/// <summary>
	/// Shows raw data as text: printable characters and line breaks as they are, every other byte as its value in
	/// angle brackets, such as <c>&lt;1B&gt;</c> for ESC.
	/// </summary>
	/// <param name="bytes">The data.</param>
	/// <returns>The text.</returns>
	private static string Escape(byte[] bytes)
	{
		StringBuilder text = new StringBuilder();

		foreach (byte value in bytes)
		{
			if (value is (>= 0x20 and < 0x7F) or PreviewViewModel.LineFeed)
			{
				text.Append((char)value);
			}
			else if (value != PreviewViewModel.CarriageReturn)
			{
				text.Append('<').Append(value.ToString("X2", System.Globalization.CultureInfo.InvariantCulture)).Append('>');
			}
		}

		return text.ToString();
	}

	/// <summary>
	/// Lets go of what was shown, closing an open document.
	/// </summary>
	private void Clear()
	{
		this.document?.Dispose();
		this.document = null;
		this.Picture = null;
		this.Message = null;
		this.Note = null;
		this.RawText = null;
		this.PageCount = 0;
		this.PageNumber = 0;
	}
}
