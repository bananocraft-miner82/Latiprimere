namespace Latiprimere.Scanning;

/// <summary>
/// A way to reach scanners, such as eSCL over the network, implemented by a Latiprimere scanning adapter.
/// </summary>
/// <remarks>
/// <para>
/// Applications normally use <see cref="IScannerCatalog"/>, which combines every supported scan system. Its scanners
/// are its own, around a scan system's: they fill in what a scan's options leave to the scanner, and refuse what the
/// scanner can't do. A scanner from a scan system used directly makes no such promise. Scanner identifiers returned
/// by a scan system must not clash with those of other scan systems.
/// </para>
/// <para>
/// Scan systems may hold connections, so dispose them when finished. A dependency injection container does that for
/// the scan systems it creates; an application that creates them itself disposes them itself. Scanners and scans
/// obtained from a scan system stop working once it is disposed.
/// </para>
/// </remarks>
public interface IScanSystem : IDisposable
{
	/// <summary>
	/// Gets the scan system's name, such as "eSCL": short, as it is shown to people, in
	/// <see cref="ScannerInfo.ScanSystemName"/> and <see cref="SkippedScanSystem.ScanSystemName"/>, and used in logs,
	/// traces and metrics.
	/// </summary>
	string Name { get; }

	/// <summary>
	/// Gets a value indicating whether the scan system can be used on the current platform.
	/// </summary>
	bool IsSupported { get; }

	/// <summary>
	/// Gets information about every scanner in this scan system.
	/// </summary>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>The scanners. Empty if the scan system has none.</returns>
	/// <exception cref="ScanException">The scan system failed while listing scanners.</exception>
	Task<IReadOnlyList<ScannerInfo>> GetScannersAsync(CancellationToken cancellationToken = default);

	/// <summary>
	/// Looks for a scanner by its identifier.
	/// </summary>
	/// <param name="scannerId">The scanner identifier.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>The scanner, or <see langword="null"/> if this scan system has no scanner with that
	/// identifier.</returns>
	/// <exception cref="ScannerUnreachableException">The scanner had to be asked and couldn't be reached. It is not
	/// <see langword="null"/>: the scanner may be there, but off.</exception>
	/// <exception cref="ScanException">The scan system failed while looking up the scanner.</exception>
	Task<IScanner?> FindScannerAsync(string scannerId, CancellationToken cancellationToken = default);
}
