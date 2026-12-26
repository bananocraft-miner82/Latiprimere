using System.Collections.ObjectModel;
using System.Collections.Specialized;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Latiprimere.Demo.Presentation;
using Latiprimere.Demo.Printing;
using Latiprimere.Demo.Resources;
using Latiprimere.Demo.Settings;
using Latiprimere.Demo.ViewModels.Jobs;
using Latiprimere.Outbox;

namespace Latiprimere.Demo.ViewModels;

/// <summary>
/// The Jobs page: the jobs printed in this session, jobs found by their IDs, and jobs remembered from earlier runs,
/// each followed while the page is open, and the job chosen, to read and cancel (ADR 0068, "DA-4 in detail").
/// </summary>
/// <remarks>
/// Every job keeps its printer and job IDs. When the settings rebuild the print systems, the jobs in hand belong to
/// the old ones, so each is looked up again with <see cref="IPrinterCatalog.GetPrinterAsync"/> and
/// <see cref="IPrinter.GetJobAsync"/>; the first build, at start-up, also lists the jobs remembered from the run
/// before, and looks them up the same way. The last <see cref="MaxRememberedJobs"/> are saved in the settings.
/// </remarks>
internal sealed partial class JobsPageViewModel : PageViewModel
{
	/// <summary>How many jobs are remembered between runs, newest first.</summary>
	public const int MaxRememberedJobs = 20;

	private readonly IPrintServices printServices;              // Latiprimere, built from the settings
	private readonly ICurrentSettings settings;                  // Where the jobs are remembered
	private readonly ISessionJobs sessionJobs;                   // The jobs printed in this session
	private readonly IDemoOutbox? outbox;                        // Jobs waiting for printers that are off, or null
	private bool outboxIsListed;                                 // Whether the outbox's jobs are listed
	private bool printersAreStale = true;                        // Whether Find's printers must be read when the page opens
	private bool rememberedAreListed;                            // Whether the jobs from the run before are listed
	private CancellationTokenSource? reconnectCancellation;      // Cancelled when the print systems are rebuilt again

	/// <summary>
	/// Initialises a new instance of the <see cref="JobsPageViewModel"/> class.
	/// </summary>
	/// <param name="printServices">Latiprimere, built from the settings.</param>
	/// <param name="settings">The settings, where the jobs are remembered.</param>
	/// <param name="sessionJobs">The jobs printed in this session.</param>
	/// <param name="outbox">The outbox, whose jobs are listed too; <see langword="null"/> without one.</param>
	public JobsPageViewModel(IPrintServices printServices, ICurrentSettings settings, ISessionJobs sessionJobs, IDemoOutbox? outbox = null)
		: base(DemoStrings.JobsPageTitle, DemoStrings.JobsPageDescription)
	{
		ArgumentNullException.ThrowIfNull(printServices);
		ArgumentNullException.ThrowIfNull(settings);
		ArgumentNullException.ThrowIfNull(sessionJobs);

		this.printServices = printServices;
		this.settings = settings;
		this.sessionJobs = sessionJobs;
		this.FindJobId = string.Empty;

		this.Entries.CollectionChanged += this.OnEntriesChanged;
		this.AddSessionJobs(this.sessionJobs.Jobs);
		((INotifyCollectionChanged)this.sessionJobs.Jobs).CollectionChanged += this.OnSessionJobsChanged;
		this.printServices.Changed += this.OnPrintServicesChanged;
		this.outbox = outbox;

		if (this.outbox != null)
		{
			this.outbox.JobQueued += this.OnOutboxJobQueued;
		}
	}

	/// <summary>Gets the outbox's jobs, newest first (ADR 0088).</summary>
	public ObservableCollection<OutboxJobRow> OutboxJobs { get; } = [];

	/// <summary>Gets whether there is an outbox.</summary>
	public bool HasOutbox
	{
		get
		{
			return this.outbox != null;
		}
	}

	/// <summary>Gets what the outbox is and where its jobs wait, or null without one.</summary>
	public string? OutboxSummary
	{
		get
		{
			return this.outbox is null ? null : DemoStrings.FormatOutboxSummary(this.outbox.Folder);
		}
	}

	/// <summary>Gets the outbox's listing or addition last started, which the tests wait for.</summary>
	public Task OutboxTask { get; private set; } = Task.CompletedTask;

	/// <summary>Gets or sets why the outbox couldn't be listed or changed, or null.</summary>
	[ObservableProperty]
	public partial ErrorInfo? OutboxMessage { get; set; }

	/// <summary>Gets the jobs, newest first.</summary>
	public ObservableCollection<JobEntryViewModel> Entries { get; } = [];

	/// <summary>Gets the printers "Find a job" offers.</summary>
	public ObservableCollection<JobPrinterChoice> FindPrinters { get; } = [];

	/// <summary>Gets the jobs last listed from the chosen printer's queue (ADR 0070).</summary>
	public ObservableCollection<QueueJobRow> QueueJobs { get; } = [];

	/// <summary>Gets a value indicating whether any jobs are listed.</summary>
	public bool HasEntries
	{
		get
		{
			return this.Entries.Count > 0;
		}
	}

	/// <summary>Gets the work of looking every job up again last started, which the tests wait for.</summary>
	public Task ReconnectTask { get; private set; } = Task.CompletedTask;

	/// <summary>Gets the save of the jobs to remember last started, which the tests wait for.</summary>
	public Task SaveTask { get; private set; } = Task.CompletedTask;

	/// <summary>Gets the reading of Find's printers last started, which the tests wait for.</summary>
	public Task FindPrintersTask { get; private set; } = Task.CompletedTask;

	/// <summary>Gets or sets the job chosen, shown beside the list, or null.</summary>
	[ObservableProperty]
	public partial JobEntryViewModel? SelectedEntry { get; set; }

	/// <summary>Gets or sets the printer to find a job on, or null.</summary>
	[ObservableProperty]
	[NotifyCanExecuteChangedFor(nameof(FindCommand))]
	[NotifyCanExecuteChangedFor(nameof(ListQueueCommand))]
	public partial JobPrinterChoice? FindPrinter { get; set; }

	/// <summary>Gets or sets the ID of the job to find.</summary>
	[ObservableProperty]
	[NotifyCanExecuteChangedFor(nameof(FindCommand))]
	public partial string FindJobId { get; set; }

	/// <summary>Gets or sets a value indicating whether a job is being looked up.</summary>
	[ObservableProperty]
	[NotifyCanExecuteChangedFor(nameof(FindCommand))]
	public partial bool IsFinding { get; set; }

	/// <summary>Gets or sets what came of finding a job, when it wasn't found, or null.</summary>
	[ObservableProperty]
	public partial ErrorInfo? FindMessage { get; set; }

	/// <summary>Gets or sets a value indicating whether the queue's finished jobs are listed too.</summary>
	[ObservableProperty]
	public partial bool QueueIncludeFinished { get; set; }

	/// <summary>Gets or sets a value indicating whether only the user's own jobs are listed.</summary>
	[ObservableProperty]
	public partial bool QueueOnlyMine { get; set; }

	/// <summary>Gets or sets a value indicating whether the queue is being listed.</summary>
	[ObservableProperty]
	[NotifyCanExecuteChangedFor(nameof(ListQueueCommand))]
	public partial bool IsListingQueue { get; set; }

	/// <summary>Gets or sets what the queue's listing found, or null before one.</summary>
	[ObservableProperty]
	public partial string? QueueSummary { get; set; }

	/// <summary>Gets or sets why the queue couldn't be listed, or null.</summary>
	[ObservableProperty]
	public partial ErrorInfo? QueueMessage { get; set; }

	/// <inheritdoc/>
	protected override Task OnActivatedAsync(CancellationToken cancellationToken)
	{
		// Follow every job not finished while the page is open; each stops when it closes
		foreach (JobEntryViewModel entry in this.Entries)
		{
			entry.Follow(cancellationToken);
		}

		if (this.printersAreStale)
		{
			this.FindPrintersTask = this.ReloadFindPrintersAsync(cancellationToken);
		}

		foreach (OutboxJobRow row in this.OutboxJobs)
		{
			row.Follow(cancellationToken);
		}

		if (this.outbox != null && !this.outboxIsListed)
		{
			this.OutboxTask = this.ListOutboxAsync(this.outbox, cancellationToken);
		}

		return Task.WhenAll(this.FindPrintersTask, this.OutboxTask);
	}

	/// <inheritdoc/>
	protected override void Dispose(bool disposing)
	{
		if (disposing)
		{
			this.printServices.Changed -= this.OnPrintServicesChanged;
			((INotifyCollectionChanged)this.sessionJobs.Jobs).CollectionChanged -= this.OnSessionJobsChanged;

			if (this.outbox != null)
			{
				this.outbox.JobQueued -= this.OnOutboxJobQueued;
			}
			this.CancelReconnect();

			foreach (JobEntryViewModel entry in this.Entries)
			{
				entry.Dispose();
			}
		}

		base.Dispose(disposing);
	}

	/// <summary>
	/// Finds a job by its ID on the printer chosen: <see cref="IPrinterCatalog.GetPrinterAsync"/>, then
	/// <see cref="IPrinter.GetJobAsync"/>.
	/// </summary>
	/// <returns>A task that completes once it is found, or known not to be.</returns>
	[RelayCommand(CanExecute = nameof(CanFind))]
	private async Task FindAsync()
	{
		if (this.FindPrinter is not JobPrinterChoice choice)
		{
			return;
		}

		string jobId = this.FindJobId.Trim();
		CancellationToken cancellationToken = this.ActiveToken;

		this.FindMessage = null;
		this.IsFinding = true;

		try
		{
			IPrinter printer = await this.printServices.Catalog.GetPrinterAsync(choice.Id, cancellationToken);
			IPrintJob? job = await printer.GetJobAsync(jobId, cancellationToken);

			if (job == null)
			{
				// Most likely finished, as GetJobAsync's documentation says; whether it printed can't be told
				this.FindMessage = new ErrorInfo(DemoStrings.JobNotKnownTitle, DemoStrings.FormatJobNotKnownMessage(jobId, printer.Info.Name));

				return;
			}

			this.ShowFound(printer, job);
		}
		catch (PrintException exception)
		{
			// The printer has gone, or its print system failed
			this.FindMessage = ErrorPresenter.Describe(exception);
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
			// The page closed while looking
		}
		finally
		{
			this.IsFinding = false;
		}
	}

	/// <summary>
	/// Lists the jobs in the queue of the printer chosen under "Find a job": <see cref="IPrinter.GetJobsAsync"/>,
	/// with the finished jobs and only the user's own as chosen (ADR 0070).
	/// </summary>
	/// <returns>A task that completes once they are listed, or known not to be.</returns>
	[RelayCommand(CanExecute = nameof(CanListQueue))]
	private async Task ListQueueAsync()
	{
		if (this.FindPrinter is not JobPrinterChoice choice)
		{
			return;
		}

		CancellationToken cancellationToken = this.ActiveToken;
		PrintJobQuery query = new PrintJobQuery { IncludeFinished = this.QueueIncludeFinished, OnlyOwnJobs = this.QueueOnlyMine };

		this.QueueMessage = null;
		this.IsListingQueue = true;

		try
		{
			IPrinter printer = await this.printServices.Catalog.GetPrinterAsync(choice.Id, cancellationToken);
			IReadOnlyList<PrintJobInfo> jobs = await printer.GetJobsAsync(query, cancellationToken);

			this.QueueJobs.Clear();

			foreach (PrintJobInfo job in jobs)
			{
				this.QueueJobs.Add(new QueueJobRow(job));
			}

			this.QueueSummary = jobs.Count == 0
				? DemoStrings.FormatQueueEmpty(printer.Info.Name)
				: DemoStrings.FormatQueueListed(jobs.Count, printer.Info.Name);
		}
		catch (Exception exception) when (exception is PrintException or NotSupportedException)
		{
			// The printer has gone, its print system failed, or it can't list its jobs
			this.QueueJobs.Clear();
			this.QueueSummary = null;
			this.QueueMessage = ErrorPresenter.Describe(exception);
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
			// The page closed while listing
		}
		finally
		{
			this.IsListingQueue = false;
		}
	}

	/// <summary>
	/// Says whether the queue can be listed: a printer chosen, and not already listing.
	/// </summary>
	/// <returns>Whether it can.</returns>
	private bool CanListQueue()
	{
		return this.FindPrinter != null && !this.IsListingQueue;
	}

	/// <summary>
	/// Opens a job listed from the queue, as "Find a job" does with its ID, so it is followed and can be cancelled.
	/// </summary>
	/// <param name="row">The job listed.</param>
	/// <returns>A task that completes once it is found, or known not to be.</returns>
	[RelayCommand]
	private async Task OpenQueueJobAsync(QueueJobRow? row)
	{
		if (row == null)
		{
			return;
		}

		CancellationToken cancellationToken = this.ActiveToken;
		this.QueueMessage = null;

		try
		{
			IPrinter printer = await this.printServices.Catalog.GetPrinterAsync(row.Job.PrinterId, cancellationToken);
			IPrintJob? job = await printer.GetJobAsync(row.JobId, cancellationToken);

			if (job == null)
			{
				this.QueueMessage = new ErrorInfo(DemoStrings.JobNotKnownTitle, DemoStrings.FormatJobNotKnownMessage(row.JobId, printer.Info.Name));

				return;
			}

			this.ShowFound(printer, job, row.Job.Name);
		}
		catch (PrintException exception)
		{
			this.QueueMessage = ErrorPresenter.Describe(exception);
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
			// The page closed while looking
		}
	}

	/// <summary>
	/// Says whether a job can be looked up: a printer chosen, an ID given, and not already looking.
	/// </summary>
	/// <returns>Whether it can.</returns>
	private bool CanFind()
	{
		return this.FindPrinter != null && !string.IsNullOrWhiteSpace(this.FindJobId) && !this.IsFinding;
	}

	/// <summary>
	/// Lists and chooses a job found: one already listed is chosen, and taken in hand again if it wasn't.
	/// </summary>
	/// <param name="printer">The printer it was found on.</param>
	/// <param name="job">The job.</param>
	/// <param name="name">The job's name, when its queue gave it, or null.</param>
	private void ShowFound(IPrinter printer, IPrintJob job, string? name = null)
	{
		JobEntryViewModel? entry = this.Entries.FirstOrDefault(listed => listed.PrinterId == printer.Info.Id && listed.JobId == job.Id);

		if (entry == null)
		{
			entry = new JobEntryViewModel(printer.Info.Id, job.Id, printer.Info.Name, name ?? DemoStrings.FormatJobFoundName(job.Id), DateTimeOffset.Now, JobOrigin.LookedUp);
			entry.Attach(job, printer.Info.PrintSystemName);
			this.Entries.Insert(0, entry);
			this.SaveTask = this.SaveRememberedAsync();
		}
		else if (entry.Lookup != JobLookup.Connected)
		{
			entry.Attach(job, printer.Info.PrintSystemName);
		}

		this.SelectedEntry = entry;

		if (this.IsActive)
		{
			entry.Follow(this.ActiveToken);
		}
	}

	/// <summary>
	/// Removes the jobs that have finished, and forgets them between runs.
	/// </summary>
	[RelayCommand]
	private void ClearFinished()
	{
		List<JobEntryViewModel> finished = this.Entries.Where(entry => entry.IsFinished).ToList();

		if (finished.Count == 0)
		{
			return;
		}

		foreach (JobEntryViewModel entry in finished)
		{
			this.Entries.Remove(entry);
			entry.Dispose();
		}

		if (this.SelectedEntry != null && !this.Entries.Contains(this.SelectedEntry))
		{
			this.SelectedEntry = null;
		}

		this.SaveTask = this.SaveRememberedAsync();
	}

	/// <summary>
	/// Reads the printers "Find a job" offers, choosing the one chosen last on the Printers page, else the first.
	/// </summary>
	/// <param name="cancellationToken">Cancelled when the page closes.</param>
	/// <returns>A task that completes once they are read, or the read has failed.</returns>
	private async Task LoadFindPrintersAsync(CancellationToken cancellationToken)
	{
		this.printersAreStale = false;
		this.FindPrinters.Clear();
		this.FindPrinter = null;

		PrinterListing listing;

		try
		{
			listing = await this.printServices.Catalog.GetPrinterListingAsync(cancellationToken);
		}
		catch (PrintException exception)
		{
			// Tried again when the page next opens
			this.printersAreStale = true;
			this.FindMessage = ErrorPresenter.Describe(exception);

			return;
		}

		foreach (PrinterInfo printer in listing.Printers)
		{
			string text = printer.PrintSystemName is string printSystem
				? DemoStrings.FormatJobFindPrinter(printer.Name, printSystem)
				: printer.Name;

			this.FindPrinters.Add(new JobPrinterChoice(printer.Id, text));
		}

		string? remembered = this.settings.Current.LastPrinterId;

		this.FindPrinter = this.FindPrinters.FirstOrDefault(choice => choice.Id == remembered) ?? this.FindPrinters.FirstOrDefault();
	}

	/// <summary>
	/// Reads Find's printers, quietly ending if the page closes, to be read when it next opens.
	/// </summary>
	/// <param name="cancellationToken">Cancelled when the page closes.</param>
	/// <returns>A task that completes once they are read.</returns>
	private async Task ReloadFindPrintersAsync(CancellationToken cancellationToken)
	{
		try
		{
			await this.LoadFindPrintersAsync(cancellationToken);
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
			// The page closed while reading; read when it next opens
			this.printersAreStale = true;
		}
	}

	/// <summary>
	/// Looks every job up again in the print systems just built, listing the jobs from the run before the first time.
	/// </summary>
	/// <param name="sender">The print services.</param>
	/// <param name="e">Nothing.</param>
	private void OnPrintServicesChanged(object? sender, EventArgs e)
	{
		// The first build is at start-up, once the settings are read: list the jobs they remember
		if (!this.rememberedAreListed)
		{
			this.rememberedAreListed = true;
			this.AddRememberedJobs(this.settings.Current.RecentJobs);
		}

		// Find's printers belong to the print systems just replaced
		this.printersAreStale = true;
		this.FindPrinters.Clear();
		this.FindPrinter = null;

		if (this.IsActive)
		{
			this.FindPrintersTask = this.ReloadFindPrintersAsync(this.ActiveToken);
		}

		this.ReconnectTask = this.ReconnectAllAsync();
	}

	/// <summary>
	/// Looks every job up again, each on its own, following those found while the page is open.
	/// </summary>
	/// <returns>A task that completes once every job is found, or known not to be.</returns>
	private async Task ReconnectAllAsync()
	{
		this.CancelReconnect();
		this.reconnectCancellation = new CancellationTokenSource();

		CancellationToken cancellationToken = this.reconnectCancellation.Token;
		IPrinterCatalog catalog = this.printServices.Catalog;

		await Task.WhenAll(this.Entries.ToList().Select(entry => this.ReconnectAsync(entry, catalog, cancellationToken)));
	}

	/// <summary>
	/// Looks one job up again, and follows it while the page is open.
	/// </summary>
	/// <param name="entry">The job.</param>
	/// <param name="catalog">The catalog of the print systems just built.</param>
	/// <param name="cancellationToken">Cancelled when the print systems are rebuilt again.</param>
	/// <returns>A task that completes once it is found, or known not to be.</returns>
	private async Task ReconnectAsync(JobEntryViewModel entry, IPrinterCatalog catalog, CancellationToken cancellationToken)
	{
		try
		{
			await entry.ReconnectAsync(catalog, cancellationToken);

			// Unless it was cleared meanwhile
			if (this.IsActive && this.Entries.Contains(entry))
			{
				entry.Follow(this.ActiveToken);
			}
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
			// Rebuilt again: the next lookup takes over
		}
	}

	/// <summary>
	/// Lists the jobs printed from the Print tab as they come.
	/// </summary>
	/// <param name="sender">The session's jobs.</param>
	/// <param name="e">What changed.</param>
	private void OnSessionJobsChanged(object? sender, NotifyCollectionChangedEventArgs e)
	{
		if (e.Action == NotifyCollectionChangedAction.Add && e.NewItems != null)
		{
			this.AddSessionJobs(e.NewItems.Cast<SessionJob>().ToList());
			this.SaveTask = this.SaveRememberedAsync();
		}
	}

	/// <summary>
	/// Lists the outbox's jobs, once, following those not settled while the page is open. The outbox starts, if it
	/// hasn't: another copy of the demo may have its folder, which is said.
	/// </summary>
	/// <param name="outbox">The outbox.</param>
	/// <param name="cancellationToken">Cancelled when the page closes.</param>
	/// <returns>A task that completes once they are listed, or couldn't be.</returns>
	private async Task ListOutboxAsync(IDemoOutbox outbox, CancellationToken cancellationToken)
	{
		this.OutboxMessage = null;

		try
		{
			foreach (OutboxJob job in await outbox.GetJobsAsync(cancellationToken))
			{
				await this.AddOutboxJobAsync(job);
			}

			this.outboxIsListed = true;
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			this.OutboxMessage = new ErrorInfo(DemoStrings.OutboxUnavailableTitle, exception.Message);
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
			// The page closed first: listed when it opens again
		}
	}

	/// <summary>
	/// Lists a job queued on a Print tab.
	/// </summary>
	/// <param name="sender">The outbox.</param>
	/// <param name="job">The job.</param>
	private void OnOutboxJobQueued(object? sender, OutboxJob job)
	{
		this.OutboxTask = this.AddOutboxJobAsync(job);
	}

	/// <summary>
	/// Lists an outbox job at the top, unless it is listed, following it while the page is open.
	/// </summary>
	/// <param name="job">The job.</param>
	/// <returns>A task that completes once it is listed.</returns>
	private async Task AddOutboxJobAsync(OutboxJob job)
	{
		if (this.OutboxJobs.Any(row => row.Job.Id == job.Id))
		{
			return;
		}

		OutboxJobStatus status = await job.GetStatusAsync(CancellationToken.None);

		if (this.OutboxJobs.Any(row => row.Job.Id == job.Id))
		{
			return;
		}

		OutboxJobRow added = new OutboxJobRow(job, status);
		this.OutboxJobs.Insert(0, added);

		if (this.IsActive)
		{
			added.Follow(this.ActiveToken);
		}
	}

	/// <summary>
	/// Cancels an outbox job that is waiting or unknown.
	/// </summary>
	/// <param name="row">The job.</param>
	/// <returns>A task that completes once it is canceled, or couldn't be.</returns>
	[RelayCommand]
	private async Task CancelOutboxJobAsync(OutboxJobRow? row)
	{
		if (row is null)
		{
			return;
		}

		this.OutboxMessage = null;

		try
		{
			await row.Job.CancelAsync(CancellationToken.None);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			// The job's record couldn't be saved, so it isn't canceled
			this.OutboxMessage = new ErrorInfo(DemoStrings.OutboxUnavailableTitle, exception.Message);
		}

		row.Show(await row.Job.GetStatusAsync(CancellationToken.None));
	}

	/// <summary>
	/// Tries the printer of an outbox job now, without waiting for its next attempt.
	/// </summary>
	/// <param name="row">The job.</param>
	/// <returns>A task that completes once the printer's jobs have been told.</returns>
	[RelayCommand]
	private Task RetryOutboxJobAsync(OutboxJobRow? row)
	{
		return row is null || this.outbox is null ? Task.CompletedTask : this.outbox.RetryNowAsync(row.Job.PrinterId, CancellationToken.None);
	}

	/// <summary>
	/// Lists jobs printed in this session, newest first, following them while the page is open.
	/// </summary>
	/// <param name="jobs">The jobs, newest first.</param>
	private void AddSessionJobs(IReadOnlyList<SessionJob> jobs)
	{
		// The oldest first, each going to the top
		for (int index = jobs.Count - 1; index >= 0; index--)
		{
			JobEntryViewModel entry = JobEntryViewModel.FromSession(jobs[index]);

			this.Entries.Insert(0, entry);

			if (this.IsActive)
			{
				entry.Follow(this.ActiveToken);
			}
		}

		this.SelectedEntry ??= this.Entries.FirstOrDefault();
	}

	/// <summary>
	/// Lists the jobs remembered from the run before, after any already listed, to be looked up again.
	/// </summary>
	/// <param name="remembered">The jobs, newest first.</param>
	private void AddRememberedJobs(IReadOnlyList<RememberedJob> remembered)
	{
		foreach (RememberedJob job in remembered.Take(JobsPageViewModel.MaxRememberedJobs))
		{
			if (!this.Entries.Any(entry => entry.PrinterId == job.PrinterId && entry.JobId == job.JobId))
			{
				this.Entries.Add(JobEntryViewModel.FromRemembered(job));
			}
		}

		this.SelectedEntry ??= this.Entries.FirstOrDefault();
	}

	/// <summary>
	/// Saves the newest jobs to remember between runs: their IDs and what they were, never the documents.
	/// </summary>
	/// <returns>A task that completes once they are saved, or the save has failed, which is logged.</returns>
	private Task SaveRememberedAsync()
	{
		List<RememberedJob> jobs = this.Entries.Take(JobsPageViewModel.MaxRememberedJobs).Select(entry => entry.ToRemembered()).ToList();

		return this.settings.SaveAsync(this.settings.Current with { RecentJobs = jobs }, CancellationToken.None);
	}

	/// <summary>
	/// Says whether any jobs are listed when the list changes.
	/// </summary>
	/// <param name="sender">The list.</param>
	/// <param name="e">What changed.</param>
	private void OnEntriesChanged(object? sender, NotifyCollectionChangedEventArgs e)
	{
		this.OnPropertyChanged(nameof(this.HasEntries));
	}

	/// <summary>
	/// Cancels looking the jobs up again, if that is still going on.
	/// </summary>
	private void CancelReconnect()
	{
		CancellationTokenSource? cancellation = this.reconnectCancellation;

		this.reconnectCancellation = null;

		if (cancellation != null)
		{
			cancellation.Cancel();
			cancellation.Dispose();
		}
	}
}
