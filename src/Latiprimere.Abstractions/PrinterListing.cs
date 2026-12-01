namespace Latiprimere;

/// <summary>
/// The printers found, with the print systems left out because they failed, from
/// <see cref="IPrinterCatalog.GetPrinterListingAsync"/>.
/// </summary>
public sealed record PrinterListing
{
	/// <summary>
	/// Gets the printers found, from every print system that answered. Empty if none has any, or every one failed.
	/// </summary>
	public required IReadOnlyList<PrinterInfo> Printers { get; init; }

	/// <summary>
	/// Gets the print systems left out because they failed, with why, so an application can say why printers it
	/// expects are missing. Empty if none failed.
	/// </summary>
	public IReadOnlyList<SkippedPrintSystem> SkippedPrintSystems { get; init; } = [];
}
