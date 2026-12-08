using System.Diagnostics.CodeAnalysis;
using Latiprimere.AppSocket.Resources;

namespace Latiprimere.AppSocket;

/// <summary>
/// A job sent, or to be sent, to an AppSocket printer by this print system (ADR 0073, D6).
/// </summary>
/// <remarks>
/// The printer says nothing about a job, so its status is what this print system knows: waiting for the printer's
/// connection, being sent, or sent, which is <see cref="PrintJobState.Completed"/>. It is kept only in memory.
/// </remarks>
[SuppressMessage("Design", "CA1001:Types that own disposable fields should be disposable", Justification = "IPrintJob isn't disposable, and the source has no timer, so it holds nothing that needs releasing.")]
internal sealed class AppSocketPrintJob : IPrintJob
{
	private readonly CancellationTokenSource cancellation = new CancellationTokenSource(); // Cancelled by CancelAsync
	private readonly TimeProvider timeProvider;                                             // Clock for status times
	private readonly Lock gate = new Lock();                                                // Guards the status
	private PrintJobState state = PrintJobState.Pending;                                    // Where the job is
	private string stateMessage = ExceptionMessages.JobWaiting;                             // What it is doing
	private DateTimeOffset? finishedAt;                                                     // When it finished

	/// <summary>
	/// Initialises a new instance of the <see cref="AppSocketPrintJob"/> class, waiting to be sent.
	/// </summary>
	/// <param name="id">The job's identifier.</param>
	/// <param name="printerId">The printer's identifier.</param>
	/// <param name="name">The job's name, or <see langword="null"/>.</param>
	/// <param name="sequence">Its place among the print system's jobs, for ordering.</param>
	/// <param name="timeProvider">The clock.</param>
	public AppSocketPrintJob(string id, string printerId, string? name, long sequence, TimeProvider timeProvider)
	{
		ArgumentNullException.ThrowIfNull(id);
		ArgumentNullException.ThrowIfNull(printerId);
		ArgumentNullException.ThrowIfNull(timeProvider);

		this.Id = id;
		this.PrinterId = printerId;
		this.Name = name;
		this.Sequence = sequence;
		this.timeProvider = timeProvider;
		this.SubmittedAt = timeProvider.GetUtcNow();
	}

	/// <inheritdoc/>
	public string Id { get; }

	/// <inheritdoc/>
	public string PrinterId { get; }

	/// <summary>Gets the job's name, from <see cref="PrintOptions.JobName"/>.</summary>
	public string? Name { get; }

	/// <summary>Gets the job's place among the print system's jobs.</summary>
	public long Sequence { get; }

	/// <summary>Gets when the job was submitted.</summary>
	public DateTimeOffset SubmittedAt { get; }

	/// <summary>Gets a token cancelled when the job is asked to stop.</summary>
	public CancellationToken Cancellation
	{
		get
		{
			return this.cancellation.Token;
		}
	}

	/// <summary>Gets when the job finished, or <see langword="null"/> while it is waiting or being sent.</summary>
	public DateTimeOffset? FinishedAt
	{
		get
		{
			lock (this.gate)
			{
				return this.finishedAt;
			}
		}
	}

	/// <summary>Gets a value indicating whether the job has finished: sent, canceled or failed.</summary>
	public bool IsFinished
	{
		get
		{
			return this.FinishedAt is not null;
		}
	}

	/// <inheritdoc/>
	public Task<PrintJobStatus> GetStatusAsync(CancellationToken cancellationToken = default)
	{
		return Task.FromResult(this.GetStatus());
	}

	/// <inheritdoc/>
	/// <remarks>
	/// A job waiting for the printer's connection is never sent; one being sent has its connection reset, and the
	/// printer may have printed part of it. A job already sent can't be called back.
	/// </remarks>
	public Task<bool> CancelAsync(CancellationToken cancellationToken = default)
	{
		lock (this.gate)
		{
			if (this.finishedAt is not null)
			{
				return Task.FromResult(false);
			}
		}

		this.cancellation.Cancel();

		return Task.FromResult(true);
	}

	/// <summary>
	/// Gets the job's status as it is now.
	/// </summary>
	/// <returns>The status.</returns>
	public PrintJobStatus GetStatus()
	{
		lock (this.gate)
		{
			return new PrintJobStatus
			{
				JobId        = this.Id,
				State        = this.state,
				StateMessage = this.stateMessage,
				Timestamp    = this.timeProvider.GetUtcNow()
			};
		}
	}

	/// <summary>
	/// Describes the job for a listing of the printer's jobs.
	/// </summary>
	/// <param name="userName">Who submitted it: the user this process runs as.</param>
	/// <returns>The description.</returns>
	public PrintJobInfo ToInfo(string userName)
	{
		return new PrintJobInfo
		{
			JobId       = this.Id,
			PrinterId   = this.PrinterId,
			Name        = this.Name,
			UserName    = userName,
			SubmittedAt = this.SubmittedAt,
			Status      = this.GetStatus()
		};
	}

	/// <summary>Records that the job has the printer's connection and is being sent.</summary>
	public void MarkSending()
	{
		this.Change(PrintJobState.Processing, ExceptionMessages.JobSending, isFinished: false);
	}

	/// <summary>Records that the job was sent.</summary>
	public void MarkSent()
	{
		this.Change(PrintJobState.Completed, ExceptionMessages.JobSent, isFinished: true);
	}

	/// <summary>Records that the job was canceled.</summary>
	/// <param name="message">Whether it was canceled before or while being sent.</param>
	public void MarkCanceled(string message)
	{
		this.Change(PrintJobState.Canceled, message, isFinished: true);
	}

	/// <summary>Records that the job failed.</summary>
	/// <param name="message">Why.</param>
	public void MarkAborted(string message)
	{
		this.Change(PrintJobState.Aborted, message, isFinished: true);
	}

	/// <summary>
	/// Changes the job's state.
	/// </summary>
	/// <param name="newState">The state.</param>
	/// <param name="message">What the job is doing.</param>
	/// <param name="isFinished">Whether the state is final.</param>
	private void Change(PrintJobState newState, string message, bool isFinished)
	{
		lock (this.gate)
		{
			this.state = newState;
			this.stateMessage = message;

			if (isFinished)
			{
				this.finishedAt = this.timeProvider.GetUtcNow();
			}
		}
	}
}
