namespace Latiprimere.Scanning;

/// <summary>
/// A scan that has been started.
/// </summary>
/// <remarks>
/// Dispose it when finished: that ends it at the scanner, stopping it if it is still going on. Cancelling it from
/// another thread while its documents are being read is safe; reading them on two at once isn't.
/// </remarks>
public interface IScanJob : IAsyncDisposable
{
	/// <summary>
	/// Gets the identifier of the scan, as assigned by the scanner. Unique only within its scanner.
	/// </summary>
	string Id { get; }

	/// <summary>
	/// Gets the identifier of the scanner it runs on.
	/// </summary>
	string ScannerId { get; }

	/// <summary>
	/// Gets the options the scan was started with, with everything they left to the scanner filled in: where it scans
	/// from, in which colours, and at which resolution.
	/// </summary>
	ScanOptions Options { get; }

	/// <summary>
	/// Gets what is scanned as it comes: one document for each side of paper as images, in order, or as
	/// <see cref="ScanFormat.Pdf"/>, usually one with every page.
	/// </summary>
	/// <param name="cancellationToken">A token to stop waiting. It doesn't stop the scanner; disposing the scan
	/// does.</param>
	/// <returns>The documents. A scan from the glass gives one; from the feeder, it goes on until the feeder is
	/// empty.</returns>
	/// <exception cref="InvalidOperationException">The documents have been asked for before: the scanner gives each
	/// only once.</exception>
	/// <exception cref="ScanException">The scan failed on the way, as with a paper jam, or was cancelled
	/// (<see cref="ScanFailureReason.Canceled"/>). The documents given before are good.</exception>
	/// <remarks>
	/// Nothing is held in memory: a document's <see cref="ScannedDocument.Content"/> is read from the scanner as you
	/// read it, and is closed when you ask for the next. Copy it before that.
	/// </remarks>
	IAsyncEnumerable<ScannedDocument> GetDocumentsAsync(CancellationToken cancellationToken = default);

	/// <summary>
	/// Asks the scanner to stop the scan.
	/// </summary>
	/// <param name="cancellationToken">A token to cancel the request.</param>
	/// <returns><see langword="true"/> if the scanner stops it; <see langword="false"/> if it had already
	/// finished.</returns>
	/// <exception cref="ScanException">The scanner refused or failed to stop it.</exception>
	Task<bool> CancelAsync(CancellationToken cancellationToken = default);

	/// <summary>
	/// Gets what a scan of one scan system offers beyond <see cref="IScanJob"/>, or <see langword="null"/> if it offers
	/// none of that kind.
	/// </summary>
	/// <typeparam name="T">The interface asked for.</typeparam>
	/// <returns>The scan as <typeparamref name="T"/>, or <see langword="null"/>.</returns>
	/// <remarks>
	/// Use this rather than a cast: scans from scanners the <see cref="IScannerCatalog"/> gives are Latiprimere's own,
	/// around the scan system's. The default implementation casts this scan.
	/// </remarks>
	T? GetFeature<T>()
		where T : class
	{
		return this as T;
	}
}
