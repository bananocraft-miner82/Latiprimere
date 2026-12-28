namespace Latiprimere.Scanning.Escl;

/// <summary>
/// How long the client waits for a scanner, and between asking it again.
/// </summary>
internal sealed record EsclTimings
{
	/// <summary>Gets the longest a scanner may go without sending anything of a page.</summary>
	public TimeSpan PageTimeout { get; init; } = EsclOptions.DefaultPageTimeout;

	/// <summary>Gets the longest a whole answer other than a page may take.</summary>
	public TimeSpan ResponseTimeout { get; init; } = StallWatch.DefaultResponseDeadline;

	/// <summary>Gets the wait before asking again for a page that wasn't ready.</summary>
	public TimeSpan RetryInterval { get; init; } = TimeSpan.FromSeconds(1);

	/// <summary>
	/// Gets the longest wait, after the last page, for the scanner to say how the scan ended. An HP ENVY 5540 takes 2
	/// seconds.
	/// </summary>
	public TimeSpan EndTimeout { get; init; } = TimeSpan.FromSeconds(10);

	/// <summary>Gets the wait before asking again how it ended.</summary>
	public TimeSpan EndInterval { get; init; } = TimeSpan.FromMilliseconds(500);

	/// <summary>Gets the longest that stopping a scan which is disposed may take.</summary>
	public TimeSpan CloseTimeout { get; init; } = TimeSpan.FromSeconds(10);

	/// <summary>Gets the longest wait for a scanner at the address it was last seen at, before searching for it.</summary>
	public TimeSpan KnownAddressTimeout { get; init; } = TimeSpan.FromSeconds(3);
}
