using System.Collections.Concurrent;
using System.Diagnostics;
using Latiprimere.Outbox.Resources;
using Latiprimere.Outbox.Storage;
using Microsoft.Extensions.Logging;

namespace Latiprimere.Outbox.Sending;

/// <summary>
/// Sends the outbox's jobs: one at a time for each printer, in the order they were queued, retrying while nothing
/// reached the printer, until each is sent, fails or expires (ADR 0088).
/// </summary>
/// <remarks>
/// <para>
/// Each printer with jobs waiting has a loop of its own, so a printer that is off holds up only its own jobs. A job is
/// saved as <see cref="OutboxRecordState.Sending"/> before anything is sent, so one found so after a crash may have
/// printed, and is left <see cref="OutboxRecordState.Unknown"/> rather than risked twice.
/// </para>
/// <para>
/// Every change of state is made under one gate, so the loops, cancelling and adding never write a job at once; the
/// sending itself is outside it. The jobs are also kept in memory, read without the gate.
/// </para>
/// </remarks>
internal sealed class OutboxSender : IAsyncDisposable
{
	private const int New = 0;                                           // Not yet started
	private const int Started = 1;                                       // Sending
	private const int Stopped = 2;                                       // Stopped, for good

	private readonly OutboxStore store;                                  // The outbox's folder
	private readonly IPrinterCatalog catalog;                            // Where printers are looked up
	private readonly OutboxSenderSettings settings;                      // How jobs are retried and kept
	private readonly ILogger logger;                                     // Where to log
	private readonly TimeProvider timeProvider;                          // The clock
	private readonly Func<double> random;                                // The waits' jitter
	private readonly SemaphoreSlim gate = new SemaphoreSlim(1, 1);       // Held for each change of state
	private readonly ConcurrentDictionary<string, OutboxJobRecord> records = new ConcurrentDictionary<string, OutboxJobRecord>(StringComparer.Ordinal);
	private readonly Dictionary<string, PrinterQueue> queues = new Dictionary<string, PrinterQueue>(StringComparer.Ordinal); // Under the gate
	private readonly CancellationTokenSource stopping = new CancellationTokenSource();   // Ends the waits
	private readonly CancellationTokenSource abandoning = new CancellationTokenSource(); // Ends the sending
	private DateTimeOffset lastPurge;                                    // When finished jobs were last deleted, under the gate
	private int phase;                                                   // New, Started or Stopped
	private bool isLoaded;                                               // Whether the folder's jobs are loaded, under the gate

	/// <summary>
	/// Initialises a new instance of the <see cref="OutboxSender"/> class.
	/// </summary>
	/// <param name="store">The outbox's folder, open.</param>
	/// <param name="catalog">Where the printers are looked up, at each attempt.</param>
	/// <param name="settings">How jobs are retried and kept.</param>
	/// <param name="logger">Where to log.</param>
	/// <param name="timeProvider">The clock.</param>
	/// <param name="random">Gives numbers from 0 up to 1, for the waits' jitter.</param>
	public OutboxSender(OutboxStore store, IPrinterCatalog catalog, OutboxSenderSettings settings, ILogger logger, TimeProvider timeProvider, Func<double> random)
	{
		ArgumentNullException.ThrowIfNull(store);
		ArgumentNullException.ThrowIfNull(catalog);
		ArgumentNullException.ThrowIfNull(settings);
		ArgumentNullException.ThrowIfNull(logger);
		ArgumentNullException.ThrowIfNull(timeProvider);
		ArgumentNullException.ThrowIfNull(random);

		this.store = store;
		this.catalog = catalog;
		this.settings = settings;
		this.logger = logger;
		this.timeProvider = timeProvider;
		this.random = random;
	}

	/// <summary>
	/// Raised once a job has changed and its new state is on disk, or couldn't be written, in the order the changes
	/// were made. Raised under the sender's gate, so handlers must be quick, mustn't throw and mustn't call back.
	/// </summary>
	public event Action<OutboxJobRecord>? JobChanged;

	/// <summary>
	/// Loads the folder's jobs, once, sending nothing: marks those interrupted while sending, and deletes old finished
	/// ones. The folder's lock is held, so no other outbox is sending them.
	/// </summary>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>A task that completes once loaded.</returns>
	public async Task LoadAsync(CancellationToken cancellationToken)
	{
		this.ThrowIfStopped();
		await this.gate.WaitAsync(cancellationToken).ConfigureAwait(false);

		try
		{
			this.Publish(await this.LoadLockedAsync().ConfigureAwait(false));
		}
		finally
		{
			this.gate.Release();
		}
	}

	/// <summary>
	/// Starts sending: loads the jobs, if they aren't yet, and starts each printer's waiting jobs.
	/// </summary>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>A task that completes once started.</returns>
	/// <exception cref="InvalidOperationException">It was started before.</exception>
	public async Task StartAsync(CancellationToken cancellationToken)
	{
		if (Interlocked.CompareExchange(ref this.phase, OutboxSender.Started, OutboxSender.New) != OutboxSender.New)
		{
			throw new InvalidOperationException(ExceptionMessages.SenderAlreadyStarted);
		}

		await this.gate.WaitAsync(cancellationToken).ConfigureAwait(false);

		try
		{
			List<OutboxJobRecord> changed = await this.LoadLockedAsync().ConfigureAwait(false);

			foreach (string printerId in this.records.Values.Where(record => record.State == OutboxRecordState.Waiting).Select(record => record.PrinterId).Distinct(StringComparer.Ordinal))
			{
				this.EnsureQueueLocked(printerId);
			}

			this.Publish(changed);
		}
		finally
		{
			this.gate.Release();
		}
	}

	/// <summary>
	/// Stops sending. A job being sent is let finish, unless the token is cancelled first: then it is left
	/// <see cref="OutboxRecordState.Unknown"/>, or <see cref="OutboxRecordState.Waiting"/> if nothing was sent yet.
	/// </summary>
	/// <param name="cancellationToken">A token to stop waiting for jobs being sent.</param>
	/// <returns>A task that completes once stopped.</returns>
	public async Task StopAsync(CancellationToken cancellationToken)
	{
		int previous = Interlocked.Exchange(ref this.phase, OutboxSender.Stopped);

		if (previous == OutboxSender.Stopped)
		{
			return;
		}

		if (previous == OutboxSender.Started)
		{
			await this.WaitForSendingAsync(cancellationToken).ConfigureAwait(false);
		}

		// Out of the count of jobs in the outbox, which another outbox on the folder counts in again
		await this.gate.WaitAsync(CancellationToken.None).ConfigureAwait(false);

		try
		{
			foreach (OutboxJobRecord record in this.records.Values)
			{
				OutboxTelemetry.RecordUnloaded(record);
			}
		}
		finally
		{
			this.gate.Release();
		}
	}

	/// <summary>
	/// Ends the waits and waits for the jobs being sent, abandoning them if the token is cancelled first.
	/// </summary>
	/// <param name="cancellationToken">A token to stop waiting for jobs being sent.</param>
	/// <returns>A task that completes once every printer's loop has ended.</returns>
	private async Task WaitForSendingAsync(CancellationToken cancellationToken)
	{
		await this.stopping.CancelAsync().ConfigureAwait(false);

		Task[] running;
		await this.gate.WaitAsync(CancellationToken.None).ConfigureAwait(false);

		try
		{
			running = this.queues.Values.Select(queue => queue.Running).ToArray();
		}
		finally
		{
			this.gate.Release();
		}

		Task all = Task.WhenAll(running);

		try
		{
			await all.WaitAsync(cancellationToken).ConfigureAwait(false);
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
			await this.abandoning.CancelAsync().ConfigureAwait(false);
			await all.ConfigureAwait(false);
		}
	}

	/// <summary>
	/// Adds a job, on disk, then sends it at once if its printer has nothing waiting before it.
	/// </summary>
	/// <param name="printerId">The printer it is for.</param>
	/// <param name="documents">Its documents.</param>
	/// <param name="options">How to print it.</param>
	/// <param name="reference">What it is known by where it came from, or <see langword="null"/>.</param>
	/// <param name="cancellationToken">A token to stop adding it.</param>
	/// <returns>The job.</returns>
	/// <exception cref="InvalidOperationException">The sender has been stopped.</exception>
	public async Task<OutboxJobRecord> EnqueueAsync(string printerId, IReadOnlyList<PrintContent> documents, PrintOptions options, string? reference, CancellationToken cancellationToken)
	{
		this.ThrowIfStopped();

		OutboxJobRecord record = await this.store.AddAsync(printerId, documents, options, reference, cancellationToken).ConfigureAwait(false);

		// On disk now, so it is kept whatever the token says; one added while starting may be loaded already
		await this.gate.WaitAsync(CancellationToken.None).ConfigureAwait(false);

		try
		{
			if (this.records.TryAdd(record.Id, record))
			{
				OutboxTelemetry.RecordChange(null, record);

				if (Volatile.Read(ref this.phase) == OutboxSender.Started)
				{
					this.EnsureQueueLocked(printerId).Wake();
				}

				this.Publish([record]);
			}
		}
		finally
		{
			this.gate.Release();
		}

		return record;
	}

	/// <summary>
	/// Gets a job.
	/// </summary>
	/// <param name="id">The job's identifier.</param>
	/// <returns>The job as it is now, or <see langword="null"/> if there is none.</returns>
	public OutboxJobRecord? GetJob(string id)
	{
		ArgumentNullException.ThrowIfNull(id);

		return this.records.TryGetValue(id, out OutboxJobRecord? record) ? record : null;
	}

	/// <summary>
	/// Gets every job, in the order queued.
	/// </summary>
	/// <returns>The jobs as they are now.</returns>
	public IReadOnlyList<OutboxJobRecord> GetJobs()
	{
		return this.records.Values.OrderBy(record => record.Sequence).ToList();
	}

	/// <summary>
	/// Cancels a job that is waiting, or whose fate after a restart is unknown.
	/// </summary>
	/// <param name="id">The job's identifier.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>Whether it was cancelled: not if it is being sent, has finished or isn't there.</returns>
	public async Task<bool> CancelAsync(string id, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(id);

		OutboxJobRecord? cancelled = await this.ChangeAsync
		(
			id,
			current => current.State is OutboxRecordState.Waiting or OutboxRecordState.Unknown
						? current with { State = OutboxRecordState.Canceled, NextAttemptAt = null, FinishedAt = this.timeProvider.GetUtcNow() }
						: null,
			mustSave: true,
			cancellationToken
		).ConfigureAwait(false);

		return cancelled is not null;
	}

	/// <summary>
	/// Tries a printer's waiting jobs at once, without waiting for their next attempt.
	/// </summary>
	/// <param name="printerId">The printer.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>A task that completes once the printer has been told.</returns>
	public async Task RetryNowAsync(string printerId, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(printerId);

		await this.gate.WaitAsync(cancellationToken).ConfigureAwait(false);

		try
		{
			if (this.queues.TryGetValue(printerId, out PrinterQueue? queue))
			{
				queue.RetryNow();
			}
		}
		finally
		{
			this.gate.Release();
		}
	}

	/// <inheritdoc/>
	public async ValueTask DisposeAsync()
	{
		await this.StopAsync(CancellationToken.None).ConfigureAwait(false);
		this.stopping.Dispose();
		this.abandoning.Dispose();
		this.gate.Dispose();
	}

	/// <summary>
	/// Loads the folder's jobs, unless they are: counts them in, recovers those interrupted while sending, and deletes
	/// old finished ones. A job added before is kept as it is. Under the gate.
	/// </summary>
	/// <returns>The jobs recovered, to publish.</returns>
	private async Task<List<OutboxJobRecord>> LoadLockedAsync()
	{
		List<OutboxJobRecord> changed = [];

		if (this.isLoaded)
		{
			return changed;
		}

		foreach (OutboxJobRecord record in this.store.Load())
		{
			if (this.records.TryAdd(record.Id, record))
			{
				OutboxTelemetry.RecordLoaded(record);
			}
		}

		foreach (OutboxJobRecord interrupted in this.records.Values.Where(record => record.State == OutboxRecordState.Sending).ToList())
		{
			changed.Add(await this.SaveLockedAsync(this.Recover(interrupted), mustSave: false).ConfigureAwait(false));
		}

		this.PurgeLocked(force: true);
		this.isLoaded = true;

		return changed;
	}

	/// <summary>
	/// Starts a printer's loop if it has none. Called under the gate.
	/// </summary>
	/// <param name="printerId">The printer.</param>
	/// <returns>Its queue.</returns>
	private PrinterQueue EnsureQueueLocked(string printerId)
	{
		if (!this.queues.TryGetValue(printerId, out PrinterQueue? queue))
		{
			queue = new PrinterQueue(printerId);
			this.queues.Add(printerId, queue);
			queue.Running = Task.Run(() => this.RunAsync(queue));
		}

		return queue;
	}

	/// <summary>
	/// A printer's loop: sends its oldest waiting job, waits for its next attempt, and so on, until it has none.
	/// </summary>
	/// <param name="queue">The printer's queue.</param>
	/// <returns>A task that completes once it has no jobs waiting, or the sender stops.</returns>
	private async Task RunAsync(PrinterQueue queue)
	{
		while (true)
		{
			queue.Reset();

			try
			{
				OutboxJobRecord? job = await this.TakeNextAsync(queue).ConfigureAwait(false);

				if (job is null)
				{
					return;
				}

				DateTimeOffset now = this.timeProvider.GetUtcNow();
				DateTimeOffset deadline = job.QueuedAt + this.settings.RetryFor;

				if (now > deadline)
				{
					await this.ExpireAsync(job, now).ConfigureAwait(false);
				}
				else if (!queue.TakeRetryNow() && job.NextAttemptAt is DateTimeOffset next && next > now)
				{
					await this.WaitAsync(queue, next - now).ConfigureAwait(false);
				}
				else
				{
					await this.AttemptAsync(job).ConfigureAwait(false);
				}
			}
			catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
			{
				// The folder can't be written, so nothing is sent; trying later may find it mended
				OutboxLog.PrinterQueueFailed(this.logger, queue.PrinterId, this.settings.FirstWait, exception);
				await this.WaitAsync(queue, this.settings.FirstWait).ConfigureAwait(false);
			}
		}
	}

	/// <summary>
	/// Finds a printer's oldest waiting job, or ends its loop if it has none or the sender is stopping.
	/// </summary>
	/// <param name="queue">The printer's queue.</param>
	/// <returns>The job, or <see langword="null"/> for the loop to end.</returns>
	private async Task<OutboxJobRecord?> TakeNextAsync(PrinterQueue queue)
	{
		await this.gate.WaitAsync(CancellationToken.None).ConfigureAwait(false);

		try
		{
			OutboxJobRecord? job = this.stopping.IsCancellationRequested
				? null
				: this.records.Values
					.Where(record => record.State == OutboxRecordState.Waiting && string.Equals(record.PrinterId, queue.PrinterId, StringComparison.Ordinal))
					.MinBy(record => record.Sequence);

			if (job is null)
			{
				this.queues.Remove(queue.PrinterId);
			}

			return job;
		}
		finally
		{
			this.gate.Release();
		}
	}

	/// <summary>
	/// Waits until a time passes, the printer's loop is woken, or the sender stops.
	/// </summary>
	/// <param name="queue">The printer's queue.</param>
	/// <param name="delay">How long.</param>
	/// <returns>A task that completes when any of them happens.</returns>
	private async Task WaitAsync(PrinterQueue queue, TimeSpan delay)
	{
		using CancellationTokenSource waiting = CancellationTokenSource.CreateLinkedTokenSource(this.stopping.Token);
		Task delayed = Task.Delay(delay, this.timeProvider, waiting.Token);

		await Task.WhenAny(queue.Signalled, delayed).ConfigureAwait(false);
		await waiting.CancelAsync().ConfigureAwait(false);
	}

	/// <summary>
	/// Sends a job once: marks it sending, on disk, looks its printer up and submits it, then records how it went.
	/// </summary>
	/// <param name="job">The job.</param>
	/// <returns>A task that completes once the attempt is recorded.</returns>
	private async Task AttemptAsync(OutboxJobRecord job)
	{
		DateTimeOffset started = this.timeProvider.GetUtcNow();
		OutboxJobRecord? sending = await this.ChangeAsync
		(
			job.Id,
			current => current.State == OutboxRecordState.Waiting && !this.stopping.IsCancellationRequested
						? current with { State = OutboxRecordState.Sending, Attempts = current.Attempts + 1, LastAttemptAt = started, NextAttemptAt = null }
						: null,
			mustSave: true,
			CancellationToken.None
		).ConfigureAwait(false);

		if (sending is null)
		{
			return;
		}

		bool submitting = false;
		List<PrintContent> documents = [];
		OutboxJobRecord result;
		string outcome;
		Exception? failure = null;
		using Activity? activity = OutboxTelemetry.StartSend(sending);

		try
		{
			IPrinter printer = await this.catalog.GetPrinterAsync(sending.PrinterId, this.abandoning.Token).ConfigureAwait(false);

			for (int index = 0; index < sending.Documents.Count; index++)
			{
				documents.Add(this.store.OpenDocument(sending, index));
			}

			submitting = true;
			IPrintJob printJob = await printer.SubmitAsync(documents, sending.Options, this.abandoning.Token).ConfigureAwait(false);
			result = sending with { State = OutboxRecordState.Sent, FinishedAt = this.timeProvider.GetUtcNow(), PrinterJobId = printJob.Id, Reason = null };
			outcome = "sent";
			OutboxLog.JobSent(this.logger, sending.Id, sending.PrinterId, printJob.Id, sending.Attempts);
		}
		catch (OperationCanceledException) when (this.abandoning.IsCancellationRequested)
		{
			// Stopped without waiting: once submitting, some of it may have reached the printer
			if (submitting)
			{
				result = sending with { State = OutboxRecordState.Unknown, Reason = ExceptionMessages.JobInterrupted };
				outcome = "interrupted";
				OutboxLog.JobInterrupted(this.logger, sending.Id, sending.PrinterId);
			}
			else
			{
				result = sending with { State = OutboxRecordState.Waiting, Reason = job.Reason };
				outcome = "abandoned";
			}
		}
		catch (Exception exception)
		{
			// Anything else, a print system's own timeout among them, is judged as a failure; none leaves it sending
			result = this.AfterFailure(sending, exception);
			failure = exception;
			outcome = result.State switch
			{
				OutboxRecordState.Waiting => "retried",
				OutboxRecordState.Expired => "expired",
				_                         => "failed"
			};
		}
		finally
		{
			foreach (PrintContent document in documents)
			{
				await document.Content.DisposeAsync().ConfigureAwait(false);
			}
		}

		OutboxTelemetry.RecordAttempt(activity, sending, outcome, failure);
		_ = await this.ChangeAsync(sending.Id, _ => result, mustSave: false, CancellationToken.None).ConfigureAwait(false);
	}

	/// <summary>
	/// Works out a job's state after an attempt that failed: waiting for its next attempt, expired, or failed.
	/// </summary>
	/// <param name="sending">The job, as it was being sent.</param>
	/// <param name="exception">What the attempt threw.</param>
	/// <returns>Its new state.</returns>
	private OutboxJobRecord AfterFailure(OutboxJobRecord sending, Exception exception)
	{
		DateTimeOffset now = this.timeProvider.GetUtcNow();
		DateTimeOffset deadline = sending.QueuedAt + this.settings.RetryFor;

		if (!OutboxRetries.IsWorthRetrying(exception, sending.PrinterId))
		{
			OutboxLog.JobFailed(this.logger, sending.Id, sending.PrinterId, sending.Attempts, exception);

			return sending with { State = OutboxRecordState.Failed, FinishedAt = now, Reason = exception.Message };
		}

		if (now >= deadline)
		{
			OutboxLog.JobExpired(this.logger, sending.Id, sending.PrinterId, sending.Attempts, this.settings.RetryFor);

			return sending with { State = OutboxRecordState.Expired, FinishedAt = now, Reason = exception.Message };
		}

		// The last wait ends at the deadline, so the job is tried right up to it
		DateTimeOffset next = now + OutboxRetries.GetWait(sending.Attempts, this.settings, this.random());

		if (next > deadline)
		{
			next = deadline;
		}

		OutboxLog.JobRetried(this.logger, sending.Id, sending.PrinterId, sending.Attempts, next, exception);

		return sending with { State = OutboxRecordState.Waiting, NextAttemptAt = next, Reason = exception.Message };
	}

	/// <summary>
	/// Expires a job whose retry time ran out before its next attempt, as when the outbox was stopped.
	/// </summary>
	/// <param name="job">The job.</param>
	/// <param name="now">The time.</param>
	/// <returns>A task that completes once it is recorded.</returns>
	private async Task ExpireAsync(OutboxJobRecord job, DateTimeOffset now)
	{
		OutboxJobRecord? expired = await this.ChangeAsync
		(
			job.Id,
			current => current.State == OutboxRecordState.Waiting
						? current with
						{
							State         = OutboxRecordState.Expired,
							NextAttemptAt = null,
							FinishedAt    = now,
							Reason        = current.Reason ?? ExceptionMessages.FormatJobNotSentInTime(this.settings.RetryFor)
						}
						: null,
			mustSave: false,
			CancellationToken.None
		).ConfigureAwait(false);

		if (expired is not null)
		{
			OutboxLog.JobExpired(this.logger, expired.Id, expired.PrinterId, expired.Attempts, this.settings.RetryFor);
		}
	}

	/// <summary>
	/// Works out an interrupted job's state after a restart.
	/// </summary>
	/// <param name="interrupted">The job, found sending.</param>
	/// <returns>Its new state.</returns>
	private OutboxJobRecord Recover(OutboxJobRecord interrupted)
	{
		if (this.settings.ResendUnknown)
		{
			OutboxLog.JobResent(this.logger, interrupted.Id, interrupted.PrinterId);

			return interrupted with { State = OutboxRecordState.Waiting, NextAttemptAt = null, Reason = ExceptionMessages.JobInterruptedResent };
		}

		OutboxLog.JobInterrupted(this.logger, interrupted.Id, interrupted.PrinterId);

		return interrupted with { State = OutboxRecordState.Unknown, Reason = ExceptionMessages.JobInterrupted };
	}

	/// <summary>
	/// Changes a job under the gate, saves it, and reports it.
	/// </summary>
	/// <param name="id">The job.</param>
	/// <param name="change">Gives its new state from its current one, or <see langword="null"/> for no change.</param>
	/// <param name="mustSave">Whether a failure to save is thrown, and the change not made, rather than logged.</param>
	/// <param name="cancellationToken">A token to stop waiting for the gate.</param>
	/// <returns>Its new state, or <see langword="null"/> if it wasn't changed or isn't there.</returns>
	private async Task<OutboxJobRecord?> ChangeAsync(string id, Func<OutboxJobRecord, OutboxJobRecord?> change, bool mustSave, CancellationToken cancellationToken)
	{
		OutboxJobRecord? changed;
		await this.gate.WaitAsync(cancellationToken).ConfigureAwait(false);

		try
		{
			changed = this.records.TryGetValue(id, out OutboxJobRecord? current) ? change(current) : null;

			if (changed is not null)
			{
				changed = await this.SaveLockedAsync(changed, mustSave).ConfigureAwait(false);

				if (this.queues.TryGetValue(changed.PrinterId, out PrinterQueue? queue))
				{
					queue.Wake();
				}

				this.Publish([changed]);
			}
		}
		finally
		{
			this.gate.Release();
		}

		return changed;
	}

	/// <summary>
	/// Saves a job's new state, deletes its documents once it is finished, and keeps it in memory. Called under the
	/// gate.
	/// </summary>
	/// <param name="record">The new state.</param>
	/// <param name="mustSave">Whether a failure to save is thrown, and the change not made, rather than logged.</param>
	/// <returns>The new state.</returns>
	private async Task<OutboxJobRecord> SaveLockedAsync(OutboxJobRecord record, bool mustSave)
	{
		try
		{
			await this.store.SaveAsync(record, CancellationToken.None).ConfigureAwait(false);
		}
		catch (Exception exception) when (!mustSave && exception is IOException or UnauthorizedAccessException)
		{
			// What happened has happened: kept in memory; after a restart the job is found as it was on disk
			OutboxLog.SaveFailed(this.logger, record.Id, record.State.ToString(), exception);
		}

		// Its documents go first, so a job seen finished has none left
		if (record.IsFinished)
		{
			this.store.DeleteDocuments(record);
		}

		OutboxTelemetry.RecordChange(this.records.TryGetValue(record.Id, out OutboxJobRecord? before) ? before : null, record);
		this.records[record.Id] = record;

		if (record.IsFinished)
		{
			this.PurgeLocked(force: false);
		}

		return record;
	}

	/// <summary>
	/// Deletes the jobs finished longer ago than the time kept, at most once in a while. Called under the gate.
	/// </summary>
	/// <param name="force">Whether to, however recently it was done.</param>
	private void PurgeLocked(bool force)
	{
		DateTimeOffset now = this.timeProvider.GetUtcNow();

		if (!force && now - this.lastPurge < this.settings.PurgeEvery)
		{
			return;
		}

		this.lastPurge = now;
		this.store.Purge(this.settings.KeepFinishedFor);

		DateTimeOffset before = now - this.settings.KeepFinishedFor;

		foreach (OutboxJobRecord old in this.records.Values.Where(record => record.IsFinished && record.FinishedAt <= before).ToList())
		{
			this.records.TryRemove(old.Id, out _);
		}
	}

	/// <summary>
	/// Reports jobs that changed. Called under the gate, so changes are reported in the order they were made.
	/// </summary>
	/// <param name="changed">The jobs, in their new states.</param>
	private void Publish(IEnumerable<OutboxJobRecord> changed)
	{
		Action<OutboxJobRecord>? handlers = this.JobChanged;

		if (handlers is null)
		{
			return;
		}

		foreach (OutboxJobRecord record in changed)
		{
			handlers(record);
		}
	}

	/// <summary>
	/// Throws if the sender has been stopped.
	/// </summary>
	/// <exception cref="InvalidOperationException">It has.</exception>
	private void ThrowIfStopped()
	{
		if (Volatile.Read(ref this.phase) == OutboxSender.Stopped)
		{
			throw new InvalidOperationException(ExceptionMessages.SenderStopped);
		}
	}
}
