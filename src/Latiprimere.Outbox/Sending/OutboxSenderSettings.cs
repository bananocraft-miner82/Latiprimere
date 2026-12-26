namespace Latiprimere.Outbox.Sending;

/// <summary>
/// How the outbox's sender retries and keeps jobs (ADR 0088).
/// </summary>
internal sealed record OutboxSenderSettings
{
	/// <summary>
	/// Gets how long after it was queued a job is retried, then expires.
	/// </summary>
	public TimeSpan RetryFor { get; init; } = TimeSpan.FromHours(24);

	/// <summary>
	/// Gets how long a finished job's record is kept.
	/// </summary>
	public TimeSpan KeepFinishedFor { get; init; } = TimeSpan.FromDays(7);

	/// <summary>
	/// Gets whether a job found <see cref="Storage.OutboxRecordState.Sending"/> after a restart is sent again, rather
	/// than left <see cref="Storage.OutboxRecordState.Unknown"/>.
	/// </summary>
	public bool ResendUnknown { get; init; }

	/// <summary>
	/// Gets the wait after a job's first failed attempt, which doubles after each.
	/// </summary>
	public TimeSpan FirstWait { get; init; } = TimeSpan.FromSeconds(30);

	/// <summary>
	/// Gets the longest wait between attempts.
	/// </summary>
	public TimeSpan LongestWait { get; init; } = TimeSpan.FromMinutes(5);

	/// <summary>
	/// Gets how often finished jobs older than <see cref="KeepFinishedFor"/> are deleted, at most.
	/// </summary>
	public TimeSpan PurgeEvery { get; init; } = TimeSpan.FromHours(1);
}
