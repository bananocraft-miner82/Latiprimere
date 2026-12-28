namespace Latiprimere.Scanning.Tests.Fakes;

/// <summary>
/// An in-memory scanner that records how it was asked to scan. By default it has a glass and a feeder for both sides,
/// as an office scanner has, and the feeder does less than the glass.
/// </summary>
internal sealed class FakeScanner : IScanner
{
	/// <summary>
	/// Initialises a new instance of the <see cref="FakeScanner"/> class.
	/// </summary>
	/// <param name="id">The scanner's ID.</param>
	public FakeScanner(string id = "scanner-1")
	{
		this.Info = new ScannerInfo { Id = id, Name = "Test Scanner" };
	}

	/// <summary>Gets what the glass of the default scanner does.</summary>
	public static ScanSourceCapabilities Glass { get; } = new ScanSourceCapabilities
	{
		MinimumWidthMillimeters  = 10,
		MinimumHeightMillimeters = 10,
		MaximumWidthMillimeters  = 215.9,
		MaximumHeightMillimeters = 297,
		ColorModes               = [ScanColorMode.Grayscale, ScanColorMode.Color],
		Resolutions              = [75, 200, 300, 600, 1200],
		Formats                  = [ScanFormat.Jpeg, ScanFormat.Pdf]
	};

	/// <summary>Gets what the feeder of the default scanner does.</summary>
	public static ScanSourceCapabilities SheetFeeder { get; } = FakeScanner.Glass with { MaximumHeightMillimeters = 381, Resolutions = [75, 200, 300] };

	/// <inheritdoc/>
	public ScannerInfo Info { get; init; }

	/// <summary>Gets what it can do.</summary>
	public ScannerCapabilities Capabilities { get; init; } = new ScannerCapabilities
	{
		Flatbed      = FakeScanner.Glass,
		Feeder       = FakeScanner.SheetFeeder,
		FeederDuplex = FakeScanner.SheetFeeder
	};

	/// <summary>Gets its feeder's state.</summary>
	public ScanFeederState FeederState { get; init; } = ScanFeederState.Empty;

	/// <summary>Gets an exception starting a scan throws.</summary>
	public Exception? StartFailure { get; init; }

	/// <summary>Gets the scan it starts.</summary>
	public FakeScanJob Job { get; init; } = new FakeScanJob();

	/// <summary>Gets the options each scan was started with.</summary>
	public List<ScanOptions> Started { get; } = new List<ScanOptions>();

	/// <summary>Gets how many times its status was read.</summary>
	public int StatusReads { get; private set; }

	/// <inheritdoc/>
	public Task<ScannerCapabilities> GetCapabilitiesAsync(CancellationToken cancellationToken = default)
	{
		cancellationToken.ThrowIfCancellationRequested();

		return Task.FromResult(this.Capabilities);
	}

	/// <inheritdoc/>
	public Task<ScannerStatus> GetStatusAsync(CancellationToken cancellationToken = default)
	{
		this.StatusReads++;

		return Task.FromResult(new ScannerStatus
		{
			ScannerId   = this.Info.Id,
			State       = ScannerState.Idle,
			FeederState = this.FeederState,
			Timestamp   = DateTimeOffset.UnixEpoch
		});
	}

	/// <inheritdoc/>
	public Task<IScanJob> StartScanAsync(ScanOptions options, CancellationToken cancellationToken = default)
	{
		if (this.StartFailure is not null)
		{
			return Task.FromException<IScanJob>(this.StartFailure);
		}

		this.Started.Add(options);
		this.Job.Options = options;

		return Task.FromResult<IScanJob>(this.Job);
	}

	/// <inheritdoc/>
	public T? GetFeature<T>()
		where T : class
	{
		return this as T;
	}
}
