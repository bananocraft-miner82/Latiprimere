namespace Latiprimere.Outbox.Storage;

/// <summary>
/// A job in the outbox, as it is kept on disk in its folder's <c>job.json</c>.
/// </summary>
internal sealed record OutboxJobRecord
{
	/// <summary>
	/// Gets the job's identifier, which is also its folder's name.
	/// </summary>
	public required string Id { get; init; }

	/// <summary>
	/// Gets the job's place in the outbox: jobs are sent in this order, for each printer.
	/// </summary>
	public required long Sequence { get; init; }

	/// <summary>
	/// Gets the identifier of the printer the job is for, as the catalog knows it.
	/// </summary>
	public required string PrinterId { get; init; }

	/// <summary>
	/// Gets how to print the job.
	/// </summary>
	public required PrintOptions Options { get; init; }

	/// <summary>
	/// Gets the job's documents, in order.
	/// </summary>
	public required IReadOnlyList<OutboxDocumentRecord> Documents { get; init; }

	/// <summary>
	/// Gets when the job was queued.
	/// </summary>
	public required DateTimeOffset QueuedAt { get; init; }

	/// <summary>
	/// Gets what the job is known by where it came from, or <see langword="null"/>: kept with the job, so the two
	/// can't be parted, for the office end of cloud printing (ADR 0094).
	/// </summary>
	public string? Reference { get; init; }

	/// <summary>
	/// Gets where the job has got to.
	/// </summary>
	public OutboxRecordState State { get; init; }

	/// <summary>
	/// Gets how many times the job has been tried.
	/// </summary>
	public int Attempts { get; init; }

	/// <summary>
	/// Gets when the job was last tried, or <see langword="null"/> if it hasn't been.
	/// </summary>
	public DateTimeOffset? LastAttemptAt { get; init; }

	/// <summary>
	/// Gets when the job is next to be tried, or <see langword="null"/> for as soon as it can be.
	/// </summary>
	public DateTimeOffset? NextAttemptAt { get; init; }

	/// <summary>
	/// Gets when the job finished: was sent, failed, expired or was cancelled; or <see langword="null"/>.
	/// </summary>
	public DateTimeOffset? FinishedAt { get; init; }

	/// <summary>
	/// Gets the printer's identifier for the job once it was sent, or <see langword="null"/>.
	/// </summary>
	public string? PrinterJobId { get; init; }

	/// <summary>
	/// Gets why the job is where it is, such as the last failure, or <see langword="null"/>.
	/// </summary>
	public string? Reason { get; init; }

	/// <summary>
	/// Gets whether the job is finished, so its documents are no longer needed. A job whose state is
	/// <see cref="OutboxRecordState.Unknown"/> isn't: the application may still send it again.
	/// </summary>
	public bool IsFinished
	{
		get
		{
			return this.State is OutboxRecordState.Sent or OutboxRecordState.Failed or OutboxRecordState.Expired or OutboxRecordState.Canceled;
		}
	}
}
