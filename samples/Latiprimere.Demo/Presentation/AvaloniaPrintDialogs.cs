using Avalonia.Controls;
using Latiprimere.Demo.Printing;
using Latiprimere.Dialogs.Avalonia;
using Latiprimere.Preview;
using Latiprimere.Rendering;

namespace Latiprimere.Demo.Presentation;

/// <summary>
/// Shows Latiprimere's print dialog over the main window (ADR 0096, D12). One dialog is kept, as an app would, so it
/// remembers what was chosen, until the demo's settings change and the printers are found anew.
/// </summary>
/// <param name="printServices">Latiprimere, built from the settings.</param>
/// <param name="findOwner">Finds the window the dialog belongs to, or null for the main window.</param>
internal sealed class AvaloniaPrintDialogs(IPrintServices printServices, Func<Window?>? findOwner = null) : IPrintDialogs
{
	private IPrinterCatalog? catalog; // The catalog the dialog was made with
	private PrintDialog? dialog;      // The dialog, once it has been shown

	/// <inheritdoc/>
	public async Task<IPrintJob?> PrintAsync(PrintSource source, string printerId, string jobName)
	{
		if ((findOwner == null ? MainWindowTopLevel.Get() : findOwner()) is not Window owner)
		{
			return null;
		}

		PrintDialog shown = this.GetDialog();
		shown.PrinterId = printerId;
		shown.JobName = jobName;

		return await shown.PrintAsync(owner, source);
	}

	/// <summary>
	/// Gives the dialog, a new one when the print services have been built again since the last.
	/// </summary>
	/// <returns>The dialog, with a preview if PDFium is turned on.</returns>
	private PrintDialog GetDialog()
	{
		IPrinterCatalog current = printServices.Catalog;

		if (this.dialog == null || !ReferenceEquals(current, this.catalog))
		{
			this.catalog = current;
			this.dialog = new PrintDialog(current, printServices.Rasterizer is IPdfRasterizer pdf ? new PrintPreview(pdf) : null);
		}

		return this.dialog;
	}
}
