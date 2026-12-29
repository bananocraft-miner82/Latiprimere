using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using Latiprimere.CloudPrinting.Proxy.Resources;
using Latiprimere.Ipp.Raw;
using Latiprimere.Outbox;

namespace Latiprimere.CloudPrinting.Proxy.Sharing;

/// <summary>
/// Follows one collected job: through the outbox until its printer has it, then on the printer until it ends. Nothing
/// of the office's network is in what it says; the log has that.
/// </summary>
internal sealed class JobFollower : IDisposable
{
	private static readonly TimeSpan JustSent = TimeSpan.FromMinutes(1);  // How long a job that is gone can only have printed

	private readonly OutboxJob job;                // The job, in the outbox
	private readonly ProxyServices services;       // What it works with
	private readonly Action changed;               // Called when it stands otherwise
	private readonly string name;                  // The printer's name in the cloud, to log
	private readonly Signal wake = new Signal();   // Set to look at the printer's job at once
	private volatile bool isCancelRequested;       // Whether it is to be cancelled
	private volatile bool isCancelKept;            // Whether the outbox knows that too
	private volatile JobReport report;             // How it stands

	/// <summary>
	/// Initialises a new instance of the <see cref="JobFollower"/> class.
	/// </summary>
	/// <param name="id">The job's number in the cloud.</param>
	/// <param name="name">The printer's name in the cloud.</param>
	/// <param name="job">The job, in the outbox.</param>
	/// <param name="services">What it works with.</param>
	/// <param name="changed">Called when it stands otherwise.</param>
	internal JobFollower(int id, string name, OutboxJob job, ProxyServices services, Action changed)
	{
		this.Id = id;
		this.name = name;
		this.job = job;
		this.services = services;
		this.changed = changed;
		this.report = new JobReport { State = PrintJobState.Pending };
	}

	/// <summary>
	/// Gets the job's number in the cloud.
	/// </summary>
	internal int Id { get; }

	/// <summary>
	/// Gets what the job is known by in the outbox.
	/// </summary>
	internal string? Reference
	{
		get
		{
			return this.job.Reference;
		}
	}

	/// <summary>
	/// Gets how it stands.
	/// </summary>
	internal JobReport Report
	{
		get
		{
			return this.report;
		}
	}

	/// <summary>
	/// Gets whether the printer doesn't have it yet.
	/// </summary>
	internal bool IsWaiting { get; private set; } = true;

	/// <summary>
	/// Gets or sets what the cloud end was last told, or <see langword="null"/>.
	/// </summary>
	internal JobReport? Told { get; set; }

	/// <summary>
	/// Follows the job until it ends.
	/// </summary>
	/// <param name="cancellationToken">A token to stop following it; the job goes on.</param>
	/// <returns>A task that completes then.</returns>
	[SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "One job that can't be followed mustn't stop the others, and a print system of the application's own can throw anything.")]
	internal async Task RunAsync(CancellationToken cancellationToken)
	{
		try
		{
			OutboxJobStatus? last = null;

			await foreach (OutboxJobStatus status in this.job.WatchStatusAsync(cancellationToken).ConfigureAwait(false))
			{
				last = status;
				this.IsWaiting = status.State is OutboxJobState.Waiting or OutboxJobState.Sending;

				if (status.State != OutboxJobState.Sent)
				{
					this.SetReport(this.ToReport(status));
				}
			}

			if (last is { State: OutboxJobState.Sent })
			{
				await this.FollowOnPrinterAsync(last, cancellationToken).ConfigureAwait(false);
			}
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
			// The proxy stops; the job is followed again when it is started
		}
		catch (Exception exception)
		{
			CloudPrintProxyLog.JobNotFollowed(this.services.Logger, this.Id, this.name, exception);
			this.IsWaiting = false;
			this.SetReport(new JobReport { State = PrintJobState.Unknown, IsFinal = true, Message = ExceptionMessages.JobEndNotKnown });
		}
	}

	/// <summary>
	/// Cancels the job: in the outbox if it is still there, else on its printer.
	/// </summary>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>A task that completes once it is asked for.</returns>
	internal async Task CancelAsync(CancellationToken cancellationToken)
	{
		if (this.isCancelKept || this.report.IsFinal)
		{
			return;
		}

		// First, for a job that is sent between the two
		this.isCancelRequested = true;
		await this.job.CancelAsync(cancellationToken).ConfigureAwait(false);
		this.isCancelKept = true;
		this.wake.Set();
	}

	/// <summary>
	/// Lets the outbox forget the job, once the cloud end knows how it ended. One whose end isn't known would stay in it
	/// for good, waiting for someone to decide.
	/// </summary>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>A task that completes once it is.</returns>
	internal async Task ForgetAsync(CancellationToken cancellationToken)
	{
		if ((await this.job.GetStatusAsync(cancellationToken).ConfigureAwait(false)).State == OutboxJobState.Unknown)
		{
			await this.job.CancelAsync(cancellationToken).ConfigureAwait(false);
		}
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		this.wake.Dispose();
	}

	/// <summary>
	/// Says how a job in the outbox stands.
	/// </summary>
	/// <param name="status">Its status.</param>
	/// <returns>The report.</returns>
	private JobReport ToReport(OutboxJobStatus status)
	{
		if (status is { State: OutboxJobState.Failed or OutboxJobState.Expired, Reason: string reason })
		{
			// Only here, as it can name the printer's address
			CloudPrintProxyLog.JobNotPrinted(this.services.Logger, this.Id, this.name, reason);
		}

		return status.State switch
		{
			OutboxJobState.Waiting  => new JobReport { State = PrintJobState.Pending, Message = status.Attempts > 0 ? ExceptionMessages.JobWaitsForPrinter : null },
			OutboxJobState.Sending  => new JobReport { State = PrintJobState.Processing },
			OutboxJobState.Failed   => new JobReport { State = PrintJobState.Aborted, IsFinal = true, Message = ExceptionMessages.JobFailed },
			OutboxJobState.Expired  => new JobReport { State = PrintJobState.Aborted, IsFinal = true, Message = ExceptionMessages.JobExpired },
			OutboxJobState.Canceled => new JobReport { State = PrintJobState.Canceled, IsFinal = true },
			_                       => new JobReport { State = PrintJobState.Unknown, IsFinal = true, Message = ExceptionMessages.JobEndNotKnown }
		};
	}

	/// <summary>
	/// Follows the job on its printer until it ends there.
	/// </summary>
	/// <param name="sent">The job's status, once sent.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>A task that completes then.</returns>
	private async Task FollowOnPrinterAsync(OutboxJobStatus sent, CancellationToken cancellationToken)
	{
		long heard = Stopwatch.GetTimestamp();  // When the printer last said something of it
		IPrintJob? printed = null;
		bool isCancelAsked = false;

		this.SetReport(new JobReport { State = PrintJobState.Processing });

		while (true)
		{
			try
			{
				if (printed is null)
				{
					IPrinter printer = await this.services.Catalog.GetPrinterAsync(sent.PrinterId, cancellationToken).ConfigureAwait(false);
					printed = sent.PrinterJobId is null ? null : await printer.GetJobAsync(sent.PrinterJobId, cancellationToken).ConfigureAwait(false);

					if (printed is null)
					{
						bool isNew = sent.FinishedAt is { } at && this.services.TimeProvider.GetUtcNow() - at < JobFollower.JustSent;
						this.SetReport(JobFollower.ToGoneReport(isNew));

						return;
					}
				}

				if (this.isCancelRequested && !isCancelAsked)
				{
					isCancelAsked = await this.CancelOnPrinterAsync(printed, cancellationToken).ConfigureAwait(false);
				}

				PrintJobStatus status = await printed.GetStatusAsync(cancellationToken).ConfigureAwait(false);

				if (status.State != PrintJobState.Unknown || status.IsEndUnknown)
				{
					heard = Stopwatch.GetTimestamp();
					this.SetReport(JobFollower.ToReport(status));
				}

				if (status.IsTerminal)
				{
					return;
				}
			}
			catch (PrintException exception)
			{
				// As when it is turned off; it is asked again
				CloudPrintProxyLog.PrinterNotAnswering(this.services.Logger, this.name, exception.Message);
			}

			if (Stopwatch.GetElapsedTime(heard) > this.services.Timings.JobSilence)
			{
				this.SetReport(new JobReport { State = PrintJobState.Unknown, IsFinal = true, Message = ExceptionMessages.JobEndNotKnown });

				return;
			}

			await this.wake.WaitAsync(this.services.Timings.JobInterval, cancellationToken).ConfigureAwait(false);
		}
	}

	/// <summary>
	/// Asks the printer to cancel the job.
	/// </summary>
	/// <param name="printed">The job, on the printer.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>Whether it was asked, or can't cancel jobs; otherwise it is to be asked again.</returns>
	private async Task<bool> CancelOnPrinterAsync(IPrintJob printed, CancellationToken cancellationToken)
	{
		try
		{
			await printed.CancelAsync(cancellationToken).ConfigureAwait(false);
		}
		catch (NotSupportedException)
		{
			CloudPrintProxyLog.CancelNotSupported(this.services.Logger, this.Id, this.name);
		}
		catch (PrintException exception)
		{
			// As when it is turned off. How the job stands is read all the same, or one it can't cancel would never end
			CloudPrintProxyLog.CancelFailed(this.services.Logger, this.Id, this.name, exception.Message);

			return false;
		}

		return true;
	}

	/// <summary>
	/// Says how a job stands that its printer no longer lists.
	/// </summary>
	/// <param name="isNew">Whether it was sent only just now.</param>
	/// <returns>The report.</returns>
	private static JobReport ToGoneReport(bool isNew)
	{
		// The Windows spooler, for one, forgets a job as soon as it has printed; after a restart it can't be told
		return isNew
			? new JobReport { State = PrintJobState.Completed, IsFinal = true, Message = ExceptionMessages.JobNoLongerListed }
			: new JobReport { State = PrintJobState.Unknown, IsFinal = true, Message = ExceptionMessages.JobEndNotKnown };
	}

	/// <summary>
	/// Says how a job stands on its printer.
	/// </summary>
	/// <param name="status">Its status.</param>
	/// <returns>The report.</returns>
	private static JobReport ToReport(PrintJobStatus status)
	{
		return new JobReport
		{
			State       = status.State,
			IsFinal     = status.IsTerminal,
			Message     = status.StateMessage is { } text && !text.Contains("://", StringComparison.Ordinal) ? text : null,
			Reasons     = status.StateReasons.Where(IppText.IsKeyword).ToList(),
			Impressions = status.ImpressionsCompleted,
			Sheets      = status.SheetsCompleted
		};
	}

	/// <summary>
	/// Sets how the job stands.
	/// </summary>
	/// <param name="current">How it stands.</param>
	private void SetReport(JobReport current)
	{
		if (!current.SaysTheSame(this.report))
		{
			this.report = current;
		}

		this.changed();
	}
}
