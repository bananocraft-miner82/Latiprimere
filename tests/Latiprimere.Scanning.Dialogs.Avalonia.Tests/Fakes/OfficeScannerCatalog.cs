namespace Latiprimere.Scanning.Dialogs.Avalonia.Tests.Fakes;

/// <summary>
/// An in-memory catalog, whose search can be held up, miss scanners or fail.
/// </summary>
/// <param name="scanners">The scanners there are.</param>
internal sealed class OfficeScannerCatalog(params OfficeScanner[] scanners) : IScannerCatalog
{
	/// <summary>Gets or sets what a search waits for.</summary>
	public Task Search { get; set; } = Task.CompletedTask;

	/// <summary>Gets or sets what a search fails with, or <see langword="null"/>.</summary>
	public Exception? SearchFailure { get; set; }

	/// <summary>Gets the IDs of scanners a search misses, though they can be had by ID.</summary>
	public HashSet<string> Missed { get; } = new HashSet<string>(StringComparer.Ordinal);

	/// <summary>Gets or sets the scan systems that failed.</summary>
	public IReadOnlyList<SkippedScanSystem> Skipped { get; set; } = [];

	/// <summary>Gets how many searches there were.</summary>
	public int Searches { get; private set; }

	/// <inheritdoc/>
	public async Task<IReadOnlyList<ScannerInfo>> GetScannersAsync(CancellationToken cancellationToken = default)
	{
		return (await this.GetScannerListingAsync(cancellationToken)).Scanners;
	}

	/// <inheritdoc/>
	public async Task<ScannerListing> GetScannerListingAsync(CancellationToken cancellationToken = default)
	{
		this.Searches++;
		await this.Search.WaitAsync(cancellationToken);

		if (this.SearchFailure is not null)
		{
			throw this.SearchFailure;
		}

		return new ScannerListing
		{
			Scanners           = [.. scanners.Select(scanner => scanner.Info).Where(info => !this.Missed.Contains(info.Id))],
			SkippedScanSystems = this.Skipped
		};
	}

	/// <inheritdoc/>
	public Task<IScanner> GetScannerAsync(string scannerId, CancellationToken cancellationToken = default)
	{
		IScanner? found = scanners.FirstOrDefault(scanner => scanner.Info.Id == scannerId);

		return found is null
			? Task.FromException<IScanner>(new ScannerNotFoundException($"There is no {scannerId}."))
			: Task.FromResult(found);
	}
}
