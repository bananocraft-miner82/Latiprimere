using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Latiprimere.Dialogs.Avalonia.Resources;
using Latiprimere.Dialogs.Avalonia.Sources;
using Latiprimere.Preview;
using Latiprimere.Rendering;

namespace Latiprimere.Dialogs.Avalonia.Previewing;

/// <summary>
/// Opens a document as it would print and draws the page asked for, off the UI thread (ADR 0096, D6).
/// </summary>
/// <remarks>
/// <para>
/// Used from the UI thread, and it uses no UI framework's types, so a preview for another one can share it (D2).
/// </para>
/// <para>
/// One thing at a time: an open preview isn't thread-safe, and PDFium does one thing at a time in a process. A change
/// is only noted, and the work under way goes on to the newest one when it is done, so what is no longer wanted is
/// dropped rather than shown.
/// </para>
/// </remarks>
internal sealed partial class PreviewLoader : ObservableObject, IDisposable
{
	/// <summary>How long after the last change the document is laid out again, so typing doesn't do it for each key.</summary>
	public static readonly TimeSpan DefaultDelay = TimeSpan.FromMilliseconds(300);

	/// <summary>The widths drawn are multiples of this, so a window being resized isn't drawn again for each pixel.</summary>
	private const int WidthStep = 32;

	/// <summary>The most pixels along a page's longer side; larger, the view stretches it.</summary>
	private const int MaxSide = 3000;

	/// <summary>How long to wait after a change.</summary>
	private readonly TimeSpan delay;

	/// <summary>What to show, or <see langword="null"/> for nothing.</summary>
	private PreviewRequest? request;

	/// <summary>Whether <see cref="request"/> has changed since it was last opened.</summary>
	private bool isStale;

	/// <summary>Cancels opening a preview that is no longer wanted.</summary>
	private CancellationTokenSource? opening;

	/// <summary>The preview open.</summary>
	private PreviewDocument? document;

	/// <summary>The document last asked for, to start another one at its first page.</summary>
	private PrintSource? lastSource;

	/// <summary>The room for the page, in pixels.</summary>
	private (double Width, double Height) room;

	/// <summary>The page drawn last, and its width in pixels, or page 0 for none.</summary>
	private (int Page, int Width) drawn;

	/// <summary>Whether <see cref="WorkAsync"/> is running.</summary>
	private bool isWorking;

	/// <summary>
	/// Initialises a new instance of the <see cref="PreviewLoader"/> class.
	/// </summary>
	/// <param name="delay">How long after a change the document is laid out again.</param>
	public PreviewLoader(TimeSpan delay)
	{
		this.delay = delay;
	}

	/// <summary>Gets the work under way, which never fails, or a completed task.</summary>
	public Task Work { get; private set; } = Task.CompletedTask;

	/// <summary>Gets the page shown, or <see langword="null"/> for none. It stays while the document is laid out again.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(IsWaiting), nameof(PageText))]
	public partial PagePicture? Picture { get; private set; }

	/// <summary>Gets or sets the page to show, from 1. It is kept inside the document once that is open.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(PageText))]
	[NotifyCanExecuteChangedFor(nameof(ShowPreviousCommand), nameof(ShowNextCommand))]
	public partial int PageNumber { get; set; } = 1;

	/// <summary>Gets the number of pages, or 0 while there is no document.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(PageText), nameof(HasSeveralPages))]
	[NotifyCanExecuteChangedFor(nameof(ShowPreviousCommand), nameof(ShowNextCommand))]
	public partial int PageCount { get; private set; }

	/// <summary>Gets why there is no preview, in words for the user, or <see langword="null"/>.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(IsWaiting))]
	public partial string? Message { get; private set; }

	/// <summary>Gets the exception behind <see cref="Message"/>, or <see langword="null"/> if there is none.</summary>
	[ObservableProperty]
	public partial Exception? Error { get; private set; }

	/// <summary>Gets a value indicating whether a document is being opened or a page drawn.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(IsWaiting))]
	public partial bool IsBusy { get; private set; }

	/// <summary>Gets a value indicating whether there is nothing to look at yet.</summary>
	public bool IsWaiting
	{
		get
		{
			return this.IsBusy && this.Picture is null && this.Message is null;
		}
	}

	/// <summary>Gets a value indicating whether there is another page to go to.</summary>
	public bool HasSeveralPages
	{
		get
		{
			return this.PageCount > 1;
		}
	}

	/// <summary>Gets which page is shown, such as "Page 2 of 5", or empty for none.</summary>
	public string PageText
	{
		get
		{
			if (this.PageCount == 0)
			{
				return string.Empty;
			}

			return this.Picture is { IsPrinted: false }
				? DialogStrings.FormatPreviewPageNotPrinted(this.PageNumber, this.PageCount)
				: DialogStrings.FormatPreviewPage(this.PageNumber, this.PageCount);
		}
	}

	/// <summary>
	/// Shows a document, or the same one with other options, in place of what is shown.
	/// </summary>
	/// <param name="wanted">What to show, or <see langword="null"/> to close the document.</param>
	public void Show(PreviewRequest? wanted)
	{
		if (wanted is null && this.request is null)
		{
			return;
		}

		if (wanted is not null && !ReferenceEquals(wanted.Source, this.lastSource))
		{
			// Another document: nothing of the last one stays
			if (this.lastSource is not null)
			{
				this.PageNumber = 1;
			}

			this.lastSource = wanted.Source;
			this.Picture = null;
			this.Message = null;
			this.Error = null;
			this.PageCount = 0;
		}

		this.request = wanted;
		this.isStale = true;
		this.opening?.Cancel();
		this.Start();
	}

	/// <summary>
	/// Sets the room there is for the page, which is drawn to fill it.
	/// </summary>
	/// <param name="width">The width in pixels.</param>
	/// <param name="height">The height in pixels.</param>
	public void SetRoom(double width, double height)
	{
		this.room = (width, height);
		this.Start();
	}

	/// <summary>
	/// Closes the document, once it is no longer in use.
	/// </summary>
	public void Dispose()
	{
		this.Show(null);
	}

	/// <summary>
	/// Draws another page.
	/// </summary>
	/// <param name="value">The page.</param>
	partial void OnPageNumberChanged(int value)
	{
		if (this.PageCount > 0 && (value < 1 || value > this.PageCount))
		{
			// Changes it again, so the rest is done for a page there is
			this.PageNumber = Math.Clamp(value, 1, this.PageCount);

			return;
		}

		this.Start();
	}

	/// <summary>
	/// Goes to the page before.
	/// </summary>
	[RelayCommand(CanExecute = nameof(HasPrevious))]
	private void ShowPrevious()
	{
		this.PageNumber--;
	}

	/// <summary>
	/// Goes to the page after.
	/// </summary>
	[RelayCommand(CanExecute = nameof(HasNext))]
	private void ShowNext()
	{
		this.PageNumber++;
	}

	/// <summary>
	/// Says whether there is a page before.
	/// </summary>
	/// <returns>Whether there is.</returns>
	private bool HasPrevious()
	{
		return this.PageCount > 0 && this.PageNumber > 1;
	}

	/// <summary>
	/// Says whether there is a page after.
	/// </summary>
	/// <returns>Whether there is.</returns>
	private bool HasNext()
	{
		return this.PageNumber < this.PageCount;
	}

	/// <summary>
	/// Starts working, unless it is already: then the work goes on to what has changed.
	/// </summary>
	private void Start()
	{
		if (!this.isWorking && (this.isStale || this.FindWidth() is not null))
		{
			this.Work = this.WorkAsync();
		}
	}

	/// <summary>
	/// Opens what is wanted and draws its page, until nothing more has changed.
	/// </summary>
	/// <returns>A task that completes when there is nothing left to do.</returns>
	private async Task WorkAsync()
	{
		this.isWorking = true;
		this.IsBusy = true;

		try
		{
			while (true)
			{
				if (this.isStale)
				{
					await this.OpenAsync().ConfigureAwait(true);
				}
				else if (this.FindWidth() is int width)
				{
					await this.DrawAsync(width).ConfigureAwait(true);
				}
				else
				{
					return;
				}
			}
		}
		finally
		{
			this.isWorking = false;
			this.IsBusy = false;
		}
	}

	/// <summary>
	/// Opens the preview wanted, in place of the one open.
	/// </summary>
	/// <returns>A task that completes when it is open, has failed, or is no longer wanted.</returns>
	private async Task OpenAsync()
	{
		this.isStale = false;

		if (this.request is not PreviewRequest wanted)
		{
			this.Replace(null);
			this.Picture = null;
			this.Fail(null, null);

			return;
		}

		using CancellationTokenSource cancellation = new CancellationTokenSource();
		this.opening = cancellation;

		try
		{
			// The first one waits only for the properties being set with it; a change waits for more to follow
			if (this.document is null && this.Message is null)
			{
				await Task.Yield();
				cancellation.Token.ThrowIfCancellationRequested();
			}
			else
			{
				await Task.Delay(this.delay, cancellation.Token).ConfigureAwait(true);
			}

			PreviewDocument? opened = await this.OpenAsync(wanted, cancellation.Token).ConfigureAwait(true);

			if (cancellation.IsCancellationRequested)
			{
				opened?.Dispose();
			}
			else if (opened is not null)
			{
				this.Replace(opened);
				this.Fail(null, null);
			}
		}
		catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
		{
			// Something newer is wanted, which the caller goes on to
		}
		catch (Exception exception)
		{
			// The app's own function may throw anything, and the preview is no reason to stop the app
			if (!cancellation.IsCancellationRequested)
			{
				this.Fail(ErrorText.Describe(exception), exception);
			}
		}
		finally
		{
			this.opening = null;
		}
	}

	/// <summary>
	/// Opens a preview: the printer's paper and margins, the document, and its pages laid out.
	/// </summary>
	/// <param name="wanted">What to open.</param>
	/// <param name="cancellationToken">Cancelled when something newer is wanted.</param>
	/// <returns>The preview, or <see langword="null"/> when there is none, and <see cref="Message"/> says why.</returns>
	private async Task<PreviewDocument?> OpenAsync(PreviewRequest wanted, CancellationToken cancellationToken)
	{
		PrinterCapabilities? capabilities = null;
		PrintException? unanswered = null;

		if (wanted.Printer is PrinterFacts facts)
		{
			try
			{
				capabilities = await facts.GetCapabilitiesAsync(cancellationToken).ConfigureAwait(true);
			}
			catch (PrintException exception)
			{
				// A printer that is off can still be printed to later, and with a paper chosen there is a preview
				unanswered = exception;
			}
		}

		MediaSize? paper = wanted.Options.MediaSize ?? capabilities?.DefaultMediaSize;

		if (capabilities is not null && paper is not null && wanted.Printer is PrinterFacts known)
		{
			capabilities = await known.AddAreaAsync(capabilities, paper, cancellationToken).ConfigureAwait(true);
		}

		OpenedDocument source = await wanted.Source.OpenAsync(wanted.Options, paper, cancellationToken).ConfigureAwait(true);

		await using (source.ConfigureAwait(true))
		{
			if (source.Content.Format == DocumentFormat.Raw)
			{
				this.FailUnlessCancelled(DialogStrings.PreviewRaw, null, cancellationToken);

				return null;
			}

			if (paper is null)
			{
				this.FailUnlessCancelled(unanswered?.Message ?? DialogStrings.PreviewNoPaper, unanswered, cancellationToken);

				return null;
			}

			// A renderer takes no token while it reads, and the app may want its stream back
			using BorrowedStream stoppable = new BorrowedStream(source.Content.Content, () => { }, cancellationToken);
			PrintContent content = PrintContents.Create(source.Content.Format, stoppable, source.Content.TextEncoding, source.Content.Password);

			return await wanted.Preview.OpenAsync(content, wanted.Options, capabilities, cancellationToken).ConfigureAwait(true);
		}
	}

	/// <summary>
	/// Works out whether the page wanted has to be drawn, and how wide.
	/// </summary>
	/// <returns>The width in pixels, or <see langword="null"/> when there is nothing to draw.</returns>
	private int? FindWidth()
	{
		if (this.document is not PreviewDocument shown || shown.PageCount == 0 || this.room.Width <= 0 || this.room.Height <= 0)
		{
			return null;
		}

		int page = Math.Clamp(this.PageNumber, 1, shown.PageCount);
		PageSize size = shown.GetPageSize(page - 1);
		double fitted = size.WidthPoints * Math.Min(this.room.Width / size.WidthPoints, this.room.Height / size.HeightPoints);
		double most = Math.Min(PreviewLoader.MaxSide, PreviewLoader.MaxSide * size.WidthPoints / size.HeightPoints);
		double stepped = Math.Ceiling(fitted / PreviewLoader.WidthStep) * PreviewLoader.WidthStep;
		int width = Math.Max(1, (int)Math.Min(stepped, most));

		return this.drawn == (page, width) ? null : width;
	}

	/// <summary>
	/// Draws the page wanted.
	/// </summary>
	/// <param name="width">How wide, in pixels.</param>
	/// <returns>A task that completes when it is drawn, or has failed.</returns>
	private async Task DrawAsync(int width)
	{
		PreviewDocument shown = this.document!; // FindWidth gives a width only while a document is open
		this.PageNumber = Math.Clamp(this.PageNumber, 1, shown.PageCount);
		int page = this.PageNumber;

		// Noted before drawing, so a page that can't be drawn isn't tried again and again
		this.drawn = (page, width);

		try
		{
			PagePicture picture = await Task.Run(() => PreviewLoader.Draw(shown, page - 1, width)).ConfigureAwait(true);

			if (!this.isStale && page == this.PageNumber)
			{
				this.Picture = picture;
				this.Fail(null, null);
			}
		}
		catch (Exception exception)
		{
			if (!this.isStale && page == this.PageNumber)
			{
				this.Picture = null;
				this.Message = ErrorText.Describe(exception);
				this.Error = exception;
			}
		}
	}

	/// <summary>
	/// Draws a page.
	/// </summary>
	/// <param name="shown">The preview.</param>
	/// <param name="pageIndex">The page, from 0.</param>
	/// <param name="width">How wide, in pixels.</param>
	/// <returns>The page.</returns>
	private static PagePicture Draw(PreviewDocument shown, int pageIndex, int width)
	{
		PageSize size = shown.GetPageSize(pageIndex);
		int height = Math.Max(1, (int)Math.Round(width * size.HeightPoints / size.WidthPoints));

		// In colour whatever the job prints in, as that is what a screen shows; a grey page stays grey
		RasterBand band = RasterBand.Create(width, height, 0, height, RasterPixelFormat.Bgra32);
		byte[] pixels = new byte[band.ByteCount];
		shown.RenderBand(pageIndex, band, pixels);

		return new PagePicture
		{
			PaperWidth = Units.PointsToMillimetres(size.WidthPoints),
			PaperHeight = Units.PointsToMillimetres(size.HeightPoints),
			Margins = shown.GetPrinterMargins(pageIndex),
			IsPrinted = shown.IsPrinted(pageIndex),
			Pixels = pixels,
			PixelWidth = width,
			PixelHeight = height
		};
	}

	/// <summary>
	/// Puts another preview in place of the one open, or none.
	/// </summary>
	/// <param name="opened">The preview, or <see langword="null"/>.</param>
	private void Replace(PreviewDocument? opened)
	{
		this.document?.Dispose();
		this.document = opened;
		this.drawn = default;
		this.PageCount = opened?.PageCount ?? 0;

		if (opened is { PageCount: > 0 })
		{
			this.PageNumber = Math.Clamp(this.PageNumber, 1, opened.PageCount);
		}
	}

	/// <summary>
	/// Says why there is no preview, and closes the one that is open; or, with no message, that there is one.
	/// </summary>
	/// <param name="message">Why, or <see langword="null"/>.</param>
	/// <param name="error">The exception behind it, or <see langword="null"/>.</param>
	private void Fail(string? message, Exception? error)
	{
		if (message is not null)
		{
			this.Replace(null);
			this.Picture = null;
		}

		this.Message = message;
		this.Error = error;
	}

	/// <summary>
	/// Says why there is no preview, unless something newer is wanted.
	/// </summary>
	/// <param name="message">Why.</param>
	/// <param name="error">The exception behind it, or <see langword="null"/>.</param>
	/// <param name="cancellationToken">Cancelled when something newer is wanted.</param>
	private void FailUnlessCancelled(string message, Exception? error, CancellationToken cancellationToken)
	{
		if (!cancellationToken.IsCancellationRequested)
		{
			this.Fail(message, error);
		}
	}
}
