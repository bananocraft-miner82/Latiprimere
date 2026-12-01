namespace Latiprimere.HealthChecks.Tests.Fakes;

/// <summary>
/// A catalog that knows one printer, and reports any other as not found.
/// </summary>
internal sealed class OnePrinterCatalog : IPrinterCatalog
{
	private readonly StatusPrinter printer; // The printer it knows

	/// <summary>
	/// Initialises a new instance of the <see cref="OnePrinterCatalog"/> class.
	/// </summary>
	/// <param name="printer">The printer it knows.</param>
	public OnePrinterCatalog(StatusPrinter printer)
	{
		this.printer = printer;
	}

	/// <inheritdoc/>
	public Task<IReadOnlyList<PrinterInfo>> GetPrintersAsync(CancellationToken cancellationToken = default)
	{
		return Task.FromResult<IReadOnlyList<PrinterInfo>>([this.printer.Info]);
	}

	/// <inheritdoc/>
	public Task<IPrinter> GetPrinterAsync(string printerId, CancellationToken cancellationToken = default)
	{
		return printerId == this.printer.Info.Id
			? Task.FromResult<IPrinter>(this.printer)
			: Task.FromException<IPrinter>(PrinterNotFoundException.FromPrinterId(printerId));
	}

	/// <inheritdoc/>
	public Task<IPrinter?> GetDefaultPrinterAsync(CancellationToken cancellationToken = default)
	{
		return Task.FromResult<IPrinter?>(this.printer);
	}
}
