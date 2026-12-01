namespace Latiprimere.Abstractions.Tests.Fakes;

/// <summary>
/// A catalog of an application's own that implements only what it must, to check the default implementations.
/// </summary>
internal sealed class MinimalCatalog : IPrinterCatalog
{
	/// <summary>Gets or sets the printers it lists.</summary>
	public IReadOnlyList<PrinterInfo> Printers { get; set; } = [];

	/// <summary>Gets or sets what listing throws, if anything.</summary>
	public Exception? Failure { get; set; }

	/// <inheritdoc/>
	public Task<IReadOnlyList<PrinterInfo>> GetPrintersAsync(CancellationToken cancellationToken = default)
	{
		return this.Failure is null ? Task.FromResult(this.Printers) : Task.FromException<IReadOnlyList<PrinterInfo>>(this.Failure);
	}

	/// <inheritdoc/>
	public Task<IPrinter> GetPrinterAsync(string printerId, CancellationToken cancellationToken = default)
	{
		throw new NotImplementedException();
	}

	/// <inheritdoc/>
	public Task<IPrinter?> GetDefaultPrinterAsync(CancellationToken cancellationToken = default)
	{
		throw new NotImplementedException();
	}
}
