namespace Latiprimere.Outbox;

/// <summary>
/// A job in the outbox as it was when read.
/// </summary>
public sealed record OutboxJobStatus
{
	/// <summary>
	/// Gets the job's identifier in the outbox.
	/// </summary>
	public required string JobId { get; init; }

	/// <summary>
	/// Gets the identifier of the printer it is for, as the catalog knows it.
	/// </summary>
	public required string PrinterId { get; init; }

	/// <summary>
	/// Gets where it has got to.
	/// </summary>
	public required OutboxJobState State { get; init; }

	/// <summary>
	/// Gets when it was queued.
	/// </summary>
	public required DateTimeOffset QueuedAt { get; init; }

	/// <summary>
	/// Gets how many times it has been tried.
	/// </summary>
	public int Attempts { get; init; }

	/// <summary>
	/// Gets when it was last tried, or <see langword="null"/> if it hasn't been.
	/// </summary>
	public DateTimeOffset? LastAttemptAt { get; init; }

	/// <summary>
	/// Gets when it is next to be tried, while it waits for a printer that couldn't be reached; otherwise
	/// <see langword="null"/>.
	/// </summary>
	public DateTimeOffset? NextAttemptAt { get; init; }

	/// <summary>
	/// Gets when it was sent, failed, expired or was canceled; otherwise <see langword="null"/>.
	/// </summary>
	public DateTimeOffset? FinishedAt { get; init; }

	/// <summary>
	/// Gets the printer's identifier for it once it was sent, for
	/// <see cref="IPrinter.GetJobAsync(string, CancellationToken)"/>; otherwise <see langword="null"/>.
	/// </summary>
	public string? PrinterJobId { get; init; }

	/// <summary>
	/// Gets why it is where it is: the last attempt's failure while it waits, why it failed or expired, or why its
	/// fate is unknown; otherwise <see langword="null"/>.
	/// </summary>
	public string? Reason { get; init; }

	/// <summary>
	/// Gets whether it is finished: sent, failed, expired or canceled.
	/// </summary>
	public bool IsFinished
	{
		get
		{
			return this.State is OutboxJobState.Sent or OutboxJobState.Failed or OutboxJobState.Expired or OutboxJobState.Canceled;
		}
	}
}
