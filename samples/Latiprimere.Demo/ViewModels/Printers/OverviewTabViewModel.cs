using System.Collections.ObjectModel;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Latiprimere.Demo.Presentation;
using Latiprimere.Demo.Resources;

namespace Latiprimere.Demo.ViewModels.Printers;

/// <summary>
/// The Overview tab: what the listing says about the printer, what <see cref="IPrinter.GetDetailsAsync"/> adds, and
/// asking it to identify itself with <see cref="IPrinter.IdentifyAsync"/>.
/// </summary>
internal sealed partial class OverviewTabViewModel : PrinterTabViewModel
{
	/// <summary>The longest identify message, in bytes of UTF-8, as <see cref="IPrinter.IdentifyAsync"/> takes.</summary>
	public const int MaxIdentifyMessageBytes = 127;

	private const int PreferredIconIndex = 1; // Printers list 48, 128 and 512 pixels, smallest first: the 128 one

	private readonly IPrinter printer;                // The printer
	private readonly PrinterViewServices services;    // Fetches the picture, opens links, copies the ID
	private bool loaded;                              // Whether the details have been read

	/// <summary>
	/// Initialises a new instance of the <see cref="OverviewTabViewModel"/> class.
	/// </summary>
	/// <param name="printer">The printer.</param>
	/// <param name="services">What the tab uses besides the printer.</param>
	public OverviewTabViewModel(IPrinter printer, PrinterViewServices services)
		: base(DemoStrings.OverviewTabTitle)
	{
		ArgumentNullException.ThrowIfNull(printer);
		ArgumentNullException.ThrowIfNull(services);

		this.printer = printer;
		this.services = services;
		this.IdentifyMessage = string.Empty;
	}

	/// <summary>Gets the printer's name.</summary>
	public string Name
	{
		get
		{
			return this.printer.Info.Name;
		}
	}

	/// <summary>Gets the printer's ID, opaque, as the catalog gives it.</summary>
	public string Id
	{
		get
		{
			return this.printer.Info.Id;
		}
	}

	/// <summary>Gets the printer's description.</summary>
	public string Description
	{
		get
		{
			return DisplayNames.OrNotReported(this.printer.Info.Description);
		}
	}

	/// <summary>Gets the printer's location.</summary>
	public string Location
	{
		get
		{
			return DisplayNames.OrNotReported(this.printer.Info.Location);
		}
	}

	/// <summary>Gets the printer's make and model.</summary>
	public string MakeAndModel
	{
		get
		{
			return DisplayNames.OrNotReported(this.printer.Info.MakeAndModel);
		}
	}

	/// <summary>Gets whether it is its print system's default printer.</summary>
	public string IsDefaultText
	{
		get
		{
			return DisplayNames.ForYesNo(this.printer.Info.IsDefault);
		}
	}

	/// <summary>Gets the print system it belongs to.</summary>
	public string PrintSystemName
	{
		get
		{
			return DisplayNames.OrNotReported(this.printer.Info.PrintSystemName);
		}
	}

	/// <summary>Gets the parts of its firmware and their versions.</summary>
	public ObservableCollection<PrinterFirmware> Firmware { get; } = [];

	/// <summary>Gets the ways it can identify itself, named.</summary>
	public ObservableCollection<string> IdentifyActions { get; } = [];

	/// <summary>Gets or sets where reading the details has got to.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(IsLoading))]
	[NotifyCanExecuteChangedFor(nameof(IdentifyCommand))]
	public partial LoadState DetailsState { get; set; }

	/// <summary>Gets a value indicating whether the details are being read.</summary>
	public bool IsLoading
	{
		get
		{
			return this.DetailsState == LoadState.Loading;
		}
	}

	/// <summary>Gets or sets the printer's own web page, or null.</summary>
	[ObservableProperty]
	public partial Uri? WebPage { get; set; }

	/// <summary>Gets or sets the web page about its supplies, or null.</summary>
	[ObservableProperty]
	public partial Uri? SuppliesWebPage { get; set; }

	/// <summary>Gets or sets the printer's picture, as fetched, or null for the generic one.</summary>
	[ObservableProperty]
	public partial byte[]? Icon { get; set; }

	/// <summary>Gets or sets a value indicating whether the printer reported no details at all.</summary>
	[ObservableProperty]
	public partial bool HasNoDetails { get; set; }

	/// <summary>Gets or sets the message to show on the printer's display when it identifies itself.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(IdentifyMessageError))]
	[NotifyCanExecuteChangedFor(nameof(IdentifyCommand))]
	public partial string IdentifyMessage { get; set; }

	/// <summary>Gets what is wrong with the identify message, or null when it is fine.</summary>
	public string? IdentifyMessageError
	{
		get
		{
			int bytes = Encoding.UTF8.GetByteCount(this.IdentifyMessage);

			return bytes > OverviewTabViewModel.MaxIdentifyMessageBytes
				? DemoStrings.FormatIdentifyMessageTooLong(bytes, OverviewTabViewModel.MaxIdentifyMessageBytes)
				: null;
		}
	}

	/// <summary>Gets or sets what came of asking the printer to identify itself, or null.</summary>
	[ObservableProperty]
	public partial string? IdentifyResult { get; set; }

	/// <inheritdoc/>
	protected override async Task OnActivatedAsync(CancellationToken cancellationToken)
	{
		// Read once: the details are about the printer, not its state
		if (this.loaded)
		{
			return;
		}

		this.DetailsState = LoadState.Loading;

		PrinterDetails details;

		try
		{
			details = await this.printer.GetDetailsAsync(cancellationToken);
		}
		catch (PrintException exception)
		{
			this.Error = ErrorPresenter.Describe(exception, this.printer.Info.PrintSystemName);
			this.DetailsState = LoadState.Failed;

			return;
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
			this.DetailsState = LoadState.NotLoaded;

			throw;
		}

		this.loaded = true;
		this.WebPage = details.WebPage;
		this.SuppliesWebPage = details.SuppliesWebPage;

		foreach (PrinterFirmware firmware in details.Firmware)
		{
			this.Firmware.Add(firmware);
		}

		foreach (IdentifyAction action in details.IdentifyActions)
		{
			this.IdentifyActions.Add(DisplayNames.For(action));
		}

		this.HasNoDetails = details.WebPage == null
			&& details.SuppliesWebPage == null
			&& details.Icons.Count == 0
			&& details.Firmware.Count == 0
			&& details.IdentifyActions.Count == 0;

		this.DetailsState = LoadState.Loaded;

		// The picture last, as it may take a few seconds and isn't needed for anything else
		if (details.Icons.Count > 0)
		{
			Uri icon = details.Icons[Math.Min(OverviewTabViewModel.PreferredIconIndex, details.Icons.Count - 1)];

			this.Icon = await this.services.IconLoader.LoadAsync(icon, cancellationToken);
		}
	}

	/// <summary>
	/// Asks the printer to identify itself, with the message if one is given.
	/// </summary>
	/// <returns>A task that completes once the printer has been asked.</returns>
	[RelayCommand(CanExecute = nameof(CanIdentify))]
	private async Task IdentifyAsync()
	{
		CancellationToken cancellationToken = this.ActiveToken;
		string? message = string.IsNullOrWhiteSpace(this.IdentifyMessage) ? null : this.IdentifyMessage;

		this.IdentifyResult = null;

		try
		{
			await this.printer.IdentifyAsync(message, cancellationToken);
			this.IdentifyResult = DemoStrings.IdentifyAsked;
		}
		catch (Exception exception) when (exception is PrintException or NotSupportedException or ArgumentException)
		{
			this.IdentifyResult = ErrorPresenter.Describe(exception).Message;
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
			// The tab closed
		}
	}

	/// <summary>
	/// Says whether the printer can be asked to identify itself: it lists a way, and the message fits.
	/// </summary>
	/// <returns>Whether it can.</returns>
	private bool CanIdentify()
	{
		return this.DetailsState == LoadState.Loaded
			&& this.IdentifyActions.Count > 0
			&& this.IdentifyMessageError == null;
	}

	/// <summary>
	/// Opens one of the printer's web pages in the browser.
	/// </summary>
	/// <param name="uri">The page.</param>
	/// <returns>A task that completes once the browser has been asked.</returns>
	[RelayCommand]
	private async Task OpenLinkAsync(Uri? uri)
	{
		if (uri != null)
		{
			await this.services.LinkOpener.OpenAsync(uri);
		}
	}

	/// <summary>
	/// Copies the printer's ID.
	/// </summary>
	/// <returns>A task that completes once it is copied.</returns>
	[RelayCommand]
	private Task CopyIdAsync()
	{
		return this.services.Clipboard.SetTextAsync(this.Id);
	}
}
