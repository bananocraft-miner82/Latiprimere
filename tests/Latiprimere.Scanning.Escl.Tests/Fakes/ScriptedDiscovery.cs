using Latiprimere.Scanning.Escl.Discovery;

namespace Latiprimere.Scanning.Escl.Tests.Fakes;

/// <summary>
/// Finds the scanners it is given, without a network.
/// </summary>
internal sealed class ScriptedDiscovery : IScannerDiscovery
{
	/// <summary>Gets the scanners on the network; change them at any time.</summary>
	public List<DiscoveredScanner> Scanners { get; } = new List<DiscoveredScanner>();

	/// <summary>Gets or sets how searching fails, or <see langword="null"/>.</summary>
	public Exception? Failure { get; set; }

	/// <summary>Gets whether each lookup by name wanted an HTTPS address, in order.</summary>
	public List<bool> Lookups { get; } = new List<bool>();

	/// <inheritdoc/>
	public Task<IReadOnlyList<DiscoveredScanner>> DiscoverAsync(TimeSpan duration, CancellationToken cancellationToken)
	{
		return this.Failure is null ? Task.FromResult<IReadOnlyList<DiscoveredScanner>>(this.Scanners.ToList()) : Task.FromException<IReadOnlyList<DiscoveredScanner>>(this.Failure);
	}

	/// <inheritdoc/>
	public Task<DiscoveredScanner?> ResolveAsync(string instanceName, bool needsHttps, TimeSpan timeout, CancellationToken cancellationToken)
	{
		this.Lookups.Add(needsHttps);

		return this.Failure is null
			? Task.FromResult(this.Scanners.Find(scanner => string.Equals(scanner.InstanceName, instanceName, StringComparison.OrdinalIgnoreCase)))
			: Task.FromException<DiscoveredScanner?>(this.Failure);
	}
}
