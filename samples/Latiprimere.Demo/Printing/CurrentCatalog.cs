namespace Latiprimere.Demo.Printing;

/// <summary>
/// The catalog the print services were last built with, whichever that is when asked: the demo rebuilds its print
/// systems when its settings change, while the outbox keeps the catalog it was made with.
/// </summary>
/// <param name="printServices">Latiprimere, built from the settings.</param>
internal sealed class CurrentCatalog(IPrintServices printServices) : IPrinterCatalog
{
	/// <inheritdoc/>
	public Task<IReadOnlyList<PrinterInfo>> GetPrintersAsync(CancellationToken cancellationToken = default)
	{
		return printServices.Catalog.GetPrintersAsync(cancellationToken);
	}

	/// <inheritdoc/>
	public Task<PrinterListing> GetPrinterListingAsync(CancellationToken cancellationToken = default)
	{
		return printServices.Catalog.GetPrinterListingAsync(cancellationToken);
	}

	/// <inheritdoc/>
	public Task<IPrinter> GetPrinterAsync(string printerId, CancellationToken cancellationToken = default)
	{
		return printServices.Catalog.GetPrinterAsync(printerId, cancellationToken);
	}

	/// <inheritdoc/>
	public Task<IPrinter?> GetDefaultPrinterAsync(CancellationToken cancellationToken = default)
	{
		return printServices.Catalog.GetDefaultPrinterAsync(cancellationToken);
	}
}
