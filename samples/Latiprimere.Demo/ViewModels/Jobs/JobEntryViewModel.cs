using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Latiprimere.Demo.Presentation;
using Latiprimere.Demo.Printing;
using Latiprimere.Demo.Resources;
using Latiprimere.Demo.Settings;
using Latiprimere.Demo.ViewModels.Printers;

namespace Latiprimere.Demo.ViewModels.Jobs;

/// <summary>
/// A job on the Jobs page: a row in the list, and the job chosen beside it. It keeps its printer and job IDs, so it
/// can be looked up again with <see cref="IPrinter.GetJobAsync"/> after the print systems are rebuilt or the demo
/// restarts, and follows its job with <see cref="PrintJobExtensions.WatchStatusAsync(IPrintJob, CancellationToken)"/>
/// while the page is open (ADR 0068, "DA-4 in detail").
/// </summary>
internal sealed partial class JobEntryViewModel : ObservableObject, IDisposable
{
	/// <summary>How many of the statuses read are kept, newest first.</summary>
	public const int MaxChanges = 20;

	/// <summary>The name Latiprimere's Windows print system goes by, whose jobs give no reasons.</summary>
	internal const string WindowsPrintSystemName = "Windows";

	private const string TimeFormat = "T";            // When a status was read, in the user's long time format
	private const string SubmittedFormat = "g";       // When a job was submitted, as a short date and time
	private const string ReasonSeparator = ", ";      // Between the job's reasons
	private const string ChangeSeparator = "; ";      // Between the changes in one status

	private IPrintJob? job;                           // The job, from the print systems in use, or null
	private PrintJobStatus? last;                     // The status read last, or null
	private CancellationTokenSource? followCancellation; // Stops following; null while not following
	private CancellationToken followPageToken;        // The page's token from the last Follow, to follow a restarted job

	/// <summary>
	/// Initialises a new instance of the <see cref="JobEntryViewModel"/> class, for a job not yet in hand.
	/// </summary>
	/// <param name="printerId">The printer's ID.</param>
	/// <param name="jobId">The job's ID.</param>
	/// <param name="printerName">The printer's name.</param>
	/// <param name="contentName">What was printed.</param>
	/// <param name="submittedAt">When it was submitted, or looked up.</param>
	/// <param name="origin">Where it came from.</param>
	public JobEntryViewModel(string printerId, string jobId, string printerName, string contentName, DateTimeOffset submittedAt, JobOrigin origin)
	{
		ArgumentNullException.ThrowIfNull(printerId);
		ArgumentNullException.ThrowIfNull(jobId);

		this.PrinterId = printerId;
		this.JobId = jobId;
		this.PrinterName = printerName;
		this.ContentName = contentName;
		this.SubmittedAt = submittedAt;
		this.Origin = origin;
		this.Lookup = JobLookup.Reconnecting;
		this.StateText = DemoStrings.JobReconnecting;
		this.PagesText = DemoStrings.NotReported;
		this.UsedText = DemoStrings.NotReported;
		this.ReasonsText = DemoStrings.NoReasons;
		this.ReadAtText = DemoStrings.JobNotReadYet;
		this.FeatureText = string.Empty;
		this.NewPriority = PrintOptions.MaximumPriority;
	}

	/// <summary>Gets the printer's ID, as the catalog gives it.</summary>
	public string PrinterId { get; }

	/// <summary>Gets the job's ID, as the print system gave it.</summary>
	public string JobId { get; }

	/// <summary>Gets the printer's name.</summary>
	public string PrinterName { get; }

	/// <summary>Gets what was printed.</summary>
	public string ContentName { get; }

	/// <summary>Gets when it was submitted, or looked up.</summary>
	public DateTimeOffset SubmittedAt { get; }

	/// <summary>Gets when it was submitted, or looked up, as shown.</summary>
	public string SubmittedText
	{
		get
		{
			return this.SubmittedAt.ToLocalTime().ToString(JobEntryViewModel.SubmittedFormat, CultureInfo.CurrentCulture);
		}
	}

	/// <summary>Gets where it came from.</summary>
	public JobOrigin Origin { get; }

	/// <summary>Gets where it came from, as shown.</summary>
	public string OriginText
	{
		get
		{
			return this.Origin switch
			{
				JobOrigin.LookedUp => DemoStrings.JobOriginLookedUp,
				JobOrigin.EarlierRun => DemoStrings.JobOriginEarlierRun,
				_ => DemoStrings.JobOriginThisSession,
			};
		}
	}

	/// <summary>Gets the printer by name and ID, as shown.</summary>
	public string PrinterText
	{
		get
		{
			return DemoStrings.FormatJobPrinter(this.PrinterName, this.PrinterId);
		}
	}

	/// <summary>Gets the job, from the print systems in use, or null while it isn't in hand.</summary>
	public IPrintJob? Job
	{
		get
		{
			return this.job;
		}
	}

	/// <summary>Gets the work of following the job started last, which the tests wait for.</summary>
	public Task FollowTask { get; private set; } = Task.CompletedTask;

	/// <summary>Gets a value indicating whether the job is being followed.</summary>
	public bool IsFollowing
	{
		get
		{
			return this.followCancellation != null;
		}
	}

	/// <summary>Gets the statuses read, newest first, with what changed.</summary>
	public ObservableCollection<StatusChangeViewModel> Changes { get; } = [];

	/// <summary>Gets or sets whether the job is in hand.</summary>
	[ObservableProperty]
	[NotifyCanExecuteChangedFor(nameof(CancelCommand))]
	[NotifyCanExecuteChangedFor(nameof(ReadAgainCommand))]
	[NotifyCanExecuteChangedFor(nameof(HoldCommand))]
	[NotifyCanExecuteChangedFor(nameof(ReleaseCommand))]
	[NotifyCanExecuteChangedFor(nameof(RestartCommand))]
	[NotifyCanExecuteChangedFor(nameof(SetPriorityCommand))]
	public partial JobLookup Lookup { get; set; }

	/// <summary>Gets or sets the printer's print system, such as "Windows", or null when not known.</summary>
	[ObservableProperty]
	public partial string? PrintSystemName { get; set; }

	/// <summary>Gets or sets the job's state, or what is being done to find it.</summary>
	[ObservableProperty]
	public partial string StateText { get; set; }

	/// <summary>Gets or sets the pages printed so far.</summary>
	[ObservableProperty]
	public partial string PagesText { get; set; }

	/// <summary>Gets or sets what the job used: sides, sheets, and colour against black, where the print system counts
	/// them (ADR 0084).</summary>
	[ObservableProperty]
	public partial string UsedText { get; set; }

	/// <summary>Gets or sets the print system's message about the job, or null.</summary>
	[ObservableProperty]
	public partial string? MessageText { get; set; }

	/// <summary>Gets or sets why the job is in its state, as IPP keywords.</summary>
	[ObservableProperty]
	public partial string ReasonsText { get; set; }

	/// <summary>Gets or sets when the status was read.</summary>
	[ObservableProperty]
	public partial string ReadAtText { get; set; }

	/// <summary>Gets or sets what <see cref="IPrintJob.GetFeature{T}"/> gives, in words.</summary>
	[ObservableProperty]
	public partial string FeatureText { get; set; }

	/// <summary>Gets or sets a value indicating whether the job has finished: printed, cancelled, failed, or no longer known.</summary>
	[ObservableProperty]
	[NotifyCanExecuteChangedFor(nameof(CancelCommand))]
	[NotifyCanExecuteChangedFor(nameof(HoldCommand))]
	[NotifyCanExecuteChangedFor(nameof(ReleaseCommand))]
	[NotifyCanExecuteChangedFor(nameof(SetPriorityCommand))]
	public partial bool IsFinished { get; set; }

	/// <summary>Gets or sets why the job can't be followed, such as its being no longer known, or null.</summary>
	[ObservableProperty]
	public partial ErrorInfo? Problem { get; set; }

	/// <summary>Gets or sets what came of cancelling, or null.</summary>
	[ObservableProperty]
	public partial string? CancelResult { get; set; }

	/// <summary>Gets or sets what came of holding, releasing, restarting or reordering the job, or null (ADR 0077).</summary>
	[ObservableProperty]
	public partial string? ChangeResult { get; set; }

	/// <summary>Gets or sets the priority to give the job, from 1 to 100, or null while the box is empty.</summary>
	[ObservableProperty]
	[NotifyCanExecuteChangedFor(nameof(SetPriorityCommand))]
	public partial decimal? NewPriority { get; set; }

	/// <summary>
	/// Makes an entry for a job printed in this session.
	/// </summary>
	/// <param name="sessionJob">The job.</param>
	/// <returns>The entry, with the job in hand.</returns>
	public static JobEntryViewModel FromSession(SessionJob sessionJob)
	{
		ArgumentNullException.ThrowIfNull(sessionJob);

		JobEntryViewModel entry = new JobEntryViewModel(
			sessionJob.Job.PrinterId,
			sessionJob.Job.Id,
			sessionJob.PrinterName,
			sessionJob.ContentName,
			sessionJob.SubmittedAt,
			JobOrigin.ThisSession);

		entry.Attach(sessionJob.Job, sessionJob.PrintSystemName);

		return entry;
	}

	/// <summary>
	/// Makes an entry for a job remembered from an earlier run, to be looked up again.
	/// </summary>
	/// <param name="remembered">The job, as the settings remember it.</param>
	/// <returns>The entry, not yet in hand.</returns>
	public static JobEntryViewModel FromRemembered(RememberedJob remembered)
	{
		ArgumentNullException.ThrowIfNull(remembered);

		return new JobEntryViewModel(
			remembered.PrinterId,
			remembered.JobId,
			remembered.PrinterName,
			remembered.ContentName,
			remembered.SubmittedAt,
			JobOrigin.EarlierRun);
	}

	/// <summary>
	/// Gives the job, as the settings remember it.
	/// </summary>
	/// <returns>Its IDs and what it was.</returns>
	public RememberedJob ToRemembered()
	{
		return new RememberedJob
		{
			PrinterId = this.PrinterId,
			JobId = this.JobId,
			PrinterName = this.PrinterName,
			ContentName = this.ContentName,
			SubmittedAt = this.SubmittedAt,
		};
	}

	/// <summary>
	/// Puts the job in hand, from the print systems in use.
	/// </summary>
	/// <param name="printJob">The job.</param>
	/// <param name="printSystemName">Its printer's print system, or null when not known.</param>
	public void Attach(IPrintJob printJob, string? printSystemName)
	{
		ArgumentNullException.ThrowIfNull(printJob);

		this.StopFollowing();
		this.job = printJob;
		this.PrintSystemName = printSystemName;
		this.Problem = null;
		this.FeatureText = JobEntryViewModel.DescribeFeature(printJob);
		this.Lookup = JobLookup.Connected;
		this.ShowState();
	}

	/// <summary>
	/// Follows the job, unless it has finished, isn't in hand, or is already followed.
	/// </summary>
	/// <param name="pageToken">Cancelled when the page closes, which stops following.</param>
	public void Follow(CancellationToken pageToken)
	{
		if (this.job is not IPrintJob printJob || this.IsFinished || pageToken.IsCancellationRequested)
		{
			return;
		}

		if (this.followCancellation is { IsCancellationRequested: false })
		{
			return;
		}

		// Let go of one stopped by the page closing whose work hasn't ended yet
		this.StopFollowing();

		CancellationTokenSource cancellation = CancellationTokenSource.CreateLinkedTokenSource(pageToken);

		this.followPageToken = pageToken;
		this.followCancellation = cancellation;
		this.OnPropertyChanged(nameof(this.IsFollowing));
		this.FollowTask = this.FollowAsync(printJob, cancellation);
	}

	/// <summary>
	/// Stops following the job, if it is followed.
	/// </summary>
	public void StopFollowing()
	{
		CancellationTokenSource? cancellation = Interlocked.Exchange(ref this.followCancellation, null);

		if (cancellation != null)
		{
			cancellation.Cancel();
			cancellation.Dispose();
			this.OnPropertyChanged(nameof(this.IsFollowing));
		}
	}

	/// <summary>
	/// Looks the job up again in the print systems in use: <see cref="IPrinterCatalog.GetPrinterAsync"/>, then
	/// <see cref="IPrinter.GetJobAsync"/>. Its job from before belongs to print systems that are gone, so it is let go
	/// of first.
	/// </summary>
	/// <param name="catalog">The catalog of the print systems in use.</param>
	/// <param name="cancellationToken">Cancelled when the print systems are rebuilt again, or the page goes.</param>
	/// <returns>A task that completes once it is found, or known not to be.</returns>
	public async Task ReconnectAsync(IPrinterCatalog catalog, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(catalog);

		this.StopFollowing();
		this.job = null;
		this.Problem = null;
		this.CancelResult = null;
		this.ChangeResult = null;
		this.Lookup = JobLookup.Reconnecting;
		this.ShowState();

		try
		{
			IPrinter printer = await catalog.GetPrinterAsync(this.PrinterId, cancellationToken);
			IPrintJob? found = await printer.GetJobAsync(this.JobId, cancellationToken);

			if (found == null)
			{
				// Most likely finished: print systems forget finished jobs, Windows as soon as they have printed
				this.Lookup = JobLookup.NoLongerKnown;
				this.Problem = new ErrorInfo(DemoStrings.JobNoLongerKnownTitle, DemoStrings.JobNoLongerKnownMessage);
				this.ShowState();

				return;
			}

			this.Attach(found, printer.Info.PrintSystemName);
		}
		catch (PrintException exception)
		{
			// The printer has gone, or its print system failed: explained, and tried again at the next rebuild
			this.Lookup = JobLookup.Unreachable;
			this.Problem = ErrorPresenter.Describe(exception, this.PrintSystemName);
			this.ShowState();
		}
	}

	/// <summary>
	/// Shows a status of the job, and records what changed.
	/// </summary>
	/// <param name="status">The status.</param>
	public void Apply(PrintJobStatus status)
	{
		ArgumentNullException.ThrowIfNull(status);

		string readAt = status.Timestamp.ToLocalTime().ToString(JobEntryViewModel.TimeFormat, CultureInfo.CurrentCulture);

		// Newest first, keeping the last few
		this.Changes.Insert(0, new StatusChangeViewModel(readAt, JobEntryViewModel.DescribeChange(this.last, status)));

		while (this.Changes.Count > JobEntryViewModel.MaxChanges)
		{
			this.Changes.RemoveAt(this.Changes.Count - 1);
		}

		this.last = status;
		this.ReadAtText = readAt;
		this.ShowState();
	}

	/// <summary>
	/// Says what changed from one status of a job to the next.
	/// </summary>
	/// <param name="before">The status before, or null for the first.</param>
	/// <param name="after">The status now.</param>
	/// <returns>The changes, in words.</returns>
	internal static string DescribeChange(PrintJobStatus? before, PrintJobStatus after)
	{
		ArgumentNullException.ThrowIfNull(after);

		if (before == null)
		{
			return DemoStrings.FormatChangeFirst(DisplayNames.For(after));
		}

		List<string> changes = [];

		if (before.State != after.State || before.IsEndUnknown != after.IsEndUnknown)
		{
			changes.Add(DemoStrings.FormatChangeState(DisplayNames.For(before), DisplayNames.For(after)));
		}

		if (before.StateMessage != after.StateMessage)
		{
			changes.Add(DemoStrings.FormatChangeMessage(DisplayNames.OrNotReported(after.StateMessage)));
		}

		if (before.PagesCompleted != after.PagesCompleted)
		{
			changes.Add(DemoStrings.FormatChangePages(JobEntryViewModel.DescribePages(after.PagesCompleted)));
		}

		foreach (string added in after.StateReasons.Except(before.StateReasons))
		{
			changes.Add(DemoStrings.FormatChangeReasonAdded(added));
		}

		foreach (string removed in before.StateReasons.Except(after.StateReasons))
		{
			changes.Add(DemoStrings.FormatChangeReasonRemoved(removed));
		}

		// Read again, or after reconnecting, a status can be the same as the one before
		return changes.Count > 0 ? string.Join(JobEntryViewModel.ChangeSeparator, changes) : DemoStrings.ChangeNone;
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		this.StopFollowing();
	}

	/// <summary>
	/// Says what <see cref="IPrintJob.GetFeature{T}"/> gives for the job: no print system offers a feature of its own
	/// for jobs yet, so the job itself, which is what asking for <see cref="IPrintJob"/> gives (ADR 0068, "DA-4 in
	/// detail", decision 3).
	/// </summary>
	/// <param name="printJob">The job.</param>
	/// <returns>What it gives, in words.</returns>
	private static string DescribeFeature(IPrintJob printJob)
	{
		IPrintJob? feature = printJob.GetFeature<IPrintJob>();

		return feature == null
			? DemoStrings.JobFeatureNone
			: DemoStrings.FormatJobFeatureSelf(feature.GetType().Name);
	}

	/// <summary>
	/// Says what a job used, where the print system counts it.
	/// </summary>
	/// <param name="status">The status, or null before one is read.</param>
	/// <returns>The counts, in words.</returns>
	private static string DescribeUsed(PrintJobStatus? status)
	{
		List<string> parts = new List<string>();

		if (status?.ImpressionsCompleted is int sides)
		{
			parts.Add(DemoStrings.FormatUsedSides(sides.ToString(CultureInfo.CurrentCulture)));
		}

		if (status?.SheetsCompleted is int sheets)
		{
			parts.Add(DemoStrings.FormatUsedSheets(sheets.ToString(CultureInfo.CurrentCulture)));
		}

		if (status?.ColorImpressionsCompleted is int color && status.MonochromeImpressionsCompleted is int black)
		{
			parts.Add(DemoStrings.FormatUsedColor(color.ToString(CultureInfo.CurrentCulture), black.ToString(CultureInfo.CurrentCulture)));
		}

		return parts.Count == 0 ? DemoStrings.NotReported : string.Join(", ", parts);
	}

	/// <summary>
	/// Says how many pages have printed.
	/// </summary>
	/// <param name="pages">The pages, or null when the print system doesn't say.</param>
	/// <returns>The pages, in words.</returns>
	private static string DescribePages(int? pages)
	{
		return pages is int count
			? DemoStrings.FormatJobPages(count.ToString(CultureInfo.CurrentCulture))
			: DemoStrings.NotReported;
	}

	/// <summary>
	/// Shows the status read last, or what is being done to find the job, and whether it has finished.
	/// </summary>
	private void ShowState()
	{
		PrintJobStatus? status = this.last;

		this.StateText = this.Lookup switch
		{
			JobLookup.Reconnecting => DemoStrings.JobReconnecting,
			JobLookup.NoLongerKnown => DemoStrings.JobNoLongerKnown,
			JobLookup.Unreachable => DemoStrings.JobUnreachable,
			_ => status == null ? DemoStrings.JobNotReadYet : DisplayNames.For(status)
		};

		this.PagesText = JobEntryViewModel.DescribePages(status?.PagesCompleted);
		this.UsedText = JobEntryViewModel.DescribeUsed(status);
		this.MessageText = string.IsNullOrWhiteSpace(status?.StateMessage) ? null : status.StateMessage;

		// A Windows job never gives reasons, so say so rather than leave it looking like none applied
		if (status is { StateReasons.Count: > 0 })
		{
			this.ReasonsText = string.Join(JobEntryViewModel.ReasonSeparator, status.StateReasons);
		}
		else
		{
			this.ReasonsText = this.PrintSystemName == JobEntryViewModel.WindowsPrintSystemName
				? DemoStrings.JobReasonsWindows
				: DemoStrings.NoReasons;
		}

		// Finished once the print system says so, or no longer knows it; one that can't be reached may yet be found
		this.IsFinished = this.Lookup == JobLookup.NoLongerKnown || (status?.IsTerminal ?? false);
	}

	/// <summary>
	/// Follows the job until it finishes, or following stops: a failure to read it is shown, not thrown.
	/// </summary>
	/// <param name="printJob">The job.</param>
	/// <param name="cancellation">Stops following.</param>
	/// <returns>The work.</returns>
	private async Task FollowAsync(IPrintJob printJob, CancellationTokenSource cancellation)
	{
		CancellationToken cancellationToken = cancellation.Token;

		try
		{
			// The extension method, at the default interval: the Print tab's last job uses the member with an interval
			await foreach (PrintJobStatus status in PrintJobExtensions.WatchStatusAsync(printJob, cancellationToken))
			{
				this.Apply(status);
			}
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
			// The page closed, or the job was let go of
		}
		catch (PrintException exception)
		{
			this.Problem = ErrorPresenter.Describe(exception, this.PrintSystemName);
		}
		finally
		{
			// Let go of it, unless something else already has
			if (Interlocked.CompareExchange(ref this.followCancellation, null, cancellation) == cancellation)
			{
				cancellation.Dispose();
				this.OnPropertyChanged(nameof(this.IsFollowing));
			}
		}
	}

	/// <summary>
	/// Asks the print system to cancel the job.
	/// </summary>
	/// <returns>A task that completes once it has answered.</returns>
	[RelayCommand(CanExecute = nameof(CanCancel))]
	private async Task CancelAsync()
	{
		if (this.job is not IPrintJob printJob)
		{
			return;
		}

		try
		{
			bool cancelled = await printJob.CancelAsync(CancellationToken.None);

			this.CancelResult = cancelled ? DemoStrings.JobCancelled : DemoStrings.JobNotCancelled;
		}
		catch (Exception exception) when (exception is PrintException or NotSupportedException)
		{
			this.CancelResult = ErrorPresenter.Describe(exception).Message;
		}
	}

	/// <summary>
	/// Says whether the job can be cancelled: in hand and not finished.
	/// </summary>
	/// <returns>Whether it can.</returns>
	private bool CanCancel()
	{
		return this.Lookup == JobLookup.Connected && !this.IsFinished;
	}

	/// <summary>
	/// Holds the job with <see cref="IPrintJob.HoldAsync"/>, so it waits until released (ADR 0077).
	/// </summary>
	/// <returns>A task that completes once the print system has answered.</returns>
	[RelayCommand(CanExecute = nameof(CanChange))]
	private async Task HoldAsync()
	{
		await this.ChangeAsync(job => job.HoldAsync(CancellationToken.None), DemoStrings.JobHeld, DemoStrings.JobNotHeld);
	}

	/// <summary>
	/// Releases the job with <see cref="IPrintJob.ReleaseAsync"/> (ADR 0077).
	/// </summary>
	/// <returns>A task that completes once the print system has answered.</returns>
	[RelayCommand(CanExecute = nameof(CanChange))]
	private async Task ReleaseAsync()
	{
		await this.ChangeAsync(job => job.ReleaseAsync(CancellationToken.None), DemoStrings.JobReleased, DemoStrings.JobNotReleased);
	}

	/// <summary>
	/// Prints the job again with <see cref="IPrintJob.RestartAsync"/>, and follows it again (ADR 0077).
	/// </summary>
	/// <returns>A task that completes once the print system has answered.</returns>
	[RelayCommand(CanExecute = nameof(CanReadAgain))]
	private async Task RestartAsync()
	{
		bool isRestarted = await this.ChangeAsync(job => job.RestartAsync(CancellationToken.None), DemoStrings.JobRestarted, DemoStrings.JobNotRestarted);

		if (isRestarted)
		{
			this.Follow(this.followPageToken);
		}
	}

	/// <summary>
	/// Gives the job the priority in <see cref="NewPriority"/> with <see cref="IPrintJob.SetPriorityAsync"/>
	/// (ADR 0077).
	/// </summary>
	/// <returns>A task that completes once the print system has answered.</returns>
	[RelayCommand(CanExecute = nameof(CanSetPriority))]
	private async Task SetPriorityAsync()
	{
		int priority = WholeNumbers.ToWhole(this.NewPriority ?? PrintOptions.MaximumPriority);

		await this.ChangeAsync
		(
			job => job.SetPriorityAsync(priority, CancellationToken.None),
			DemoStrings.FormatJobPrioritySet(priority),
			DemoStrings.JobPriorityNotSet
		);
	}

	/// <summary>
	/// Asks the print system for a change to the job, says what came of it, then reads its status again.
	/// </summary>
	/// <param name="change">Asks for the change.</param>
	/// <param name="changed">What to say when it was made.</param>
	/// <param name="unchanged">What to say when the job's state didn't allow it.</param>
	/// <returns>Whether it was made.</returns>
	private async Task<bool> ChangeAsync(Func<IPrintJob, Task<bool>> change, string changed, string unchanged)
	{
		if (this.job is not IPrintJob printJob)
		{
			return false;
		}

		bool isChanged = false;

		try
		{
			isChanged = await change(printJob);
			this.ChangeResult = isChanged ? changed : unchanged;
		}
		catch (Exception exception) when (exception is PrintException or NotSupportedException)
		{
			// A print system or printer that can't, or a job of another user's
			this.ChangeResult = ErrorPresenter.Describe(exception).Message;
		}

		await this.ReadAgainAsync();

		return isChanged;
	}

	/// <summary>
	/// Says whether the job can be held, released or reordered: in hand and not finished.
	/// </summary>
	/// <returns>Whether it can.</returns>
	private bool CanChange()
	{
		return this.Lookup == JobLookup.Connected && !this.IsFinished;
	}

	/// <summary>
	/// Says whether the job can be reordered: as <see cref="CanChange"/>, with a priority from 1 to 100 given.
	/// </summary>
	/// <returns>Whether it can.</returns>
	private bool CanSetPriority()
	{
		return this.CanChange() && this.NewPriority is >= 1 and <= 100;
	}

	/// <summary>
	/// Reads the job's status once with <see cref="IPrintJob.GetStatusAsync"/>.
	/// </summary>
	/// <returns>A task that completes once it is read, or the read has failed.</returns>
	[RelayCommand(CanExecute = nameof(CanReadAgain))]
	private async Task ReadAgainAsync()
	{
		if (this.job is not IPrintJob printJob)
		{
			return;
		}

		try
		{
			PrintJobStatus status = await printJob.GetStatusAsync(CancellationToken.None);

			// Only if it is still the job in hand: a rebuild meanwhile has let go of it
			if (this.job == printJob)
			{
				this.Problem = null;
				this.Apply(status);
			}
		}
		catch (PrintException exception)
		{
			this.Problem = ErrorPresenter.Describe(exception, this.PrintSystemName);
		}
	}

	/// <summary>
	/// Says whether the job can be read: in hand.
	/// </summary>
	/// <returns>Whether it can.</returns>
	private bool CanReadAgain()
	{
		return this.Lookup == JobLookup.Connected;
	}
}
