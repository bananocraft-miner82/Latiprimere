namespace Latiprimere.Scanning;

/// <summary>
/// A scanner to scan with.
/// </summary>
/// <remarks>
/// Safe to use from several threads at once. A scanner does one scan at a time, though: starting another while one is
/// going on usually fails with <see cref="ScanFailureReason.ScannerBusy"/>.
/// </remarks>
public interface IScanner
{
	/// <summary>
	/// Gets information about the scanner, as read when it was looked up.
	/// </summary>
	ScannerInfo Info { get; }

	/// <summary>
	/// Reads what the scanner can do: from the glass, and from the feeder if it has one.
	/// </summary>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>The scanner's capabilities.</returns>
	/// <exception cref="ScanException">The scanner failed to report them.</exception>
	Task<ScannerCapabilities> GetCapabilitiesAsync(CancellationToken cancellationToken = default);

	/// <summary>
	/// Reads the scanner's current status, such as whether it is busy and whether there is paper in its feeder.
	/// </summary>
	/// <param name="cancellationToken">A token to cancel the operation.</param>
	/// <returns>The scanner's status.</returns>
	/// <exception cref="ScanException">The scanner failed to report it.</exception>
	Task<ScannerStatus> GetStatusAsync(CancellationToken cancellationToken = default);

	/// <summary>
	/// Starts a scan. Its pages come from the scan returned, with <see cref="IScanJob.GetDocumentsAsync"/>.
	/// </summary>
	/// <param name="options">How to scan; <see cref="ScanOptions.Default"/> suits any scanner.</param>
	/// <param name="cancellationToken">A token to cancel starting it. Once it has started, use
	/// <see cref="IScanJob.CancelAsync"/>, or dispose it.</param>
	/// <returns>The scan. Dispose it when finished, so the scanner is free for the next.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="options"/> is <see langword="null"/>.</exception>
	/// <exception cref="NotSupportedException">The scanner can't do what <paramref name="options"/> ask, such as a
	/// resolution it hasn't got. The scan isn't started.</exception>
	/// <exception cref="ScanException">The scanner didn't start the scan. <see cref="ScanException.Reason"/> says why,
	/// where it is something a person can put right, such as an empty feeder.</exception>
	Task<IScanJob> StartScanAsync(ScanOptions options, CancellationToken cancellationToken = default);

	/// <summary>
	/// Gets something this scanner offers beyond this interface, such as an adapter's own.
	/// </summary>
	/// <typeparam name="T">The interface or class wanted.</typeparam>
	/// <returns>It, or <see langword="null"/> if this scanner doesn't offer it.</returns>
	/// <remarks>Use this rather than a cast: a catalog's scanner is the catalog's own, around the scan
	/// system's.</remarks>
	T? GetFeature<T>()
		where T : class;
}
