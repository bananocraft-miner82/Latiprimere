namespace Latiprimere.Scanning.Tests.Fakes;

/// <summary>
/// An in-memory scan system with a fixed set of scanners.
/// </summary>
internal sealed class FakeScanSystem : IScanSystem
{
	private readonly List<FakeScanner> scanners; // Scanners this scan system reports
	private readonly TaskCompletionSource listingStarted =
		new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously); // Completes when listing starts

	/// <summary>
	/// Initialises a new instance of the <see cref="FakeScanSystem"/> class.
	/// </summary>
	/// <param name="name">The scan system's name.</param>
	/// <param name="scanners">The scanners it reports.</param>
	public FakeScanSystem(string name, params FakeScanner[] scanners)
	{
		this.Name = name;
		this.scanners = scanners.ToList();
	}

	/// <inheritdoc/>
	public string Name { get; }

	/// <inheritdoc/>
	public bool IsSupported { get; init; } = true;

	/// <summary>Gets the number of times it has been asked for anything.</summary>
	public int RequestCount { get; private set; }

	/// <summary>Gets an exception every lookup throws, as an unreachable scan system would.</summary>
	public Exception? FailureToThrow { get; init; }

	/// <summary>Gets a task listing waits for before answering, as a slow scan system would; none by default.</summary>
	public Task? ListingGate { get; init; }

	/// <summary>Gets a task that completes when listing starts.</summary>
	public Task ListingStarted
	{
		get
		{
			return this.listingStarted.Task;
		}
	}

	/// <inheritdoc/>
	public async Task<IReadOnlyList<ScannerInfo>> GetScannersAsync(CancellationToken cancellationToken = default)
	{
		this.RequestCount++;
		this.listingStarted.TrySetResult();

		if (this.ListingGate is not null)
		{
			await this.ListingGate.WaitAsync(cancellationToken);
		}

		return this.FailureToThrow is null ? this.scanners.Select(scanner => scanner.Info).ToList() : throw this.FailureToThrow;
	}

	/// <inheritdoc/>
	public Task<IScanner?> FindScannerAsync(string scannerId, CancellationToken cancellationToken = default)
	{
		this.RequestCount++;

		return this.FailureToThrow is null
			? Task.FromResult<IScanner?>(this.scanners.FirstOrDefault(scanner => scanner.Info.Id == scannerId))
			: Task.FromException<IScanner?>(this.FailureToThrow);
	}

	/// <summary>
	/// Does nothing: the fake holds no resources.
	/// </summary>
	public void Dispose()
	{
	}
}
