namespace Latiprimere.Demo.Tests.Fakes;

/// <summary>
/// A catalog of fake printers, with the skipped print systems, default and failures the test sets.
/// </summary>
internal sealed class FakePrinterCatalog : IPrinterCatalog, IDisposable
{
	/// <summary>Gets the printers, in the order listed.</summary>
	public List<FakePrinter> Printers { get; } = [];

	/// <summary>Gets the print systems the listing says it skipped.</summary>
	public List<SkippedPrintSystem> Skipped { get; } = [];

	/// <summary>Gets the IDs of printers listed but gone when looked up.</summary>
	public HashSet<string> Gone { get; } = [];

	/// <summary>Gets or sets the default printer's ID, or null for none.</summary>
	public string? DefaultPrinterId { get; set; }

	/// <summary>Gets or sets an exception listing throws, or null.</summary>
	public Exception? ListingFailure { get; set; }

	/// <summary>Gets how many times the printers were listed.</summary>
	public int ListingCount { get; private set; }

	/// <summary>Gets a value indicating whether it was disposed, which only its owner should do.</summary>
	public bool IsDisposed { get; private set; }

	/// <inheritdoc/>
	public void Dispose()
	{
		this.IsDisposed = true;
	}

	/// <inheritdoc/>
	public async Task<IReadOnlyList<PrinterInfo>> GetPrintersAsync(CancellationToken cancellationToken = default)
	{
		PrinterListing listing = await this.GetPrinterListingAsync(cancellationToken);

		return listing.Printers;
	}

	/// <inheritdoc/>
	public Task<PrinterListing> GetPrinterListingAsync(CancellationToken cancellationToken = default)
	{
		this.ListingCount++;

		if (this.ListingFailure != null)
		{
			throw this.ListingFailure;
		}

		return Task.FromResult(new PrinterListing
		{
			Printers = [.. this.Printers.Select(printer => printer.Info)],
			SkippedPrintSystems = [.. this.Skipped],
		});
	}

	/// <inheritdoc/>
	public Task<IPrinter> GetPrinterAsync(string printerId, CancellationToken cancellationToken = default)
	{
		FakePrinter? printer = this.Printers.Find(candidate => candidate.Info.Id == printerId);

		if (printer == null || this.Gone.Contains(printerId))
		{
			throw PrinterNotFoundException.FromPrinterId(printerId);
		}

		return Task.FromResult<IPrinter>(printer);
	}

	/// <inheritdoc/>
	public Task<IPrinter?> GetDefaultPrinterAsync(CancellationToken cancellationToken = default)
	{
		return Task.FromResult<IPrinter?>(this.Printers.Find(candidate => candidate.Info.Id == this.DefaultPrinterId));
	}
}
