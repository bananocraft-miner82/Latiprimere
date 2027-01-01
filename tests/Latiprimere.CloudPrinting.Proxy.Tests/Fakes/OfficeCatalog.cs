namespace Latiprimere.CloudPrinting.Proxy.Tests.Fakes;

/// <summary>
/// The printers of an office.
/// </summary>
internal sealed class OfficeCatalog : IPrinterCatalog
{
	private readonly OfficePrinter[] printers;  // The printers

	/// <summary>
	/// Initialises a new instance of the <see cref="OfficeCatalog"/> class.
	/// </summary>
	/// <param name="printers">The printers.</param>
	internal OfficeCatalog(params OfficePrinter[] printers)
	{
		this.printers = printers;
	}

	/// <summary>
	/// Gets how often a printer was looked up.
	/// </summary>
	internal int Lookups { get; private set; }

	/// <summary>
	/// Gets or sets what is given for a printer that is looked up, if not the printer itself.
	/// </summary>
	internal Func<OfficePrinter, IPrinter>? Find { get; set; }

	/// <inheritdoc/>
	public Task<IReadOnlyList<PrinterInfo>> GetPrintersAsync(CancellationToken cancellationToken = default)
	{
		return Task.FromResult<IReadOnlyList<PrinterInfo>>(this.printers.Select(printer => printer.Info).ToList());
	}

	/// <inheritdoc/>
	public Task<IPrinter> GetPrinterAsync(string printerId, CancellationToken cancellationToken = default)
	{
		OfficePrinter printer = this.printers.FirstOrDefault(candidate => candidate.Info.Id == printerId) ?? throw PrinterNotFoundException.FromPrinterId(printerId);
		printer.ThrowIfOff();
		this.Lookups++;

		return Task.FromResult(this.Find?.Invoke(printer) ?? printer);
	}

	/// <inheritdoc/>
	public Task<IPrinter?> GetDefaultPrinterAsync(CancellationToken cancellationToken = default)
	{
		return Task.FromResult<IPrinter?>(null);
	}
}
