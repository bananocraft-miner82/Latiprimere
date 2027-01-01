namespace Latiprimere.CloudPrinting.Server.Operations;

/// <summary>
/// IPP's count of seconds, for attributes such as <c>printer-up-time</c>.
/// </summary>
internal static class IppTime
{
	private static readonly DateTimeOffset Start = new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero); // Before any job

	/// <summary>
	/// Counts the seconds to a time. The count goes on over a restart, so a job's times still make sense after one.
	/// </summary>
	/// <param name="time">The time.</param>
	/// <returns>The seconds; at least 1.</returns>
	internal static int ToSeconds(DateTimeOffset time)
	{
		return (int)Math.Clamp((time - IppTime.Start).TotalSeconds, 1, int.MaxValue);
	}
}
