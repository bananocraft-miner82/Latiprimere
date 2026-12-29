namespace Latiprimere.Dialogs.Avalonia.Tests.Fakes;

/// <summary>
/// A catalog of the printers given, whose search can be held.
/// </summary>
/// <param name="printers">The printers.</param>
internal sealed class OfficeCatalog(params OfficePrinter[] printers) : IPrinterCatalog
{
	/// <summary>Gets or sets what the search waits for, or <see langword="null"/>.</summary>
	public Task? Searching { get; set; }

	/// <summary>Gets or sets what finding the default printer waits for, or <see langword="null"/> for nothing.</summary>
	public Task? FindingDefault { get; set; }

	/// <summary>Gets or sets what looking up a printer or searching fails with, or <see langword="null"/>.</summary>
	public Exception? Failure { get; set; }

	/// <summary>Gets the IDs the search misses, though the printers can be looked up.</summary>
	public HashSet<string> Missed { get; } = [];

	/// <summary>Gets the print systems the search leaves out.</summary>
	public IReadOnlyList<SkippedPrintSystem> Skipped { get; init; } = [];

	/// <inheritdoc/>
	public Task<IReadOnlyList<PrinterInfo>> GetPrintersAsync(CancellationToken cancellationToken = default)
	{
		throw new NotSupportedException();
	}

	/// <inheritdoc/>
	public async Task<PrinterListing> GetPrinterListingAsync(CancellationToken cancellationToken = default)
	{
		if (this.Searching is not null)
		{
			await this.Searching.WaitAsync(cancellationToken);
		}

		this.ThrowIfFailing();

		return new PrinterListing
		{
			Printers = [.. printers.Select(printer => printer.Info).Where(info => !this.Missed.Contains(info.Id))],
			SkippedPrintSystems = this.Skipped
		};
	}

	/// <inheritdoc/>
	public async Task<IPrinter> GetPrinterAsync(string printerId, CancellationToken cancellationToken = default)
	{
		await Task.Yield();
		this.ThrowIfFailing();

		return printers.FirstOrDefault(printer => printer.Info.Id == printerId) ?? throw PrinterNotFoundException.FromPrinterId(printerId);
	}

	/// <inheritdoc/>
	public async Task<IPrinter?> GetDefaultPrinterAsync(CancellationToken cancellationToken = default)
	{
		await Task.Yield();

		if (this.FindingDefault is not null)
		{
			await this.FindingDefault.WaitAsync(cancellationToken);
		}

		this.ThrowIfFailing();

		return printers.FirstOrDefault(printer => printer.Info.IsDefault);
	}

	/// <summary>Fails, if it is to.</summary>
	private void ThrowIfFailing()
	{
		if (this.Failure is not null)
		{
			throw this.Failure;
		}
	}
}
