using System.Globalization;
using Latiprimere.Windows.Mapping;
using Latiprimere.Windows.Spooler;

namespace Latiprimere.Windows;

/// <summary>
/// A job submitted to the Windows spooler.
/// </summary>
internal sealed class WindowsPrintJob : IPrintJob
{
	private readonly IWinSpool spool;              // The spooler the job was sent to
	private readonly string printerName;           // The spooler's name for the printer
	private readonly int jobNumber;                // The spooler's job ID
	private readonly TimeProvider timeProvider;    // Clock for status timestamps
	private readonly bool countsSides;             // Whether the spooler's pages are sides, as on Latiprimere's GDI path
	private int cancelMark;                        // Non-zero once Latiprimere cancelled the job: which cancel did
	private int lastCancelMark;                    // The mark the latest cancel took
	private KeptRead kept = new KeptRead(null, 0); // The status read while queued, whose counts stay if it was final (ADR 0084)

	/// <summary>
	/// Initialises a new instance of the <see cref="WindowsPrintJob"/> class.
	/// </summary>
	/// <param name="spool">The spooler the job was sent to.</param>
	/// <param name="printerName">The spooler's name for the printer.</param>
	/// <param name="printerId">The Latiprimere identifier of the printer.</param>
	/// <param name="jobNumber">The spooler's job ID.</param>
	/// <param name="timeProvider">The clock for status timestamps.</param>
	/// <param name="countsSides">Whether Latiprimere printed the job through its GDI path, so the spooler's pages
	/// are sides of paper; not for raw data, nor for a job found by its number.</param>
	public WindowsPrintJob(IWinSpool spool, string printerName, string printerId, int jobNumber, TimeProvider timeProvider, bool countsSides = false)
	{
		this.spool = spool;
		this.countsSides = countsSides;
		this.printerName = printerName;
		this.PrinterId = printerId;
		this.jobNumber = jobNumber;
		this.timeProvider = timeProvider;
	}

	/// <inheritdoc/>
	public string Id
	{
		get
		{
			return this.jobNumber.ToString(CultureInfo.InvariantCulture);
		}
	}

	/// <inheritdoc/>
	public string PrinterId { get; }

	/// <inheritdoc/>
	public async Task<PrintJobStatus> GetStatusAsync(CancellationToken cancellationToken = default)
	{
		// Spooler calls block, so run them off the caller's thread. A restart while this is answered makes the answer the
		// run before's
		int run = Volatile.Read(ref this.kept).Run;
		WindowsJobRecord? job = await Task.Run(() => this.spool.GetJob(this.printerName, this.jobNumber), cancellationToken)
										  .ConfigureAwait(false);

		PrintJobStatus status = WindowsJobStatusMapper.ToPrintJobStatus
		(
			job,
			this.Id,
			Volatile.Read(ref this.cancelMark) != 0,
			this.timeProvider.GetUtcNow(),
			this.countsSides
		);

		// The spooler removes a job once it prints, so the pages counted once it had printed stay with it. Pages counted
		// before then were part of the job's, and would undercount it, so it is then not known what it used
		if (job is not null)
		{
			this.KeepRead(status, run);

			return status;
		}

		return Volatile.Read(ref this.kept).Status is { IsTerminal: true } counted
			? status with { PagesCompleted = counted.PagesCompleted, ImpressionsCompleted = counted.ImpressionsCompleted }
			: status;
	}

	/// <inheritdoc/>
	public async Task<bool> CancelAsync(CancellationToken cancellationToken = default)
	{
		bool isDeleted = await Task.Run(() => this.spool.DeleteJob(this.printerName, this.jobNumber), cancellationToken)
								   .ConfigureAwait(false);

		// A job that has already left the queue has finished, so there is nothing to cancel
		if (isDeleted)
		{
			Interlocked.Exchange(ref this.cancelMark, Interlocked.Increment(ref this.lastCancelMark));
		}

		return isDeleted;
	}

	/// <inheritdoc/>
	/// <remarks>Pauses the job with the spooler, even one that is printing (ADR 0077).</remarks>
	public async Task<bool> HoldAsync(CancellationToken cancellationToken = default)
	{
		return await Task.Run
		(
			() => this.spool.GetJob(this.printerName, this.jobNumber) is { } job
				  && !WindowsPrintJob.IsFinished(job)
				  && this.spool.ControlJob(this.printerName, this.jobNumber, WindowsJobControl.Pause),
			cancellationToken
		).ConfigureAwait(false);
	}

	/// <inheritdoc/>
	/// <remarks>Resumes a paused job (ADR 0077).</remarks>
	public async Task<bool> ReleaseAsync(CancellationToken cancellationToken = default)
	{
		return await Task.Run
		(
			() => this.spool.GetJob(this.printerName, this.jobNumber) is { } job
				  && (job.Status & Interop.JobStatusFlags.Paused) != 0
				  && this.spool.ControlJob(this.printerName, this.jobNumber, WindowsJobControl.Resume),
			cancellationToken
		).ConfigureAwait(false);
	}

	/// <inheritdoc/>
	/// <remarks>Sends the spooler's restart command, for a job still in its queue (ADR 0077).</remarks>
	public async Task<bool> RestartAsync(CancellationToken cancellationToken = default)
	{
		// The cancel seen before asking, so one made while the restart is on its way isn't forgotten
		int cancelSeen = Volatile.Read(ref this.cancelMark);

		bool isRestarted = await Task.Run
		(
			() => this.spool.ControlJob(this.printerName, this.jobNumber, WindowsJobControl.Restart),
			cancellationToken
		).ConfigureAwait(false);

		// Printing again, so a job that then leaves the queue wasn't cancelled by the cancel before it, and the pages
		// of the run before aren't this run's
		if (isRestarted)
		{
			Interlocked.CompareExchange(ref this.cancelMark, 0, cancelSeen);
			this.StartNewRun();
		}

		return isRestarted;
	}

	/// <summary>
	/// Keeps a read of the job's status for its counts, unless the job has been restarted since it was asked, or it
	/// would replace one read once the job had finished with one read while it ran: two reads at once may be answered
	/// out of order, and a job doesn't go back from finished except by a restart (S-02 of the ADR 0084 audit).
	/// </summary>
	/// <param name="status">The status read.</param>
	/// <param name="run">The run the read was asked in, from <see cref="KeptRead.Run"/> before it was asked.</param>
	private void KeepRead(PrintJobStatus status, int run)
	{
		KeptRead kept = Volatile.Read(ref this.kept);

		while (kept.Run == run && (status.IsTerminal || kept.Status is not { IsTerminal: true }))
		{
			KeptRead found = Interlocked.CompareExchange(ref this.kept, new KeptRead(status, run), kept);

			if (ReferenceEquals(found, kept))
			{
				return;
			}

			kept = found;
		}
	}

	/// <summary>
	/// Starts a new run once the job is restarted, keeping no read, so neither the run before's counts nor a read asked
	/// in it are this run's.
	/// </summary>
	private void StartNewRun()
	{
		KeptRead kept = Volatile.Read(ref this.kept);

		while (Interlocked.CompareExchange(ref this.kept, new KeptRead(null, kept.Run + 1), kept) is var found && !ReferenceEquals(found, kept))
		{
			kept = found;
		}
	}

	/// <summary>
	/// A read of the job's status kept for its counts, with the run it was asked in.
	/// </summary>
	/// <param name="Status">The status, or <see langword="null"/> where none is kept.</param>
	/// <param name="Run">How many times the job had been restarted when it was asked.</param>
	private sealed record KeptRead(PrintJobStatus? Status, int Run);

	/// <inheritdoc/>
	/// <remarks>The spooler's priorities run from 1 to 99, so 100 is set as 99 (ADR 0077).</remarks>
	public async Task<bool> SetPriorityAsync(int priority, CancellationToken cancellationToken = default)
	{
		ArgumentOutOfRangeException.ThrowIfLessThan(priority, PrintOptions.MinimumPriority);
		ArgumentOutOfRangeException.ThrowIfGreaterThan(priority, PrintOptions.MaximumPriority);

		return await Task.Run
		(
			() => this.spool.GetJob(this.printerName, this.jobNumber) is { } job
				  && !WindowsPrintJob.IsFinished(job)
				  && (job.Status & Interop.JobStatusFlags.Printing) == 0
				  && this.spool.SetJobPriority(this.printerName, this.jobNumber, WindowsJobStart.ToSpoolerPriority(priority)),
			cancellationToken
		).ConfigureAwait(false);
	}

	/// <summary>
	/// Tells whether the spooler has finished with a job: printed, deleted or being deleted.
	/// </summary>
	/// <param name="job">The job.</param>
	/// <returns>Whether it has.</returns>
	private static bool IsFinished(WindowsJobRecord job)
	{
		const Interop.JobStatusFlags finished = Interop.JobStatusFlags.Printed
												| Interop.JobStatusFlags.Complete
												| Interop.JobStatusFlags.Deleted
												| Interop.JobStatusFlags.Deleting;

		return (job.Status & finished) != 0;
	}

	/// <inheritdoc/>
	/// <remarks>
	/// The spooler signals each change to the queue's jobs, so the status is read when one comes, and at least every
	/// 30 seconds, rather than every <paramref name="pollInterval"/> (ADR 0049). If the spooler can't signal, as for
	/// some print servers' queues, the status is read every <paramref name="pollInterval"/>.
	/// </remarks>
	public IAsyncEnumerable<PrintJobStatus> WatchStatusAsync(TimeSpan pollInterval, CancellationToken cancellationToken = default)
	{
		return WindowsStatusWatch.WatchAsync
		(
			() => this.spool.OpenChangeNotification(this.printerName, WindowsChanges.Jobs),
			this.GetStatusAsync,
			WindowsStatusWatch.HasChanged,
			status => status.IsTerminal,
			pollInterval,
			onFailure: null,
			cancellationToken
		);
	}
}
