using Latiprimere.Demo.Settings;
using Latiprimere.Rendering;

namespace Latiprimere.Demo.Printing;

/// <summary>
/// Latiprimere as the demo has it set up: its print systems, registered as the settings say, in a container of their
/// own, built again whenever the settings change (ADR 0068, D9).
/// </summary>
internal interface IPrintServices
{
	/// <summary>
	/// Occurs after the print systems were built again, so pages read their printers again.
	/// </summary>
	event EventHandler? Changed;

	/// <summary>
	/// Gets the printer catalog of the print systems built last.
	/// </summary>
	/// <exception cref="InvalidOperationException">The settings haven't been applied yet.</exception>
	IPrinterCatalog Catalog { get; }

	/// <summary>
	/// Gets the PDF rasteriser the print systems built last use, for previews: the one applications get, or null when
	/// PDFium is turned off or the settings haven't been applied yet.
	/// </summary>
	IPdfRasterizer? Rasterizer { get; }

	/// <summary>
	/// Builds the print systems the settings ask for, replacing and disposing any built before.
	/// </summary>
	/// <param name="settings">The settings to build them from.</param>
	/// <param name="cancellationToken">Cancels the change, as long as the new print systems aren't in use yet.</param>
	/// <returns>A task that completes once the new print systems are in use and the old ones disposed.</returns>
	Task ApplyAsync(DemoSettings settings, CancellationToken cancellationToken);
}
