using Latiprimere.Scanning.Escl.Discovery;

namespace Latiprimere.Scanning.Escl;

/// <summary>
/// The scanners seen on the network while the application runs, by name: where each was, and whether it has been reached
/// over HTTPS.
/// </summary>
internal sealed class KnownScanners
{
	/// <summary>The most remembered, as anyone on the network can announce names without end.</summary>
	internal const int MaxScanners = 256;

	private readonly Lock gate = new Lock(); // Guards the dictionary
	private readonly Dictionary<string, (DiscoveredScanner Scanner, bool ReachedOverHttps, long Seen)> scanners =
		new Dictionary<string, (DiscoveredScanner Scanner, bool ReachedOverHttps, long Seen)>(StringComparer.OrdinalIgnoreCase); // By name
	private long sightings; // Counts up, to tell which was seen longest ago

	/// <summary>
	/// Remembers where a scanner is now. That it was reached over HTTPS stays, whatever is announced under its name since.
	/// </summary>
	/// <param name="scanner">The scanner.</param>
	internal void Remember(DiscoveredScanner scanner)
	{
		lock (this.gate)
		{
			bool isKnown = this.scanners.TryGetValue(scanner.InstanceName, out (DiscoveredScanner Scanner, bool ReachedOverHttps, long Seen) before);

			if (!isKnown && this.scanners.Count >= KnownScanners.MaxScanners)
			{
				// One reached over HTTPS goes last, so a flood of names can't make the application forget it was
				string oldest = this.scanners.OrderBy(known => known.Value.ReachedOverHttps).ThenBy(known => known.Value.Seen).First().Key;
				this.scanners.Remove(oldest);
			}

			this.scanners[scanner.InstanceName] = (scanner, before.ReachedOverHttps, ++this.sightings);
		}
	}

	/// <summary>
	/// Remembers that a scanner was reached over HTTPS.
	/// </summary>
	/// <param name="instanceName">Its name.</param>
	internal void RememberReachedOverHttps(string instanceName)
	{
		lock (this.gate)
		{
			if (this.scanners.TryGetValue(instanceName, out (DiscoveredScanner Scanner, bool ReachedOverHttps, long Seen) known))
			{
				this.scanners[instanceName] = known with { ReachedOverHttps = true };
			}
		}
	}

	/// <summary>
	/// Finds a scanner.
	/// </summary>
	/// <param name="instanceName">Its name.</param>
	/// <returns>Where it was last seen, and whether it has been reached over HTTPS; no scanner if it isn't known.</returns>
	internal (DiscoveredScanner? Scanner, bool ReachedOverHttps) Find(string instanceName)
	{
		lock (this.gate)
		{
			return this.scanners.TryGetValue(instanceName, out (DiscoveredScanner Scanner, bool ReachedOverHttps, long Seen) known)
				? (known.Scanner, known.ReachedOverHttps)
				: (null, false);
		}
	}

	/// <summary>
	/// Tells whether an address is one of a scanner's seen on the network.
	/// </summary>
	/// <param name="scannerUri">The normalised address.</param>
	/// <returns>Whether it is.</returns>
	internal bool HasAddress(Uri scannerUri)
	{
		lock (this.gate)
		{
			return this.scanners.Values.Any(known => known.Scanner.ScannerUri == scannerUri || known.Scanner.SecureUri == scannerUri);
		}
	}
}
