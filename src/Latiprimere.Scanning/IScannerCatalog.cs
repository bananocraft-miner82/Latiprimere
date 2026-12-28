namespace Latiprimere.Scanning;

/// <summary>
/// Finds the scanners available to the application.
/// </summary>
/// <remarks>
/// The catalog and the scanners it returns are safe to use from several threads at once. Register it as a singleton:
/// it keeps no state between calls beyond what its scan systems keep.
/// </remarks>
public interface IScannerCatalog
{
	/// <summary>
	/// Gets information about every available scanner.
	/// </summary>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>
	/// The available scanners. Empty if no scan system has any. Scanners from a scan system that failed are missing;
	/// implementations log such failures.
	/// </returns>
	/// <exception cref="ScanSystemUnavailableException">No supported scan system is available.</exception>
	/// <exception cref="ScanException">Every scan system failed while listing scanners.</exception>
	Task<IReadOnlyList<ScannerInfo>> GetScannersAsync(CancellationToken cancellationToken = default);

	/// <summary>
	/// Gets information about every available scanner, with the scan systems left out because they failed, and why.
	/// </summary>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>
	/// The scanners from every scan system that answered, and the scan systems that failed. Unlike
	/// <see cref="GetScannersAsync"/>, this doesn't throw when every scan system fails: it returns no scanners and
	/// every failure, so an application can show why scanners are missing.
	/// </returns>
	/// <exception cref="ScanSystemUnavailableException">No supported scan system is available.</exception>
	Task<ScannerListing> GetScannerListingAsync(CancellationToken cancellationToken = default);

	/// <summary>
	/// Gets a scanner by its identifier.
	/// </summary>
	/// <param name="scannerId">The scanner identifier, as given by <see cref="ScannerInfo.Id"/>.</param>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>The scanner.</returns>
	/// <exception cref="ArgumentException"><paramref name="scannerId"/> is <see langword="null"/>, empty or
	/// whitespace.</exception>
	/// <exception cref="ScannerNotFoundException">No scanner has the given identifier.</exception>
	/// <exception cref="ScannerUnreachableException">The scanner had to be asked and couldn't be reached, as one that
	/// is off can't.</exception>
	/// <exception cref="ScanSystemUnavailableException">No supported scan system is available.</exception>
	/// <exception cref="ScanException">The scan system that owns the identifier failed while looking it
	/// up.</exception>
	Task<IScanner> GetScannerAsync(string scannerId, CancellationToken cancellationToken = default);
}
