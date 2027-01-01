namespace Latiprimere.Scanning.Escl.Discovery;

/// <summary>
/// Finds scanners on the network.
/// </summary>
internal interface IScannerDiscovery
{
	/// <summary>
	/// Listens for every scanner.
	/// </summary>
	/// <param name="duration">How long.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>The scanners.</returns>
	Task<IReadOnlyList<DiscoveredScanner>> DiscoverAsync(TimeSpan duration, CancellationToken cancellationToken);

	/// <summary>
	/// Looks for a scanner by the name it announces.
	/// </summary>
	/// <param name="instanceName">The name, compared without regard to case.</param>
	/// <param name="needsHttps">Whether to go on until its HTTPS address is found, not only its plain one.</param>
	/// <param name="timeout">The longest to look.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>The scanner, or <see langword="null"/> if none has that name.</returns>
	Task<DiscoveredScanner?> ResolveAsync(string instanceName, bool needsHttps, TimeSpan timeout, CancellationToken cancellationToken);
}
