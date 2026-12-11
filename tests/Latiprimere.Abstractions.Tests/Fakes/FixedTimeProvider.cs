namespace Latiprimere.Abstractions.Tests.Fakes;

/// <summary>
/// A clock that always gives the same time. Its timers, such as those behind
/// <see cref="Task.Delay(TimeSpan, TimeProvider)"/>, still run on real time.
/// </summary>
internal sealed class FixedTimeProvider : TimeProvider
{
	private readonly DateTimeOffset now; // The time it gives

	/// <summary>
	/// Initialises a new instance of the <see cref="FixedTimeProvider"/> class.
	/// </summary>
	/// <param name="now">The time it gives.</param>
	public FixedTimeProvider(DateTimeOffset now)
	{
		this.now = now;
	}

	/// <inheritdoc/>
	public override DateTimeOffset GetUtcNow()
	{
		return this.now;
	}
}
