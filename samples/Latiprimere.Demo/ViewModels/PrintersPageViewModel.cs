using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Latiprimere.Demo.Presentation;
using Latiprimere.Demo.Printing;
using Latiprimere.Demo.Resources;
using Latiprimere.Demo.Settings;
using Latiprimere.Demo.ViewModels.Printers;

namespace Latiprimere.Demo.ViewModels;

/// <summary>
/// The Printers page: the printers Latiprimere finds, grouped by print system, and the one chosen, with its tabs
/// (ADR 0068, "DA-2 in detail").
/// </summary>
/// <remarks>
/// The list is read with <see cref="IPrinterCatalog.GetPrinterListingAsync"/> when the page first opens, on Refresh,
/// and when the settings rebuild the print systems. The printer chosen is the one chosen last, else the catalog's
/// default, else the first; it is looked up with <see cref="IPrinterCatalog.GetPrinterAsync"/>.
/// </remarks>
internal sealed partial class PrintersPageViewModel : PageViewModel
{
	private readonly IPrintServices printServices;           // Latiprimere, built from the settings
	private readonly ICurrentSettings settings;               // Where the printer chosen last is kept
	private readonly PrinterViewServices viewServices;        // What the printer's tabs use
	private bool listIsStale = true;                          // Whether the list must be read when the page opens
	private bool retryingAfterPrinterGone;                    // Whether the list is being read again for a printer gone
	private CancellationTokenSource? selectionCancellation;   // Cancelled when another printer is chosen

	/// <summary>
	/// Initialises a new instance of the <see cref="PrintersPageViewModel"/> class.
	/// </summary>
	/// <param name="printServices">Latiprimere, built from the settings.</param>
	/// <param name="settings">The settings, where the printer chosen last is kept.</param>
	/// <param name="iconLoader">Fetches printers' pictures.</param>
	/// <param name="linkOpener">Opens printers' web pages.</param>
	/// <param name="clipboard">Copies text.</param>
	/// <param name="fileDialogs">Asks for a file to print, or to print to.</param>
	/// <param name="jobs">The jobs printed in this session.</param>
	/// <param name="handoff">The Designer page's hand-off, whose template a printer's Print tab opens; <see langword="null"/> without one.</param>
	/// <param name="outbox">The outbox a printer's Print tab can queue jobs in; <see langword="null"/> without one.</param>
	/// <param name="printDialogs">Latiprimere's print dialog, for a printer's Print tab; <see langword="null"/> without one.</param>
	public PrintersPageViewModel(
		IPrintServices printServices,
		ICurrentSettings settings,
		IIconLoader iconLoader,
		ILinkOpener linkOpener,
		IClipboardWriter clipboard,
		IFileDialogs fileDialogs,
		ISessionJobs jobs,
		DesignHandoff? handoff = null,
		IDemoOutbox? outbox = null,
		IPrintDialogs? printDialogs = null)
		: base(DemoStrings.PrintersPageTitle, DemoStrings.PrintersPageDescription)
	{
		ArgumentNullException.ThrowIfNull(printServices);
		ArgumentNullException.ThrowIfNull(settings);

		this.printServices = printServices;
		this.settings = settings;

		this.viewServices = new PrinterViewServices(iconLoader, linkOpener, clipboard, fileDialogs, jobs, printServices, settings)
		{
			Handoff = handoff,
			Outbox = outbox,
			PrintDialogs = printDialogs
		};

		this.printServices.Changed += this.OnPrintServicesChanged;
	}

	/// <summary>Gets the list's lines: a heading for each print system, then its printers.</summary>
	public ObservableCollection<PrinterListEntryViewModel> Entries { get; } = [];

	/// <summary>Gets the print systems the listing left out, with why.</summary>
	public ObservableCollection<SkippedPrintSystemViewModel> SkippedPrintSystems { get; } = [];

	/// <summary>Gets the work of choosing a printer last started, which the tests wait for.</summary>
	public Task SelectionTask { get; private set; } = Task.CompletedTask;

	/// <summary>Gets or sets where reading the list has got to.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(IsLoading))]
	public partial PrinterListState ListState { get; set; }

	/// <summary>Gets a value indicating whether the list is being read.</summary>
	public bool IsLoading
	{
		get
		{
			return this.ListState == PrinterListState.Loading;
		}
	}

	/// <summary>Gets or sets what the list says instead of printers, such as "No printers found", or null.</summary>
	[ObservableProperty]
	public partial ErrorInfo? ListMessage { get; set; }

	/// <summary>Gets or sets the line chosen in the list.</summary>
	[ObservableProperty]
	public partial PrinterListEntryViewModel? SelectedEntry { get; set; }

	/// <summary>Gets or sets the printer chosen, with its tabs, or null while none is.</summary>
	[ObservableProperty]
	public partial PrinterDetailViewModel? Detail { get; set; }

	/// <summary>Gets or sets what went wrong choosing the printer, such as its having gone, or null.</summary>
	[ObservableProperty]
	public partial ErrorInfo? SelectionMessage { get; set; }

	/// <inheritdoc/>
	protected override Task OnActivatedAsync(CancellationToken cancellationToken)
	{
		// Read the list the first time and after the print systems changed; otherwise carry on with the printer chosen
		if (this.listIsStale)
		{
			return this.LoadListAsync(cancellationToken);
		}

		this.Detail?.Activate();

		return Task.CompletedTask;
	}

	/// <inheritdoc/>
	protected override void OnDeactivated()
	{
		this.Detail?.Deactivate();
		this.CancelSelection();
	}

	/// <inheritdoc/>
	protected override void Dispose(bool disposing)
	{
		if (disposing)
		{
			this.printServices.Changed -= this.OnPrintServicesChanged;
			this.CancelSelection();
			this.Detail?.Dispose();
		}

		base.Dispose(disposing);
	}

	/// <summary>
	/// Reads the list again, and the printer chosen with it.
	/// </summary>
	/// <returns>A task that completes once the list is read.</returns>
	[RelayCommand]
	private async Task RefreshAsync()
	{
		CancellationToken cancellationToken = this.ActiveToken;

		try
		{
			await this.LoadListAsync(cancellationToken);
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
			// The page closed while reading
		}
	}

	/// <summary>
	/// Reads the printers, groups them by print system, and chooses one.
	/// </summary>
	/// <param name="cancellationToken">Cancelled when the page closes.</param>
	/// <returns>A task that completes once the list is read and a printer chosen.</returns>
	private async Task LoadListAsync(CancellationToken cancellationToken)
	{
		this.listIsStale = false;
		this.ClearList();
		this.Error = null;
		this.ListState = PrinterListState.Loading;

		PrinterListing listing;

		try
		{
			listing = await this.printServices.Catalog.GetPrinterListingAsync(cancellationToken);
		}
		catch (PrintSystemUnavailableException exception)
		{
			// Every print system turned off, or none that works here
			this.ListState = PrinterListState.NoPrintSystem;
			this.ListMessage = ErrorPresenter.Describe(exception);

			return;
		}
		catch (PrintException exception)
		{
			this.ListState = PrinterListState.Failed;
			this.ListMessage = ErrorPresenter.Describe(exception);

			return;
		}

		// Say why printers may be missing, here and on the Settings page, then list the rest by print system, in the
		// order the catalog gave them
		this.printServices.RecordListing(listing);

		foreach (SkippedPrintSystem skipped in listing.SkippedPrintSystems)
		{
			this.SkippedPrintSystems.Add(new SkippedPrintSystemViewModel(skipped));
		}

		if (listing.Printers.Count == 0)
		{
			this.ListState = PrinterListState.Empty;
			this.ListMessage = new ErrorInfo(DemoStrings.NoPrintersTitle, DemoStrings.NoPrintersMessage);

			return;
		}

		foreach (IGrouping<string, PrinterInfo> group in listing.Printers.GroupBy(printer => printer.PrintSystemName ?? DemoStrings.OtherPrintSystem))
		{
			this.Entries.Add(new PrinterGroupHeaderViewModel(group.Key));

			foreach (PrinterInfo printer in group)
			{
				this.Entries.Add(new PrinterItemViewModel(printer));
			}
		}

		this.ListState = PrinterListState.Loaded;
		this.SelectedEntry = await this.ChoosePrinterAsync(cancellationToken);
	}

	/// <summary>
	/// Chooses the printer to show: the one chosen last, else the catalog's default, else the first.
	/// </summary>
	/// <param name="cancellationToken">Cancelled when the page closes.</param>
	/// <returns>The printer's line.</returns>
	private async Task<PrinterItemViewModel> ChoosePrinterAsync(CancellationToken cancellationToken)
	{
		List<PrinterItemViewModel> printers = this.Entries.OfType<PrinterItemViewModel>().ToList();
		string? remembered = this.settings.Current.LastPrinterId;

		if (printers.Find(printer => printer.Id == remembered) is PrinterItemViewModel last)
		{
			return last;
		}

		// The catalog's default; a print system that fails to say has no default, which isn't worth an error here
		string? defaultId = null;

		try
		{
			IPrinter? defaultPrinter = await this.printServices.Catalog.GetDefaultPrinterAsync(cancellationToken);

			defaultId = defaultPrinter?.Info.Id;
		}
		catch (PrintException)
		{
		}

		return printers.Find(printer => printer.Id == defaultId) ?? printers[0];
	}

	/// <summary>
	/// Shows the printer chosen in the list.
	/// </summary>
	/// <param name="value">The line chosen.</param>
	partial void OnSelectedEntryChanged(PrinterListEntryViewModel? value)
	{
		// A heading can't be chosen; the list disables them, so this is only a safeguard
		if (value is PrinterItemViewModel printer)
		{
			this.SelectionTask = this.SelectPrinterAsync(printer);
		}
	}

	/// <summary>
	/// Looks the printer up, remembers it, and shows it with its tabs.
	/// </summary>
	/// <param name="item">The printer's line.</param>
	/// <returns>A task that completes once it is shown, or its lookup has failed.</returns>
	private async Task SelectPrinterAsync(PrinterItemViewModel item)
	{
		// Stop showing the printer chosen before, and anything still looking it up
		this.CancelSelection();
		this.selectionCancellation = CancellationTokenSource.CreateLinkedTokenSource(this.ActiveToken);

		CancellationToken cancellationToken = this.selectionCancellation.Token;

		this.Detail?.Dispose();
		this.Detail = null;
		this.SelectionMessage = null;

		try
		{
			// Remembered for next time, then looked up
			await this.settings.SaveAsync(this.settings.Current with { LastPrinterId = item.Id }, cancellationToken);

			IPrinter printer = await this.printServices.Catalog.GetPrinterAsync(item.Id, cancellationToken);

			this.Detail = new PrinterDetailViewModel(item, printer, this.viewServices);

			if (this.IsActive)
			{
				this.Detail.Activate();
			}
		}
		catch (PrinterNotFoundException exception)
		{
			// Gone since the list was read: say so, and read the list again, once
			this.SelectionMessage = ErrorPresenter.Describe(exception, item.Info.PrintSystemName);
			await this.ReloadAfterPrinterGoneAsync(cancellationToken);
		}
		catch (PrintException exception)
		{
			this.SelectionMessage = ErrorPresenter.Describe(exception, item.Info.PrintSystemName);
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
			// Another printer was chosen, or the page closed
		}
	}

	/// <summary>
	/// Reads the list again after the printer chosen turned out to have gone, choosing another; at most once in a row,
	/// so a print system that lists a printer it can't find doesn't make this go round.
	/// </summary>
	/// <param name="cancellationToken">Cancelled when another printer is chosen or the page closes.</param>
	/// <returns>A task that completes once the list is read again, or straight away if it was just read for this.</returns>
	private async Task ReloadAfterPrinterGoneAsync(CancellationToken cancellationToken)
	{
		if (this.retryingAfterPrinterGone)
		{
			return;
		}

		ErrorInfo? message = this.SelectionMessage;

		this.retryingAfterPrinterGone = true;

		try
		{
			await this.settings.SaveAsync(this.settings.Current with { LastPrinterId = null }, cancellationToken);
			await this.LoadListAsync(this.ActiveToken);
			this.SelectionMessage ??= message;
		}
		finally
		{
			this.retryingAfterPrinterGone = false;
		}
	}

	/// <summary>
	/// Marks the list to be read again: now, if the page is open, else when it next opens.
	/// </summary>
	/// <param name="sender">The print services.</param>
	/// <param name="e">Nothing.</param>
	private void OnPrintServicesChanged(object? sender, EventArgs e)
	{
		// The printers shown belong to the print systems just replaced
		this.listIsStale = true;
		this.CancelSelection();
		this.ClearList();

		if (this.IsActive)
		{
			this.RefreshCommand.Execute(null);
		}
	}

	/// <summary>
	/// Empties the list and lets go of the printer shown.
	/// </summary>
	private void ClearList()
	{
		this.Detail?.Dispose();
		this.Detail = null;
		this.SelectedEntry = null;
		this.SelectionMessage = null;
		this.ListMessage = null;
		this.Entries.Clear();
		this.SkippedPrintSystems.Clear();
	}

	/// <summary>
	/// Cancels looking up the printer chosen, if that is still going on.
	/// </summary>
	private void CancelSelection()
	{
		CancellationTokenSource? cancellation = this.selectionCancellation;

		this.selectionCancellation = null;

		if (cancellation != null)
		{
			cancellation.Cancel();
			cancellation.Dispose();
		}
	}
}
