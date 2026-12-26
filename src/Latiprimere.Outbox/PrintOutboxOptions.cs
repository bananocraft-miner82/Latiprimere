namespace Latiprimere.Outbox;

/// <summary>
/// Where a <see cref="PrintOutbox"/> keeps its jobs, and how long it retries and keeps them.
/// </summary>
public sealed class PrintOutboxOptions
{
	/// <summary>
	/// The longest <see cref="RetryFor"/> and <see cref="KeepFinishedFor"/>.
	/// </summary>
	public static readonly TimeSpan MaximumTime = TimeSpan.FromDays(365);

	/// <summary>
	/// Gets or sets the folder the jobs are kept in, with their documents. Required. Created if it doesn't exist,
	/// readable by the current user only; one outbox at a time can use it.
	/// </summary>
	public string Directory { get; set; } = string.Empty;

	/// <summary>
	/// Gets or sets how long after it was queued a job is retried while its printer can't be reached, before it
	/// expires. 24 hours by default, so a job sent overnight prints in the morning; at most a year.
	/// </summary>
	public TimeSpan RetryFor { get; set; } = TimeSpan.FromHours(24);

	/// <summary>
	/// Gets or sets how long a finished job's record is kept, for <see cref="PrintOutbox.GetJobAsync"/>, before it is
	/// deleted. 7 days by default; its documents are deleted as soon as it finishes.
	/// </summary>
	public TimeSpan KeepFinishedFor { get; set; } = TimeSpan.FromDays(7);

	/// <summary>
	/// Gets or sets whether a job interrupted while being sent, by a crash or by stopping without waiting, is sent
	/// again when the outbox next starts, rather than left <see cref="OutboxJobState.Unknown"/>. Off by default:
	/// such a job may have printed, and would print twice.
	/// </summary>
	public bool ResendUnknown { get; set; }
}
