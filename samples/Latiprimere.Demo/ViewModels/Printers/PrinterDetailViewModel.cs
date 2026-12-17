using CommunityToolkit.Mvvm.ComponentModel;
using Latiprimere.Demo.Presentation;
using Latiprimere.Demo.Resources;

namespace Latiprimere.Demo.ViewModels.Printers;

/// <summary>
/// The printer chosen: a header with its name, state and whether it takes jobs, and its tabs.
/// </summary>
/// <remarks>
/// The header's status is read once with <see cref="IPrinter.GetStatusAsync"/> when it opens, then follows the Status
/// tab's watch while that tab is open, which also keeps the printer's line in the list up to date.
/// </remarks>
internal sealed partial class PrinterDetailViewModel : ActivatableViewModel
{
	private readonly PrinterItemViewModel item; // The printer's line in the list

	/// <summary>What the tabs use besides the printer, with the Designer page's hand-off.</summary>
	private readonly PrinterViewServices services;

	/// <summary>
	/// Initialises a new instance of the <see cref="PrinterDetailViewModel"/> class.
	/// </summary>
	/// <param name="item">The printer's line in the list.</param>
	/// <param name="printer">The printer, as the catalog looked it up.</param>
	/// <param name="services">What the tabs use besides the printer.</param>
	public PrinterDetailViewModel(PrinterItemViewModel item, IPrinter printer, PrinterViewServices services)
	{
		ArgumentNullException.ThrowIfNull(item);
		ArgumentNullException.ThrowIfNull(printer);
		ArgumentNullException.ThrowIfNull(services);

		this.services = services;

		this.item = item;
		this.Printer = printer;
		this.State = item.State;
		this.AcceptingJobsText = DemoStrings.NotReported;

		this.Tabs =
		[
			new OverviewTabViewModel(printer, services),
			new StatusTabViewModel(printer, this.ApplyStatus, services.Settings.Current.StatusPollInterval),
			new CapabilitiesTabViewModel(printer, services.Clipboard),
			new PrintTabViewModel(printer, services),
		];
	}

	/// <summary>Gets the printer.</summary>
	public IPrinter Printer { get; }

	/// <summary>Gets the printer's name.</summary>
	public string Name
	{
		get
		{
			return this.Printer.Info.Name;
		}
	}

	/// <summary>Gets the tabs: Overview, Status, Capabilities and Print.</summary>
	public IReadOnlyList<PrinterTabViewModel> Tabs { get; }

	/// <summary>Gets or sets the tab open.</summary>
	[ObservableProperty]
	public partial PrinterTabViewModel? SelectedTab { get; set; }

	/// <summary>Gets or sets the printer's state, as last read.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(StateText))]
	public partial PrinterState State { get; set; }

	/// <summary>Gets the state's name.</summary>
	public string StateText
	{
		get
		{
			return DisplayNames.For(this.State);
		}
	}

	/// <summary>Gets or sets whether the printer takes jobs, as last read.</summary>
	[ObservableProperty]
	public partial string AcceptingJobsText { get; set; }

	/// <summary>
	/// Shows a status read for the printer, in the header and the list.
	/// </summary>
	/// <param name="status">The status.</param>
	public void ApplyStatus(PrinterStatus status)
	{
		ArgumentNullException.ThrowIfNull(status);

		this.State = status.State;
		this.item.State = status.State;
		this.AcceptingJobsText = DisplayNames.ForYesNo(status.IsAcceptingJobs);
	}

	/// <inheritdoc/>
	protected override async Task OnActivatedAsync(CancellationToken cancellationToken)
	{
		// The Print tab when the Designer page has handed it a template, else the tab last open, or the first
		PrintTabViewModel printTab = this.Tabs.OfType<PrintTabViewModel>().First();

		if (this.services.Handoff?.Pending is not null && !ReferenceEquals(this.SelectedTab, printTab))
		{
			this.SelectedTab = printTab;
		}
		else if (this.SelectedTab == null)
		{
			this.SelectedTab = this.Tabs[0];
		}
		else
		{
			this.SelectedTab.Activate();
		}

		// The header's status, once; a printer that can't say keeps the state the listing gave
		try
		{
			this.ApplyStatus(await this.Printer.GetStatusAsync(cancellationToken));
		}
		catch (PrintException)
		{
		}
	}

	/// <inheritdoc/>
	protected override void OnDeactivated()
	{
		this.SelectedTab?.Deactivate();
	}

	/// <inheritdoc/>
	protected override void Dispose(bool disposing)
	{
		if (disposing)
		{
			foreach (PrinterTabViewModel tab in this.Tabs)
			{
				tab.Dispose();
			}
		}

		base.Dispose(disposing);
	}

	/// <summary>
	/// Closes the tab that was open and opens the one chosen, while the printer is shown.
	/// </summary>
	/// <param name="oldValue">The tab that was open.</param>
	/// <param name="newValue">The tab chosen.</param>
	partial void OnSelectedTabChanged(PrinterTabViewModel? oldValue, PrinterTabViewModel? newValue)
	{
		oldValue?.Deactivate();

		if (this.IsActive)
		{
			newValue?.Activate();
		}
	}
}
