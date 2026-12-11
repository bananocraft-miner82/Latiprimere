using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Latiprimere.Demo.Presentation;
using Latiprimere.Demo.Resources;

namespace Latiprimere.Demo.ViewModels.Printers;

/// <summary>
/// The Status tab: the printer followed with <see cref="IPrinter.WatchStatusAsync"/> while the tab is open, with its
/// state, message, reasons, supplies, and the statuses it gave.
/// </summary>
internal sealed partial class StatusTabViewModel : PrinterTabViewModel
{
	/// <summary>How many of the statuses given are kept, newest first.</summary>
	public const int MaxChanges = 20;

	private const string TimeFormat = "T";       // The time a status was read, in the user's long time format
	private const string ChangeSeparator = "; "; // Between the changes in one status

	private readonly IPrinter printer;                 // The printer
	private readonly Action<PrinterStatus> onStatus;   // Tells the header and the list
	private PrinterStatus? last;                       // The status before, to say what changed

	/// <summary>
	/// Initialises a new instance of the <see cref="StatusTabViewModel"/> class.
	/// </summary>
	/// <param name="printer">The printer.</param>
	/// <param name="onStatus">Called with each status, for the header and the list.</param>
	/// <param name="pollInterval">How often to read a printer whose print system can't say when it changes, from the
	/// settings; or null for the library's default.</param>
	public StatusTabViewModel(IPrinter printer, Action<PrinterStatus> onStatus, TimeSpan? pollInterval = null)
		: base(DemoStrings.StatusTabTitle)
	{
		ArgumentNullException.ThrowIfNull(printer);
		ArgumentNullException.ThrowIfNull(onStatus);

		this.printer = printer;
		this.onStatus = onStatus;
		this.PollInterval = pollInterval ?? PrinterExtensions.DefaultPollInterval;
		this.FollowingText = DemoStrings.FormatFollowing(this.PollInterval.TotalSeconds.ToString(CultureInfo.CurrentCulture));
		this.StateText = DemoStrings.StateUnknown;
		this.MessageText = DemoStrings.NotReported;
		this.AcceptingJobsText = DemoStrings.NotReported;
		this.ReadAtText = string.Empty;
	}

	/// <summary>Gets the poll interval: how often the printer is read when its print system can't say when it changes.</summary>
	public TimeSpan PollInterval { get; }

	/// <summary>Gets how the printer is followed, for the tab to say.</summary>
	public string FollowingText { get; }

	/// <summary>Gets why the printer is in its state, with how serious each reason is.</summary>
	public ObservableCollection<StateReason> Reasons { get; } = [];

	/// <summary>Gets its supplies.</summary>
	public ObservableCollection<SupplyViewModel> Supplies { get; } = [];

	/// <summary>Gets the statuses the watch gave, newest first.</summary>
	public ObservableCollection<StatusChangeViewModel> Changes { get; } = [];

	/// <summary>Gets or sets a value indicating whether a status has been read.</summary>
	[ObservableProperty]
	public partial bool HasStatus { get; set; }

	/// <summary>Gets or sets the state.</summary>
	[ObservableProperty]
	public partial string StateText { get; set; }

	/// <summary>Gets or sets the printer's message.</summary>
	[ObservableProperty]
	public partial string MessageText { get; set; }

	/// <summary>Gets or sets whether it takes jobs.</summary>
	[ObservableProperty]
	public partial string AcceptingJobsText { get; set; }

	/// <summary>Gets or sets when the status was read.</summary>
	[ObservableProperty]
	public partial string ReadAtText { get; set; }

	/// <inheritdoc/>
	protected override async Task OnActivatedAsync(CancellationToken cancellationToken)
	{
		// Follows the printer until the tab closes; a printer that can't be read is given as Unknown, with why
		await foreach (PrinterStatus status in this.printer.WatchStatusAsync(this.PollInterval, cancellationToken))
		{
			this.Apply(status);
		}
	}

	/// <summary>
	/// Shows a status, and records what changed.
	/// </summary>
	/// <param name="status">The status.</param>
	private void Apply(PrinterStatus status)
	{
		this.StateText = DisplayNames.For(status.State);
		this.MessageText = DisplayNames.OrNotReported(status.StateMessage);
		this.AcceptingJobsText = DisplayNames.ForYesNo(status.IsAcceptingJobs);
		this.ReadAtText = status.Timestamp.ToLocalTime().ToString(StatusTabViewModel.TimeFormat, CultureInfo.CurrentCulture);

		this.Reasons.Clear();

		foreach (string reason in status.StateReasons)
		{
			this.Reasons.Add(StateReasons.Describe(reason));
		}

		this.Supplies.Clear();

		foreach (PrinterSupply supply in status.Supplies)
		{
			this.Supplies.Add(new SupplyViewModel(supply));
		}

		// Newest first, keeping the last few
		this.Changes.Insert(0, new StatusChangeViewModel(this.ReadAtText, StatusTabViewModel.DescribeChange(this.last, status)));

		while (this.Changes.Count > StatusTabViewModel.MaxChanges)
		{
			this.Changes.RemoveAt(this.Changes.Count - 1);
		}

		// Last, so nothing sees a status half shown
		this.last = status;
		this.HasStatus = true;
		this.onStatus(status);
	}

	/// <summary>
	/// Says what changed from one status to the next.
	/// </summary>
	/// <param name="before">The status before, or null for the first.</param>
	/// <param name="after">The status now.</param>
	/// <returns>The changes, in words.</returns>
	internal static string DescribeChange(PrinterStatus? before, PrinterStatus after)
	{
		ArgumentNullException.ThrowIfNull(after);

		if (before == null)
		{
			return DemoStrings.FormatChangeFirst(DisplayNames.For(after.State));
		}

		List<string> changes = [];

		if (before.State != after.State)
		{
			changes.Add(DemoStrings.FormatChangeState(DisplayNames.For(before.State), DisplayNames.For(after.State)));
		}

		if (before.StateMessage != after.StateMessage)
		{
			changes.Add(DemoStrings.FormatChangeMessage(DisplayNames.OrNotReported(after.StateMessage)));
		}

		if (before.IsAcceptingJobs != after.IsAcceptingJobs)
		{
			changes.Add(DemoStrings.FormatChangeAcceptingJobs(DisplayNames.ForYesNo(after.IsAcceptingJobs)));
		}

		foreach (string added in after.StateReasons.Except(before.StateReasons))
		{
			changes.Add(DemoStrings.FormatChangeReasonAdded(added));
		}

		foreach (string removed in before.StateReasons.Except(after.StateReasons))
		{
			changes.Add(DemoStrings.FormatChangeReasonRemoved(removed));
		}

		if (!before.Supplies.SequenceEqual(after.Supplies))
		{
			changes.Add(DemoStrings.ChangeSupplies);
		}

		// The watch gives a status only when something changed, but say so plainly if nothing shown here did
		return changes.Count > 0 ? string.Join(StatusTabViewModel.ChangeSeparator, changes) : DemoStrings.ChangeOther;
	}
}
