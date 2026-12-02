namespace Latiprimere.Demo.Presentation;

/// <summary>
/// Fetches a picture of a printer from the address the printer gave.
/// </summary>
internal interface IIconLoader
{
	/// <summary>
	/// Fetches the picture, within the demo's limits; anything outside them gives none.
	/// </summary>
	/// <param name="uri">The picture's address, from <see cref="PrinterDetails.Icons"/>.</param>
	/// <param name="cancellationToken">Cancels fetching it.</param>
	/// <returns>The picture's bytes, or null when it couldn't be fetched within the limits.</returns>
	Task<byte[]?> LoadAsync(Uri uri, CancellationToken cancellationToken);
}
