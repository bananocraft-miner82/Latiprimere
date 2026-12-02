using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Latiprimere.Demo.Presentation;
using Latiprimere.Demo.Resources;
using Latiprimere.Rendering;

namespace Latiprimere.Demo.ViewModels.Printing;

/// <summary>
/// The Print tab's Preview: the chosen paper in the chosen orientation, where the printer can print on it, and the
/// document on it. A PDF's pages are rendered by Latiprimere's own <see cref="IPdfRasterizer"/>; images and text are
/// placed as Latiprimere places them, which comes close to the printout but isn't the same.
/// </summary>
internal sealed partial class PreviewViewModel : ObservableObject, IDisposable
{
	/// <summary>The width a PDF page is rendered at, in pixels; the view scales it.</summary>
	public const int RenderWidth = 600;

	/// <summary>The most of a file the preview reads: an image, text or raw data.</summary>
	public const int MaxBytes = 32 * 1024 * 1024;

	/// <summary>The most raw data shown as text.</summary>
	public const int MaxRawBytes = 4096;

	private const double MillimetresPerPoint = 25.4 / 72;
	private const double DefaultImageDpi = 96;             // As Latiprimere takes an image that gives none
	private const double ImageMarginPoints = 5 * 72 / 25.4; // The 5 mm Latiprimere keeps clear around an image
	private const double PointsPerInch = 72;
	private const byte LineFeed = 0x0A;                    // Kept as a line break when raw data is shown
	private const byte CarriageReturn = 0x0D;              // Left out when raw data is shown

	private readonly Func<IPdfRasterizer?> rasterizer;    // Latiprimere's rasteriser, or null without PDFium
	private PreviewRequest? request;                       // What is shown
	private IRasterDocument? document;                     // The PDF shown, open while it is
	private IReadOnlyList<IReadOnlyList<string>> textPages = []; // Text laid out, page by page
	private byte[]? image;                                 // The image shown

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

	/// <summary>Gets or sets why there is no preview, such as a PDF without PDFium, or null.</summary>
	[ObservableProperty]
	public partial string? Message { get; set; }

	/// <summary>Gets or sets a remark about the preview, such as its being close to the printout but not the same, or null.</summary>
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
		this.request = request;

		try
		{
			switch (request.Kind)
			{
				case ContentKind.Pdf:
					await this.OpenPdfAsync(request, cancellationToken);
					break;

				case ContentKind.Jpeg or ContentKind.Png:
					this.image = request.Open == null ? null : await PreviewViewModel.ReadAsync(request.Open, PreviewViewModel.MaxBytes, cancellationToken);
					this.PageCount = this.image == null ? 0 : 1;
					this.Note = DemoStrings.PreviewApproximate;
					break;

				case ContentKind.Text:
					string text = request.Text ?? (request.Open == null ? string.Empty : request.Encoding.GetString(await PreviewViewModel.ReadAsync(request.Open, PreviewViewModel.MaxBytes, cancellationToken)));
					(double width, double height) = PreviewViewModel.PaperPoints(request, landscapeByDefault: false);

					this.textPages = TextPreviewLayout.Layout(text, width, height);
					this.PageCount = this.textPages.Count;
					this.Note = DemoStrings.PreviewApproximate;
					break;

				default:
					this.RawText = request.Open == null ? null : PreviewViewModel.Escape(await PreviewViewModel.ReadAsync(request.Open, PreviewViewModel.MaxRawBytes, cancellationToken));
					this.Note = DemoStrings.PreviewRaw;
					break;
			}
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			this.Message = exception.Message;
		}
		catch (Exception exception) when (exception is PrintException or NotSupportedException)
		{
			// Not a PDF the rasteriser reads, or a password missing or wrong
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
	/// Opens a PDF with Latiprimere's rasteriser, with its password if it has one.
	/// </summary>
	/// <param name="request">The PDF.</param>
	/// <param name="cancellationToken">Cancels opening it.</param>
	/// <returns>A task that completes once it is open.</returns>
	private async Task OpenPdfAsync(PreviewRequest request, CancellationToken cancellationToken)
	{
		IPdfRasterizer? pdf = this.rasterizer();

		if (pdf == null)
		{
			this.Message = DemoStrings.PreviewNeedsPdfium;

			return;
		}

		if (request.Open == null)
		{
			return;
		}

		// Rasterising is CPU-bound and synchronous, so off the UI thread; the document doesn't need the stream after
		PdfOpenOptions options = new PdfOpenOptions { Password = string.IsNullOrEmpty(request.Password) ? null : request.Password };

		this.document = await Task.Run(
			() =>
			{
				using Stream stream = request.Open();

				return pdf.Open(stream, options);
			},
			cancellationToken);
		this.PageCount = this.document.PageCount;
	}

	/// <summary>
	/// Draws the page chosen on the paper.
	/// </summary>
	/// <param name="cancellationToken">Cancels rendering it.</param>
	/// <returns>A task that completes once it is drawn.</returns>
	private async Task ShowPageAsync(CancellationToken cancellationToken)
	{
		if (this.request is not PreviewRequest shown)
		{
			return;
		}

		int index = this.PageNumber - 1;
		bool dimmed = shown.PageRanges.Count > 0 && !shown.PageRanges.Any(range => this.PageNumber >= range.First && this.PageNumber <= range.Last);

		this.Picture = shown.Kind switch
		{
			ContentKind.Pdf when this.document != null && index >= 0 => await this.RenderPdfPageAsync(shown, index, dimmed, cancellationToken),
			ContentKind.Jpeg or ContentKind.Png when this.image != null => this.PlaceImage(shown, this.image),
			ContentKind.Text when index >= 0 && index < this.textPages.Count => PreviewViewModel.PlaceText(shown, this.textPages[index], dimmed),
			ContentKind.Raw => null,
			_ => PreviewViewModel.Blank(shown, landscapeByDefault: false),
		};
	}

	/// <summary>
	/// Renders a PDF page with Latiprimere's rasteriser: in grey for monochrome, and without smoothing for black and
	/// white only, as a printer would get it; and places it on the paper, as large as fits.
	/// </summary>
	/// <param name="shown">What is shown.</param>
	/// <param name="index">The page, from 0.</param>
	/// <param name="dimmed">Whether the page is outside the page ranges.</param>
	/// <param name="cancellationToken">Cancels rendering.</param>
	/// <returns>The page drawn.</returns>
	private async Task<PreviewPicture> RenderPdfPageAsync(PreviewRequest shown, int index, bool dimmed, CancellationToken cancellationToken)
	{
		IRasterDocument pdf = this.document!;
		PageSize size = pdf.GetPageSize(index);
		int width = PreviewViewModel.RenderWidth;
		int height = Math.Max(1, (int)Math.Round(width * size.HeightPoints / size.WidthPoints));
		bool grey = shown.ColorMode is ColorMode.Monochrome or ColorMode.BiLevel;
		RasterBand band = RasterBand.Create(width, height, 0, height, grey ? RasterPixelFormat.Gray8 : RasterPixelFormat.Bgra32);
		RasterRenderOptions options = shown.ColorMode == ColorMode.BiLevel
			? new RasterRenderOptions { SmoothText = false, SmoothLines = false, SmoothImages = false }
			: RasterRenderOptions.Default;

		byte[] pixels = await Task.Run(
			() =>
			{
				byte[] rendered = new byte[band.ByteCount];

				pdf.RenderBand(index, band, rendered, options);

				return grey ? PreviewViewModel.GreyToBgra(rendered, band, shown.ColorMode == ColorMode.BiLevel) : rendered;
			},
			cancellationToken);

		// The page on paper of its own shape, unless an orientation is chosen
		PreviewPicture paper = PreviewViewModel.Blank(shown, landscapeByDefault: size.IsLandscape);
		double scale = Math.Min(paper.PaperWidth / size.WidthPoints, paper.PaperHeight / size.HeightPoints);
		double drawnWidth = size.WidthPoints * scale;
		double drawnHeight = size.HeightPoints * scale;

		return paper with
		{
			ContentX = (paper.PaperWidth - drawnWidth) / 2,
			ContentY = (paper.PaperHeight - drawnHeight) / 2,
			ContentWidth = drawnWidth,
			ContentHeight = drawnHeight,
			Pixels = pixels,
			PixelWidth = width,
			PixelHeight = height,
			Dimmed = dimmed,
		};
	}

	/// <summary>
	/// Places an image as Latiprimere does: landscape when it is wider than tall unless an orientation is chosen,
	/// 96 dpi, a 5 mm margin or the printer's, whichever is larger, and sized as the scaling says, centred. The
	/// image's own resolution and EXIF orientation aren't read, so the printout may differ.
	/// </summary>
	/// <param name="shown">What is shown.</param>
	/// <param name="bytes">The image file.</param>
	/// <returns>The page drawn.</returns>
	private PreviewPicture PlaceImage(PreviewRequest shown, byte[] bytes)
	{
		if (ImageHeader.TryRead(bytes) is not (int pixelWidth, int pixelHeight) || pixelWidth <= 0 || pixelHeight <= 0)
		{
			this.Message = DemoStrings.PreviewImageUnreadable;

			return PreviewViewModel.Blank(shown, landscapeByDefault: false);
		}

		double width = pixelWidth * PreviewViewModel.PointsPerInch / PreviewViewModel.DefaultImageDpi * PreviewViewModel.MillimetresPerPoint;
		double height = pixelHeight * PreviewViewModel.PointsPerInch / PreviewViewModel.DefaultImageDpi * PreviewViewModel.MillimetresPerPoint;
		PreviewPicture paper = PreviewViewModel.Blank(shown, landscapeByDefault: width > height);

		// The margin kept clear: none borderless, else 5 mm or the printer's, whichever is larger
		double own = Math.Min(PreviewViewModel.ImageMarginPoints * PreviewViewModel.MillimetresPerPoint, Math.Min(paper.PaperWidth, paper.PaperHeight) / 10);
		PageMargins margins = paper.Margins ?? PageMargins.None;
		double across = shown.Borderless ? 0 : Math.Max(own, Math.Max(margins.LeftMillimeters, margins.RightMillimeters));
		double down = shown.Borderless ? 0 : Math.Max(own, Math.Max(margins.TopMillimeters, margins.BottomMillimeters));
		double fit = Math.Min(Math.Max(0, paper.PaperWidth - (2 * across)) / width, Math.Max(0, paper.PaperHeight - (2 * down)) / height);
		double scale = shown.Scaling switch
		{
			ScalingMode.Fit => fit,
			ScalingMode.Fill => Math.Max(paper.PaperWidth / width, paper.PaperHeight / height),
			ScalingMode.None => 1,
			_ => Math.Min(1, fit),
		};

		return paper with
		{
			ContentX = (paper.PaperWidth - (width * scale)) / 2,
			ContentY = (paper.PaperHeight - (height * scale)) / 2,
			ContentWidth = width * scale,
			ContentHeight = height * scale,
			Image = bytes,
		};
	}

	/// <summary>
	/// Places a page of text inside half-inch margins.
	/// </summary>
	/// <param name="shown">What is shown.</param>
	/// <param name="lines">The page's lines.</param>
	/// <param name="dimmed">Whether the page is outside the page ranges.</param>
	/// <returns>The page drawn.</returns>
	private static PreviewPicture PlaceText(PreviewRequest shown, IReadOnlyList<string> lines, bool dimmed)
	{
		PreviewPicture paper = PreviewViewModel.Blank(shown, landscapeByDefault: false);
		double margin = TextPreviewLayout.MarginPoints * PreviewViewModel.MillimetresPerPoint;

		return paper with
		{
			ContentX = margin,
			ContentY = margin,
			ContentWidth = paper.PaperWidth - (2 * margin),
			ContentHeight = paper.PaperHeight - (2 * margin),
			Lines = lines,
			FontSize = TextPreviewLayout.FontSizePoints * PreviewViewModel.MillimetresPerPoint,
			LineHeight = TextPreviewLayout.LineHeightPoints * PreviewViewModel.MillimetresPerPoint,
			Dimmed = dimmed,
		};
	}

	/// <summary>
	/// Gives the paper as it lies, with its margins turned with it, and nothing on it.
	/// </summary>
	/// <param name="shown">What is shown.</param>
	/// <param name="landscapeByDefault">Whether the paper lies landscape when no orientation is chosen, as for a wide image.</param>
	/// <returns>The paper.</returns>
	private static PreviewPicture Blank(PreviewRequest shown, bool landscapeByDefault)
	{
		MediaSize paper = shown.Paper ?? MediaSize.A4;
		bool landscape = PreviewViewModel.IsLandscape(shown.Orientation, landscapeByDefault);
		double shortSide = Math.Min(paper.WidthMillimeters, paper.HeightMillimeters);
		double longSide = Math.Max(paper.WidthMillimeters, paper.HeightMillimeters);

		// Landscape turns the paper a quarter anticlockwise, so its right edge is at the top
		PageMargins? margins = shown.Borderless ? PageMargins.None : shown.Margins;
		PageMargins? turned = landscape && margins != null
			? new PageMargins
			{
				TopMillimeters = margins.RightMillimeters,
				RightMillimeters = margins.BottomMillimeters,
				BottomMillimeters = margins.LeftMillimeters,
				LeftMillimeters = margins.TopMillimeters,
			}
			: margins;

		return new PreviewPicture
		{
			PaperWidth = landscape ? longSide : shortSide,
			PaperHeight = landscape ? shortSide : longSide,
			Margins = turned,
		};
	}

	/// <summary>
	/// Gives the paper's size in points, as it lies, for laying text out.
	/// </summary>
	/// <param name="shown">What is shown.</param>
	/// <param name="landscapeByDefault">Whether the paper lies landscape when no orientation is chosen.</param>
	/// <returns>Its width and height in points.</returns>
	private static (double Width, double Height) PaperPoints(PreviewRequest shown, bool landscapeByDefault)
	{
		PreviewPicture paper = PreviewViewModel.Blank(shown, landscapeByDefault);

		return (paper.PaperWidth / PreviewViewModel.MillimetresPerPoint, paper.PaperHeight / PreviewViewModel.MillimetresPerPoint);
	}

	/// <summary>
	/// Says whether the paper lies landscape.
	/// </summary>
	/// <param name="orientation">The orientation chosen.</param>
	/// <param name="landscapeByDefault">Whether it lies landscape when none is.</param>
	/// <returns>Whether it does.</returns>
	private static bool IsLandscape(PageOrientation orientation, bool landscapeByDefault)
	{
		return orientation switch
		{
			PageOrientation.Landscape or PageOrientation.ReverseLandscape => true,
			PageOrientation.Portrait or PageOrientation.ReversePortrait => false,
			_ => landscapeByDefault,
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
	/// Turns grey pixels into the 32-bit pixels the view draws; black and white only made pure black or white at half
	/// grey, as Latiprimere thresholds it.
	/// </summary>
	/// <param name="grey">The grey pixels.</param>
	/// <param name="band">Their layout.</param>
	/// <param name="threshold">Whether to make each pixel black or white.</param>
	/// <returns>The 32-bit pixels.</returns>
	private static byte[] GreyToBgra(byte[] grey, RasterBand band, bool threshold)
	{
		byte[] bgra = new byte[band.PageWidth * band.Height * 4];

		for (int row = 0; row < band.Height; row++)
		{
			for (int column = 0; column < band.PageWidth; column++)
			{
				byte value = grey[(row * band.Stride) + column];

				if (threshold)
				{
					value = value < 128 ? (byte)0 : (byte)255;
				}

				int pixel = ((row * band.PageWidth) + column) * 4;

				bgra[pixel] = value;
				bgra[pixel + 1] = value;
				bgra[pixel + 2] = value;
				bgra[pixel + 3] = 255;
			}
		}

		return bgra;
	}

	/// <summary>
	/// Lets go of what was shown, closing an open PDF.
	/// </summary>
	private void Clear()
	{
		this.document?.Dispose();
		this.document = null;
		this.image = null;
		this.textPages = [];
		this.request = null;
		this.Picture = null;
		this.Message = null;
		this.Note = null;
		this.RawText = null;
		this.PageCount = 0;
		this.PageNumber = 0;
	}
}
