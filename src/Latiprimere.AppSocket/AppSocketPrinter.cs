using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Latiprimere.AppSocket.Resources;

namespace Latiprimere.AppSocket;

/// <summary>
/// A printer reached over AppSocket (ADR 0073).
/// </summary>
/// <remarks>
/// <para>
/// It takes raw data only (D3), and applies only the job's name (D4). Its jobs are sent one at a time, each over its
/// own connection, as many such printers take only one connection, and two jobs sent together would print as one
/// garbled job (D5). It remembers the jobs this print system sent it, the last
/// <see cref="MaxFinishedJobs"/> finished ones and every one not yet finished, in memory (D6).
/// </para>
/// <para>
/// Its status comes from opening a connection and closing it again, unless that is turned off (D7).
/// </para>
/// </remarks>
[SuppressMessage("Design", "CA1001:Types that own disposable fields should be disposable", Justification = "IPrinter isn't disposable, and the semaphore's wait handle is never asked for, so it holds nothing that needs releasing.")]
internal sealed class AppSocketPrinter : IPrinter
{
	/// <summary>How many finished jobs are remembered for each printer.</summary>
	internal const int MaxFinishedJobs = 100;

	private readonly AppSocketContext context;                              // Settings shared with the print system
	private readonly AppSocketTransport transport;                          // Sends jobs and checks the printer
	private readonly SemaphoreSlim connectionGate = new SemaphoreSlim(1, 1); // One job's connection at a time
	private readonly Lock jobsGate = new Lock();                            // Guards the two lists below
	private readonly List<AppSocketPrintJob> unfinishedJobs = new List<AppSocketPrintJob>(); // Waiting or sending
	private readonly LinkedList<AppSocketPrintJob> finishedJobs = new LinkedList<AppSocketPrintJob>(); // Newest first
	private int sendingCount;                                               // Jobs being sent now: 0 or 1

	/// <summary>
	/// Initialises a new instance of the <see cref="AppSocketPrinter"/> class.
	/// </summary>
	/// <param name="address">The printer's address.</param>
	/// <param name="info">How the printer is shown.</param>
	/// <param name="context">The settings shared with the print system.</param>
	/// <param name="transport">Sends jobs and checks the printer.</param>
	public AppSocketPrinter(AppSocketAddress address, PrinterInfo info, AppSocketContext context, AppSocketTransport transport)
	{
		ArgumentNullException.ThrowIfNull(address);
		ArgumentNullException.ThrowIfNull(info);
		ArgumentNullException.ThrowIfNull(context);
		ArgumentNullException.ThrowIfNull(transport);

		this.Address = address;
		this.Info = info;
		this.context = context;
		this.transport = transport;
	}

	/// <summary>Gets the printer's address.</summary>
	public AppSocketAddress Address { get; }

	/// <inheritdoc/>
	public PrinterInfo Info { get; }

	/// <inheritdoc/>
	/// <remarks>Only the job's name, which is used in its description and in logs, as there is nowhere to send it.</remarks>
	public PrintOptionKinds AppliedOptions
	{
		get
		{
			return PrintOptionKinds.JobName;
		}
	}

	/// <summary>
	/// Gets a value indicating whether the printer has jobs waiting or being sent, so it should be kept while the print
	/// system forgets printers it was asked about.
	/// </summary>
	internal bool HasUnfinishedJobs
	{
		get
		{
			lock (this.jobsGate)
			{
				return this.unfinishedJobs.Count > 0;
			}
		}
	}

	/// <inheritdoc/>
	/// <remarks>
	/// The job is sent before this returns: it waits while another job from this print system is sent to the printer,
	/// then connects, sends the content and closes the connection. Its status is then
	/// <see cref="PrintJobState.Completed"/>, meaning sent, as the printer says nothing more.
	/// </remarks>
	/// <exception cref="NotSupportedException">The content isn't raw data.</exception>
	/// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled, or the job was
	/// canceled with <see cref="IPrintJob.CancelAsync"/> while it waited or was sent.</exception>
	public async Task<IPrintJob> SubmitAsync(PrintContent content, PrintOptions options, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(content);
		ArgumentNullException.ThrowIfNull(options);
		this.context.ThrowIfDisposed();

		if (content.Format != DocumentFormat.Raw)
		{
			throw new NotSupportedException(ExceptionMessages.FormatContentNotSupported(this.Info.Id, content.Format));
		}

		long jobNumber = this.context.NextJobNumber();
		string jobId = jobNumber.ToString(CultureInfo.InvariantCulture);
		AppSocketPrintJob job = new AppSocketPrintJob(jobId, this.Info.Id, options.JobName, jobNumber, this.context.TimeProvider);

		lock (this.jobsGate)
		{
			this.unfinishedJobs.Add(job);
		}

		using CancellationTokenSource stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, job.Cancellation, this.context.Stopping);

		try
		{
			await this.WaitForConnectionAsync(job, stop.Token, cancellationToken).ConfigureAwait(false);

			try
			{
				await this.SendAsync(job, content, stop.Token, cancellationToken).ConfigureAwait(false);
			}
			finally
			{
				Interlocked.Decrement(ref this.sendingCount);
				this.connectionGate.Release();
			}
		}
		finally
		{
			this.Finish(job);
		}

		return job;
	}

	/// <inheritdoc/>
	/// <remarks>
	/// Every document must be raw data. They go one after another on one connection, as one job (ADR 0087).
	/// </remarks>
	public async Task<IPrintJob> SubmitAsync(IReadOnlyList<PrintContent> documents, PrintOptions options, CancellationToken cancellationToken)
	{
		DocumentListChecks.Check(documents, nameof(documents));
		ArgumentNullException.ThrowIfNull(options);

		if (documents.FirstOrDefault(document => document.Format != DocumentFormat.Raw) is { } other)
		{
			throw new NotSupportedException(ExceptionMessages.FormatContentNotSupported(this.Info.Id, other.Format));
		}

		ConcatenatedStream joined = new ConcatenatedStream(documents.Select(document => document.Content).ToList());

		await using (joined.ConfigureAwait(false))
		{
			return await this.SubmitAsync(PrintContent.FromRaw(joined), options, cancellationToken).ConfigureAwait(false);
		}
	}

	/// <inheritdoc/>
	public Task<IPrintJob?> GetJobAsync(string jobId, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(jobId);

		lock (this.jobsGate)
		{
			IPrintJob? job = this.unfinishedJobs.Find(candidate => candidate.Id == jobId)
							?? this.finishedJobs.FirstOrDefault(candidate => candidate.Id == jobId);

			return Task.FromResult(job);
		}
	}

	/// <inheritdoc/>
	/// <remarks>
	/// Only jobs this print system sent the printer, and still remembers, can be listed: the printer keeps no queue.
	/// They are all the user's own, so <see cref="PrintJobQuery.OnlyOwnJobs"/> changes nothing.
	/// </remarks>
	public Task<IReadOnlyList<PrintJobInfo>> GetJobsAsync(PrintJobQuery? query = null, CancellationToken cancellationToken = default)
	{
		query ??= PrintJobQuery.Default;
		string userName = Environment.UserName;
		List<PrintJobInfo> jobs = new List<PrintJobInfo>();

		lock (this.jobsGate)
		{
			// Unfinished in the order they'll be sent, then finished newest first
			foreach (AppSocketPrintJob job in this.unfinishedJobs.OrderBy(job => job.Sequence).Take(query.Limit))
			{
				jobs.Add(job.ToInfo(userName));
			}

			if (query.IncludeFinished)
			{
				foreach (AppSocketPrintJob job in this.finishedJobs.Take(query.Limit - jobs.Count))
				{
					jobs.Add(job.ToInfo(userName));
				}
			}
		}

		return Task.FromResult<IReadOnlyList<PrintJobInfo>>(jobs);
	}

	/// <inheritdoc/>
	/// <remarks>The protocol says nothing of the printer, so its capabilities list only raw data. It has no queue, so
	/// nothing to hold, order or restart (ADR 0077).</remarks>
	public Task<PrinterCapabilities> GetCapabilitiesAsync(CancellationToken cancellationToken = default)
	{
		PrinterCapabilities capabilities = new PrinterCapabilities
		{
			DocumentFormats           = [DocumentFormat.Raw],
			SupportsHoldingJobs       = false,
			SupportsJobPriority       = false,
			SupportsRestartingJobs    = false,
			SupportsMultipleDocuments = true
		};

		return Task.FromResult(capabilities);
	}

	/// <inheritdoc/>
	/// <remarks>
	/// While this print system sends the printer a job, or is about to, it is <see cref="PrinterState.Processing"/>.
	/// Otherwise a connection is opened and closed again without sending anything, while jobs wait, so the check
	/// never takes the printer's one connection from a job: a printer that answers is <see cref="PrinterState.Idle"/>;
	/// one that refuses is <see cref="PrinterState.Unknown"/>, saying so, as it may be busy with another computer's
	/// job; and one that can't be reached gives <see cref="PrintException"/>. With
	/// <see cref="AppSocketOptions.CheckConnectionForStatus"/> off, it is <see cref="PrinterState.Unknown"/>.
	/// </remarks>
	public async Task<PrinterStatus> GetStatusAsync(CancellationToken cancellationToken = default)
	{
		this.context.ThrowIfDisposed();

		if (Volatile.Read(ref this.sendingCount) > 0)
		{
			return this.CreateStatus(PrinterState.Processing, ExceptionMessages.JobSending);
		}

		if (!this.context.CheckConnectionForStatus)
		{
			return this.CreateStatus(PrinterState.Unknown, ExceptionMessages.StatusNotChecked);
		}

		// The check takes the connection a job would, so it is made only while no job holds it, and a job submitted
		// meanwhile waits for it rather than being refused by a printer that takes one connection at a time
		if (!await this.connectionGate.WaitAsync(0, cancellationToken).ConfigureAwait(false))
		{
			return this.CreateStatus(PrinterState.Processing, ExceptionMessages.JobSending);
		}

		bool answered;

		try
		{
			answered = await this.transport.ProbeAsync(this.Address, cancellationToken).ConfigureAwait(false);
		}
		finally
		{
			this.connectionGate.Release();
		}

		return answered
			? this.CreateStatus(PrinterState.Idle, message: null)
			: this.CreateStatus(PrinterState.Unknown, ExceptionMessages.FormatStatusRefused(this.Address.DisplayName, this.Address.Port));
	}

	/// <summary>
	/// Makes the printer's status.
	/// </summary>
	/// <param name="state">Its state.</param>
	/// <param name="message">Why, or <see langword="null"/>.</param>
	/// <returns>The status.</returns>
	private PrinterStatus CreateStatus(PrinterState state, string? message)
	{
		return new PrinterStatus
		{
			PrinterId    = this.Info.Id,
			State        = state,
			StateMessage = message,
			Timestamp    = this.context.TimeProvider.GetUtcNow()
		};
	}

	/// <summary>
	/// Waits for the printer's connection, while another job is sent to it.
	/// </summary>
	/// <param name="job">The job.</param>
	/// <param name="stop">Cancelled when the caller, the job or the print system stops it.</param>
	/// <param name="cancellationToken">The caller's token.</param>
	/// <returns>A task that completes once the job may connect.</returns>
	/// <exception cref="OperationCanceledException">The job was stopped while it waited.</exception>
	/// <exception cref="ObjectDisposedException">The print system was disposed while it waited.</exception>
	private async Task WaitForConnectionAsync(AppSocketPrintJob job, CancellationToken stop, CancellationToken cancellationToken)
	{
		try
		{
			await this.connectionGate.WaitAsync(stop).ConfigureAwait(false);
		}
		catch (OperationCanceledException)
		{
			job.MarkCanceled(ExceptionMessages.JobCanceledBeforeSending);
			this.ThrowStopped(job, cancellationToken);

			throw;
		}

		Interlocked.Increment(ref this.sendingCount);
		job.MarkSending();
	}

	/// <summary>
	/// Sends the job, and records how that ended.
	/// </summary>
	/// <param name="job">The job.</param>
	/// <param name="content">Its content.</param>
	/// <param name="stop">Cancelled when the caller, the job or the print system stops it.</param>
	/// <param name="cancellationToken">The caller's token.</param>
	/// <returns>A task that completes once the job is sent.</returns>
	private async Task SendAsync(AppSocketPrintJob job, PrintContent content, CancellationToken stop, CancellationToken cancellationToken)
	{
		try
		{
			AppSocketSendResult result = await this.transport.SendAsync(this.Address, content.Content, stop).ConfigureAwait(false);

			job.MarkSent();
			AppSocketLog.JobSent(this.context.Logger, job.Id, this.Info.Id, result.BytesSent, result.ClosedByPrinter);
		}
		catch (OperationCanceledException) when (stop.IsCancellationRequested)
		{
			job.MarkCanceled(ExceptionMessages.JobCanceledWhileSending);
			this.ThrowStopped(job, cancellationToken);

			throw;
		}
		catch (Exception exception)
		{
			job.MarkAborted(exception.Message);
			AppSocketLog.JobFailed(this.context.Logger, job.Id, this.Info.Id, exception);

			throw;
		}
	}

	/// <summary>
	/// Throws what a stopped job's submission ends with: the caller's cancellation as it is, the job's own as an
	/// <see cref="OperationCanceledException"/> naming it, and the print system's disposal as
	/// <see cref="ObjectDisposedException"/>.
	/// </summary>
	/// <param name="job">The job.</param>
	/// <param name="cancellationToken">The caller's token.</param>
	private void ThrowStopped(AppSocketPrintJob job, CancellationToken cancellationToken)
	{
		cancellationToken.ThrowIfCancellationRequested();

		if (job.Cancellation.IsCancellationRequested)
		{
			throw new OperationCanceledException(ExceptionMessages.FormatJobCanceled(job.Id, this.Info.Id), job.Cancellation);
		}

		this.context.ThrowIfDisposed();
	}

	/// <summary>
	/// Moves a finished job to the finished list, forgetting the oldest past <see cref="MaxFinishedJobs"/>.
	/// </summary>
	/// <param name="job">The job.</param>
	private void Finish(AppSocketPrintJob job)
	{
		// A job that ended other than as recorded, such as by its content stream failing, still needs a final state
		if (!job.IsFinished)
		{
			job.MarkAborted(job.GetStatus().StateMessage ?? string.Empty);
		}

		lock (this.jobsGate)
		{
			this.unfinishedJobs.Remove(job);
			this.finishedJobs.AddFirst(job);

			while (this.finishedJobs.Count > AppSocketPrinter.MaxFinishedJobs)
			{
				this.finishedJobs.RemoveLast();
			}
		}
	}
}
