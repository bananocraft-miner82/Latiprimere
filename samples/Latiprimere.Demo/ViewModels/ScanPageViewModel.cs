using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Latiprimere.Demo.Presentation;
using Latiprimere.Demo.Printing;
using Latiprimere.Demo.Resources;
using Latiprimere.Demo.Scanning;
using Latiprimere.Demo.Settings;
using Latiprimere.Demo.ViewModels.Printing;
using Latiprimere.Rendering;
using Latiprimere.Scanning;
using Latiprimere.Scanning.Dialogs.Avalonia;

namespace Latiprimere.Demo.ViewModels;

/// <summary>
/// The Scan page (ADR 0091): the scanners found, what the one chosen can do, and a scan saved as one PDF, to look at,
/// save, or hand to a printer's Print tab, as a copier does. Latiprimere's scan dialog does the same, with several scans
/// in one PDF.
/// </summary>
/// <remarks>
/// A scan goes on when another page is opened, as a stack of paper takes a while, and stops with its Cancel button or
/// when the demo closes.
/// </remarks>
internal sealed partial class ScanPageViewModel : PageViewModel
{
	/// <summary>The PDF scanned last, in the demo's data folder.</summary>
	public const string ScannedFileName = "scanned.pdf";

	/// <summary>How wide pages are rendered, in pixels.</summary>
	private const int RenderWidth = 600;

	/// <summary>Millimetres in a point.</summary>
	private const double MillimetresPerPoint = 25.4 / 72;

	/// <summary>What separates the addresses typed.</summary>
	private static readonly char[] AddressSeparators = ['\r', '\n', ',', ' '];

	private readonly IScanServices scanServices;   // Latiprimere's scanning
	private readonly IPrintServices printServices; // Its rasteriser shows the pages
	private readonly ICurrentSettings settings;    // The scanners' addresses are saved here
	private readonly IDemoPaths paths;             // Where the scan is kept
	private readonly IFileDialogs dialogs;         // Asks where to save it
	private readonly DesignHandoff handoff;        // Opens it on the Printers page
	private readonly IScanDialogs scanDialogs;     // Latiprimere's scan dialog

	/// <summary>
	/// Initialises a new instance of the <see cref="ScanPageViewModel"/> class.
	/// </summary>
	/// <param name="scanServices">Latiprimere's scanning.</param>
	/// <param name="printServices">Latiprimere's print systems, whose rasteriser shows the pages.</param>
	/// <param name="settings">The settings in use.</param>
	/// <param name="paths">Where the demo keeps its files.</param>
	/// <param name="dialogs">The file dialogs.</param>
	/// <param name="handoff">The hand-off to the Printers page.</param>
	/// <param name="scanDialogs">Latiprimere's scan dialog.</param>
	public ScanPageViewModel(
		IScanServices scanServices,
		IPrintServices printServices,
		ICurrentSettings settings,
		IDemoPaths paths,
		IFileDialogs dialogs,
		DesignHandoff handoff,
		IScanDialogs scanDialogs)
		: base(DemoStrings.ScanPageTitle, DemoStrings.ScanPageDescription)
	{
		ArgumentNullException.ThrowIfNull(scanServices);
		ArgumentNullException.ThrowIfNull(printServices);
		ArgumentNullException.ThrowIfNull(settings);
		ArgumentNullException.ThrowIfNull(paths);
		ArgumentNullException.ThrowIfNull(dialogs);
		ArgumentNullException.ThrowIfNull(handoff);
		ArgumentNullException.ThrowIfNull(scanDialogs);

		this.scanServices = scanServices;
		this.printServices = printServices;
		this.settings = settings;
		this.paths = paths;
		this.dialogs = dialogs;
		this.handoff = handoff;
		this.scanDialogs = scanDialogs;
		this.ShowOptions(null);
		this.ScanCommand.PropertyChanged += this.OnScanCommandChanged;
	}

	/// <summary>Gets the scanners found.</summary>
	public ObservableCollection<ScannerInfo> Scanners { get; } = [];

	/// <summary>Gets or sets the scanner chosen, or null.</summary>
	[ObservableProperty]
	[NotifyCanExecuteChangedFor(nameof(ScanCommand))]
	public partial ScannerInfo? SelectedScanner { get; set; }

	/// <summary>Gets the work started when a scanner was last chosen, which the tests wait for.</summary>
	public Task SelectionTask { get; private set; } = Task.CompletedTask;

	/// <summary>Gets or sets a value indicating whether scanners are being looked for.</summary>
	[ObservableProperty]
	public partial bool IsLoading { get; set; }

	/// <summary>Gets or sets what the list of scanners says, such as that there are none, or null.</summary>
	[ObservableProperty]
	public partial string? ListMessage { get; set; }

	/// <summary>Gets or sets the scanners' addresses typed, one to a line.</summary>
	[ObservableProperty]
	public partial string Addresses { get; set; } = string.Empty;

	/// <summary>Gets or sets what the scanner is doing, and whether its feeder has paper, or null.</summary>
	[ObservableProperty]
	public partial string? StatusText { get; set; }

	/// <summary>Gets or sets where it can scan from.</summary>
	[ObservableProperty]
	public partial IReadOnlyList<OptionChoice> Sources { get; set; } = [];

	/// <summary>Gets or sets where to scan from.</summary>
	[ObservableProperty]
	public partial OptionChoice? SelectedSource { get; set; }

	/// <summary>Gets or sets a value indicating whether it scans both sides from its feeder.</summary>
	[ObservableProperty]
	public partial bool CanScanTwoSided { get; set; }

	/// <summary>Gets or sets a value indicating whether to scan both sides.</summary>
	[ObservableProperty]
	public partial bool TwoSided { get; set; }

	/// <summary>Gets or sets the colours it scans in.</summary>
	[ObservableProperty]
	public partial IReadOnlyList<OptionChoice> Colours { get; set; } = [];

	/// <summary>Gets or sets the colours to scan in.</summary>
	[ObservableProperty]
	public partial OptionChoice? SelectedColour { get; set; }

	/// <summary>Gets or sets the resolutions it scans at.</summary>
	[ObservableProperty]
	public partial IReadOnlyList<OptionChoice> Resolutions { get; set; } = [];

	/// <summary>Gets or sets the resolution to scan at.</summary>
	[ObservableProperty]
	public partial OptionChoice? SelectedResolution { get; set; }

	/// <summary>Gets or sets the paper sizes that fit it.</summary>
	[ObservableProperty]
	public partial IReadOnlyList<OptionChoice> Papers { get; set; } = [];

	/// <summary>Gets or sets the size of the paper scanned.</summary>
	[ObservableProperty]
	public partial OptionChoice? SelectedPaper { get; set; }

	/// <summary>Gets or sets a value indicating whether the scan dialog has words on the buttons under a page, rather than icons.</summary>
	[ObservableProperty]
	public partial bool HasTextButtons { get; set; }

	/// <summary>Gets or sets how the last scan went, or null.</summary>
	[ObservableProperty]
	public partial string? Result { get; set; }

	/// <summary>Gets or sets the fingerprint of the certificate just refused, to trust, or null.</summary>
	[ObservableProperty]
	[NotifyCanExecuteChangedFor(nameof(TrustCommand))]
	public partial string? RefusedFingerprint { get; set; }

	/// <summary>Gets or sets the PDF scanned last, or null.</summary>
	[ObservableProperty]
	[NotifyCanExecuteChangedFor(nameof(SaveCommand))]
	[NotifyCanExecuteChangedFor(nameof(PrintCommand))]
	public partial string? ScannedFile { get; set; }

	/// <summary>Gets or sets the page shown, or null.</summary>
	[ObservableProperty]
	public partial PreviewPicture? Picture { get; set; }

	/// <summary>Gets or sets which page is shown, from 1, or 0 for none.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(PageText))]
	[NotifyCanExecuteChangedFor(nameof(PreviousPageCommand))]
	[NotifyCanExecuteChangedFor(nameof(NextPageCommand))]
	public partial int PageNumber { get; set; }

	/// <summary>Gets or sets how many pages were scanned.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(PageText))]
	[NotifyCanExecuteChangedFor(nameof(NextPageCommand))]
	public partial int PageCount { get; set; }

	/// <summary>Gets which page is shown, in words, or null for none.</summary>
	public string? PageText
	{
		get
		{
			return this.PageCount == 0 ? null : DemoStrings.FormatScanPageOf(this.PageNumber, this.PageCount);
		}
	}

	/// <inheritdoc/>
	protected override async Task OnActivatedAsync(CancellationToken cancellationToken)
	{
		// Neither while scanning, whose scanner it would let go of
		if (this.ScanCommand.IsRunning)
		{
			return;
		}

		this.Addresses = string.Join(Environment.NewLine, this.settings.Current.Scanning.Scanners);
		await this.ListAsync(cancellationToken);
	}

	/// <inheritdoc/>
	protected override void Dispose(bool disposing)
	{
		if (disposing)
		{
			this.ScanCommand.Cancel();
			this.DeleteScan();
		}

		base.Dispose(disposing);
	}

	/// <summary>
	/// Deletes the demo's copy of what was scanned, which may be confidential. One in use, as while it prints, is left
	/// for the next scan to replace.
	/// </summary>
	private void DeleteScan()
	{
		try
		{
			File.Delete(Path.Combine(this.paths.DataDirectory, ScanPageViewModel.ScannedFileName));
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			// In use, or no folder yet: nothing to do as the demo closes
		}
	}

	/// <summary>
	/// Looks for scanners again.
	/// </summary>
	/// <returns>A task that completes when they are listed.</returns>
	[RelayCommand(CanExecute = nameof(ScanPageViewModel.CanChangeScanner))]
	private Task RefreshAsync()
	{
		return this.RunAsync(() => this.ListAsync(this.ActiveToken));
	}

	/// <summary>
	/// Saves the addresses typed, and lists the scanners again.
	/// </summary>
	/// <returns>A task that completes when they are saved and listed.</returns>
	[RelayCommand(CanExecute = nameof(ScanPageViewModel.CanChangeScanner))]
	private Task SaveAddressesAsync()
	{
		string[] addresses = this.Addresses.Split(ScanPageViewModel.AddressSeparators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

		return this.RunAsync(() => this.ChangeSettingsAsync(this.settings.Current.Scanning with { Scanners = addresses }));
	}

	/// <summary>
	/// Trusts the certificate just refused, and lists the scanners again.
	/// </summary>
	/// <returns>A task that completes when it is saved and the scanners are listed.</returns>
	[RelayCommand(CanExecute = nameof(ScanPageViewModel.CanTrust))]
	private Task TrustAsync()
	{
		// Made first, as starting clears the fingerprint refused
		ScanningSettings current = this.settings.Current.Scanning;
		ScanningSettings trusting = current with { TrustedCertificateFingerprints = [.. current.TrustedCertificateFingerprints, this.RefusedFingerprint!] };

		return this.RunAsync(() => this.ChangeSettingsAsync(trusting));
	}

	/// <summary>
	/// Scans to one PDF, and shows it.
	/// </summary>
	/// <param name="cancellationToken">Cancelled by the Cancel button.</param>
	/// <returns>A task that completes when the scan has ended.</returns>
	[RelayCommand(CanExecute = nameof(ScanPageViewModel.CanScan), IncludeCancelCommand = true)]
	private async Task ScanAsync(CancellationToken cancellationToken)
	{
		this.Result = DemoStrings.ScanRunning;
		this.StatusText = null; // As it was before this scan, which takes the paper from the feeder
		this.Error = null;
		this.RefusedFingerprint = null;

		string path = Path.Combine(this.paths.DataDirectory, ScanPageViewModel.ScannedFileName);
		string? result = null;

		try
		{
			this.ShowNoPages();
			Directory.CreateDirectory(this.paths.DataDirectory);

			IScanner scanner = await this.scanServices.GetCatalog(this.settings.Current.Scanning).GetScannerAsync(this.SelectedScanner!.Id, cancellationToken);

			// Disposing it ends it at the scanner, whatever happens here
			await using IScanJob job = await scanner.StartScanAsync(this.BuildOptions(), cancellationToken);
			long length = 0;

			try
			{
				await using FileStream output = File.Create(path);

				try
				{
					await job.SaveAsPdfAsync(output, cancellationToken);
				}
				finally
				{
					length = output.Length;
				}
			}
			catch (ScanException exception) when (length > 0)
			{
				// The pages before it failed are a whole PDF, so they are shown beside why it failed
				this.ShowFailure(exception);
				result = DemoStrings.ScanPartly;
			}

			this.ScannedFile = path;
			await this.OpenPagesAsync(cancellationToken);
			result ??= DemoStrings.FormatScanDone(Math.Ceiling(length / 1024.0).ToString("N0", CultureInfo.CurrentCulture));
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
			result = DemoStrings.ScanCanceled;
		}
		catch (Exception exception)
		{
			this.ShowFailure(exception);
		}
		finally
		{
			this.Result = result;
		}
	}

	/// <summary>
	/// Scans with Latiprimere's scan dialog, starting from the scanner chosen, and shows the pages it gives as one PDF.
	/// </summary>
	/// <returns>A task that completes when the pages are shown, or the user cancelled.</returns>
	[RelayCommand(CanExecute = nameof(ScanPageViewModel.CanChangeScanner))]
	private Task ScanWithDialogAsync()
	{
		return this.RunAsync(async () =>
		{
			IScannerCatalog catalog = this.scanServices.GetCatalog(this.settings.Current.Scanning);
			PageButtonStyle buttons = this.HasTextButtons ? PageButtonStyle.Text : PageButtonStyle.Icons;
			using ScannedPages? pages = await this.scanDialogs.ScanAsync(catalog, this.SelectedScanner?.Id, buttons, CancellationToken.None);

			if (pages == null)
			{
				return;
			}

			string path = Path.Combine(this.paths.DataDirectory, ScanPageViewModel.ScannedFileName);
			long length;

			this.ShowNoPages();
			this.StatusText = null; // As it was before, and the paper is out of the feeder now
			Directory.CreateDirectory(this.paths.DataDirectory);

			await using (FileStream output = File.Create(path))
			{
				await pages.SaveAsPdfAsync(output);
				length = output.Length;
			}

			this.ScannedFile = path;
			await this.OpenPagesAsync(CancellationToken.None);
			this.Result = DemoStrings.FormatScanDone(Math.Ceiling(length / 1024.0).ToString("N0", CultureInfo.CurrentCulture));
		});
	}

	/// <summary>
	/// Saves the PDF where the user says.
	/// </summary>
	/// <returns>A task that completes when it is saved.</returns>
	[RelayCommand(CanExecute = nameof(ScanPageViewModel.HasScan))]
	private Task SaveAsync()
	{
		return this.RunAsync(async () =>
		{
			if (await this.dialogs.PickOutputFileAsync(ScanPageViewModel.ScannedFileName) is string path)
			{
				File.Copy(this.ScannedFile!, path, overwrite: true);
				this.Result = DemoStrings.FormatScanSavedTo(path);
			}
		});
	}

	/// <summary>
	/// Hands the PDF to the Printers page, whose Print tab previews and prints it.
	/// </summary>
	[RelayCommand(CanExecute = nameof(ScanPageViewModel.HasScan))]
	private void Print()
	{
		this.handoff.Offer(this.ScannedFile!);
	}

	/// <summary>
	/// Shows the page before.
	/// </summary>
	/// <returns>A task that completes when it is shown.</returns>
	[RelayCommand(CanExecute = nameof(ScanPageViewModel.HasPreviousPage))]
	private Task PreviousPageAsync()
	{
		return this.RunAsync(() => this.ShowPageAsync(this.PageNumber - 1, CancellationToken.None));
	}

	/// <summary>
	/// Shows the page after.
	/// </summary>
	/// <returns>A task that completes when it is shown.</returns>
	[RelayCommand(CanExecute = nameof(ScanPageViewModel.HasNextPage))]
	private Task NextPageAsync()
	{
		return this.RunAsync(() => this.ShowPageAsync(this.PageNumber + 1, CancellationToken.None));
	}

	/// <summary>Says whether the scanners may be changed: not while one scans.</summary>
	/// <returns>Whether they may.</returns>
	private bool CanChangeScanner()
	{
		return !this.ScanCommand.IsRunning;
	}

	/// <summary>
	/// Has the buttons that can't be used during a scan look again when one starts or ends.
	/// </summary>
	/// <param name="sender">The scan's command.</param>
	/// <param name="e">What changed.</param>
	private void OnScanCommandChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName == nameof(this.ScanCommand.IsRunning))
		{
			this.RefreshCommand.NotifyCanExecuteChanged();
			this.SaveAddressesCommand.NotifyCanExecuteChanged();
			this.ScanWithDialogCommand.NotifyCanExecuteChanged();
			this.TrustCommand.NotifyCanExecuteChanged();
		}
	}

	/// <summary>Says whether a certificate was refused, and can be trusted.</summary>
	/// <returns>Whether it can.</returns>
	private bool CanTrust()
	{
		return this.RefusedFingerprint != null && this.CanChangeScanner();
	}

	/// <summary>Says whether a scanner is chosen.</summary>
	/// <returns>Whether one is.</returns>
	private bool CanScan()
	{
		return this.SelectedScanner != null;
	}

	/// <summary>Says whether there is a scan to save or print.</summary>
	/// <returns>Whether there is.</returns>
	private bool HasScan()
	{
		return this.ScannedFile != null;
	}

	/// <summary>Says whether there is a page before the one shown.</summary>
	/// <returns>Whether there is.</returns>
	private bool HasPreviousPage()
	{
		return this.PageNumber > 1;
	}

	/// <summary>Says whether there is a page after the one shown.</summary>
	/// <returns>Whether there is.</returns>
	private bool HasNextPage()
	{
		return this.PageNumber < this.PageCount;
	}

	/// <summary>
	/// Runs what a button does, and shows what goes wrong.
	/// </summary>
	/// <param name="work">The work.</param>
	/// <returns>A task that completes when it has ended.</returns>
	private async Task RunAsync(Func<Task> work)
	{
		try
		{
			this.Error = null;
			this.RefusedFingerprint = null;
			await work();
		}
		catch (OperationCanceledException)
		{
			// The page was closed: nothing to show
		}
		catch (Exception exception)
		{
			this.ShowFailure(exception);
		}
	}

	/// <summary>
	/// Shows what went wrong, and offers to trust a certificate if that was it.
	/// </summary>
	/// <param name="exception">What went wrong.</param>
	private void ShowFailure(Exception exception)
	{
		this.Error = ErrorPresenter.Describe(exception);
		this.RefusedFingerprint = (exception as ScanCertificateException)?.CertificateFingerprint;
	}

	/// <summary>
	/// Puts scanning's settings in use, saves them, and lists the scanners again; settings the library refuses change
	/// nothing.
	/// </summary>
	/// <param name="scanning">The settings.</param>
	/// <returns>A task that completes when the scanners are listed.</returns>
	private async Task ChangeSettingsAsync(ScanningSettings scanning)
	{
		// First, as this is what refuses an address that can't be used
		this.scanServices.GetCatalog(scanning);
		await this.settings.SaveAsync(this.settings.Current with { Scanning = scanning }, CancellationToken.None);
		await this.ListAsync(this.ActiveToken);
	}

	/// <summary>
	/// Lists the scanners, and chooses the one chosen before, else the first.
	/// </summary>
	/// <param name="cancellationToken">Cancelled when the page closes.</param>
	/// <returns>A task that completes when they are listed.</returns>
	private async Task ListAsync(CancellationToken cancellationToken)
	{
		string? chosen = this.SelectedScanner?.Id;

		this.IsLoading = true;
		this.ListMessage = null;

		try
		{
			ScannerListing listing = await this.scanServices.GetCatalog(this.settings.Current.Scanning).GetScannerListingAsync(cancellationToken);

			this.SelectedScanner = null;
			this.Scanners.Clear();

			foreach (ScannerInfo scanner in listing.Scanners)
			{
				this.Scanners.Add(scanner);
			}

			// A scan system that failed, else that there are none
			this.ListMessage = listing.SkippedScanSystems is [SkippedScanSystem skipped, ..] ? skipped.Exception.Message
				: this.Scanners.Count == 0 ? DemoStrings.ScanNoScanners
				: null;

			this.SelectedScanner = this.Scanners.FirstOrDefault(scanner => scanner.Id == chosen) ?? this.Scanners.FirstOrDefault();
		}
		finally
		{
			this.IsLoading = false;
		}
	}

	/// <summary>
	/// Reads what the scanner chosen can do, and what it is doing.
	/// </summary>
	/// <param name="scanner">The scanner.</param>
	/// <param name="cancellationToken">Cancelled when the page closes.</param>
	/// <returns>A task that completes when they are shown.</returns>
	private async Task ReadScannerAsync(ScannerInfo scanner, CancellationToken cancellationToken)
	{
		IScanner chosen = await this.scanServices.GetCatalog(this.settings.Current.Scanning).GetScannerAsync(scanner.Id, cancellationToken);
		ScannerCapabilities capabilities = await chosen.GetCapabilitiesAsync(cancellationToken);
		ScannerStatus status = await chosen.GetStatusAsync(cancellationToken);

		// Another may have been chosen meanwhile
		if (!ReferenceEquals(scanner, this.SelectedScanner))
		{
			return;
		}

		this.ShowOptions(capabilities);
		this.StatusText = capabilities.Feeder is null && capabilities.FeederDuplex is null
			? DisplayNames.For(status.State)
			: DemoStrings.FormatScanStatus(DisplayNames.For(status.State), DisplayNames.For(status.FeederState));
	}

	/// <summary>
	/// Offers what a scanner can do, each list starting with the scanner's own choice.
	/// </summary>
	/// <param name="capabilities">What it can do, or null when that isn't known.</param>
	private void ShowOptions(ScannerCapabilities? capabilities)
	{
		ScanSourceCapabilities[] places = [.. new[] { capabilities?.Flatbed, capabilities?.Feeder, capabilities?.FeederDuplex }.OfType<ScanSourceCapabilities>()];
		OptionChoice automatic = new OptionChoice(DemoStrings.ScanAutomatic, null);

		this.Sources =
		[
			automatic,
			.. capabilities?.Flatbed is null ? [] : new[] { new OptionChoice(DisplayNames.For(ScanSource.Flatbed), ScanSource.Flatbed) },
			.. capabilities?.Feeder is null && capabilities?.FeederDuplex is null ? [] : new[] { new OptionChoice(DisplayNames.For(ScanSource.Feeder), ScanSource.Feeder) },
		];
		this.Colours = [automatic, .. places.SelectMany(place => place.ColorModes).Distinct().Select(mode => new OptionChoice(DisplayNames.For(mode), mode))];
		this.Resolutions =
		[
			automatic,
			.. places.SelectMany(place => place.Resolutions).Distinct().Order().Select(dpi => new OptionChoice(dpi.ToString(CultureInfo.CurrentCulture), dpi)),
		];
		this.Papers =
		[
			new OptionChoice(DemoStrings.ScanWholeArea, null),
			.. new[] { MediaSize.A4, MediaSize.A5, MediaSize.Letter, MediaSize.Legal }
				.Where(size => places.Any(place => place.Fits(size)))
				.Select(size => new OptionChoice(size.DisplayName, size)),
		];
		this.CanScanTwoSided = capabilities?.SupportsDuplex == true;
		this.TwoSided = false;
		this.SelectedSource = this.Sources[0];
		this.SelectedColour = this.Colours[0];
		this.SelectedResolution = this.Resolutions[0];
		this.SelectedPaper = this.Papers[0];
		this.StatusText = null;
	}

	/// <summary>
	/// Makes the options chosen.
	/// </summary>
	/// <returns>The options.</returns>
	private ScanOptions BuildOptions()
	{
		return new ScanOptions
		{
			Source = this.SelectedSource?.Value as ScanSource? ?? ScanSource.Automatic,
			Duplex = this.TwoSided,
			ColorMode = this.SelectedColour?.Value as ScanColorMode? ?? ScanColorMode.Automatic,
			Resolution = this.SelectedResolution?.Value as int?,
			MediaSize = this.SelectedPaper?.Value as MediaSize,
		};
	}

	/// <summary>
	/// Lets go of the pages shown.
	/// </summary>
	private void ShowNoPages()
	{
		this.ScannedFile = null;
		this.Picture = null;
		this.PageCount = 0;
		this.PageNumber = 0;
	}

	/// <summary>
	/// Counts the pages scanned and shows the first, if PDFium is turned on.
	/// </summary>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>A task that completes when it is shown.</returns>
	private async Task OpenPagesAsync(CancellationToken cancellationToken)
	{
		if (this.printServices.Rasterizer is not IPdfRasterizer rasterizer)
		{
			return;
		}

		using FileStream content = File.OpenRead(this.ScannedFile!);

		using (IRasterDocument document = rasterizer.Open(content))
		{
			this.PageCount = document.PageCount;
		}

		await this.ShowPageAsync(1, cancellationToken);
	}

	/// <summary>
	/// Renders a page and shows it.
	/// </summary>
	/// <param name="number">The page, from 1.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>A task that completes when it is shown.</returns>
	private async Task ShowPageAsync(int number, CancellationToken cancellationToken)
	{
		if (this.printServices.Rasterizer is not IPdfRasterizer rasterizer || this.ScannedFile is not string path)
		{
			return;
		}

		// Rendering is CPU-bound and synchronous, so off the UI thread
		PreviewPicture picture = await Task.Run(() => ScanPageViewModel.Render(rasterizer, path, number - 1), cancellationToken);

		this.PageNumber = number;
		this.Picture = picture;
	}

	/// <summary>
	/// Renders a page of a PDF.
	/// </summary>
	/// <param name="rasterizer">Renders it.</param>
	/// <param name="path">The PDF.</param>
	/// <param name="index">The page, from 0.</param>
	/// <returns>The page.</returns>
	private static PreviewPicture Render(IPdfRasterizer rasterizer, string path, int index)
	{
		using FileStream content = File.OpenRead(path);
		using IRasterDocument document = rasterizer.Open(content);

		PageSize size = document.GetPageSize(index);
		int height = Math.Max(1, (int)Math.Round(ScanPageViewModel.RenderWidth * size.HeightPoints / size.WidthPoints));
		RasterBand band = RasterBand.Create(ScanPageViewModel.RenderWidth, height, 0, height, RasterPixelFormat.Bgra32);
		byte[] pixels = new byte[band.ByteCount];

		document.RenderBand(index, band, pixels);

		return new PreviewPicture
		{
			PaperWidth = size.WidthPoints * ScanPageViewModel.MillimetresPerPoint,
			PaperHeight = size.HeightPoints * ScanPageViewModel.MillimetresPerPoint,
			Pixels = pixels,
			PixelWidth = ScanPageViewModel.RenderWidth,
			PixelHeight = height
		};
	}

	/// <summary>
	/// Shows what the scanner chosen can do.
	/// </summary>
	/// <param name="value">The scanner, or null for none.</param>
	partial void OnSelectedScannerChanged(ScannerInfo? value)
	{
		this.ShowOptions(null);
		this.SelectionTask = value == null ? Task.CompletedTask : this.RunAsync(() => this.ReadScannerAsync(value, this.ActiveToken));
	}
}
