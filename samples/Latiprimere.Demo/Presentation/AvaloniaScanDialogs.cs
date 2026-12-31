using Avalonia.Controls;
using Latiprimere.Scanning;
using Latiprimere.Scanning.Dialogs.Avalonia;

namespace Latiprimere.Demo.Presentation;

/// <summary>
/// Shows Latiprimere's scan dialog over the main window (ADR 0099). One dialog is kept, as an app would, so it remembers
/// what was chosen, until the demo's settings change and the scanners are found anew.
/// </summary>
/// <param name="findOwner">Finds the window the dialog belongs to, or null for the main window.</param>
internal sealed class AvaloniaScanDialogs(Func<Window?>? findOwner = null) : IScanDialogs
{
	private IScannerCatalog? madeWith; // The catalog the dialog was made with
	private ScanDialog? dialog;        // The dialog, once it has been shown

	/// <inheritdoc/>
	public async Task<ScannedPages?> ScanAsync(IScannerCatalog catalog, string? scannerId, PageButtonStyle buttons, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(catalog);

		if ((findOwner == null ? MainWindowTopLevel.Get() : findOwner()) is not Window owner)
		{
			return null;
		}

		if (this.dialog == null || !ReferenceEquals(catalog, this.madeWith))
		{
			this.madeWith = catalog;
			this.dialog = new ScanDialog(catalog);
		}

		this.dialog.ScannerId = scannerId ?? this.dialog.ScannerId;
		this.dialog.PageButtons = buttons;

		return await this.dialog.ScanAsync(owner, cancellationToken);
	}
}
