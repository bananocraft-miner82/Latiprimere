using Latiprimere.Scanning;
using Latiprimere.Scanning.Dialogs.Avalonia;

namespace Latiprimere.Demo.Presentation;

/// <summary>
/// Latiprimere's scan dialog, so the view models are tested without a window.
/// </summary>
internal interface IScanDialogs
{
	/// <summary>
	/// Shows the dialog, and gives what the user scanned.
	/// </summary>
	/// <param name="catalog">Where the scanners are found.</param>
	/// <param name="scannerId">The scanner to start from, or null for the one used last.</param>
	/// <param name="buttons">What is on the buttons under a page.</param>
	/// <param name="cancellationToken">Closes the dialog.</param>
	/// <returns>The pages, which the caller disposes, or null if the user cancelled.</returns>
	Task<ScannedPages?> ScanAsync(IScannerCatalog catalog, string? scannerId, PageButtonStyle buttons, CancellationToken cancellationToken);
}
