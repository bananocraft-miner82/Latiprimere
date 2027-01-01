using Latiprimere.Demo.Scanning;
using Latiprimere.Demo.Settings;
using Latiprimere.Scanning;

namespace Latiprimere.Demo.Tests.Fakes;

/// <summary>
/// Scanning with the one scanner the test sets, or none, which is catalog and scanner in one.
/// </summary>
internal sealed class FakeScanServices : IScanServices, IScannerCatalog, IScanner
{
	/// <summary>The scanner's ID.</summary>
	public const string ScannerId = "escl:http://192.0.2.20/eSCL";

	/// <summary>Gets the settings a catalog was asked for with, in order.</summary>
	public List<ScanningSettings> Asked { get; } = [];

	/// <summary>Gets or sets what the settings are refused with, or null.</summary>
	public Exception? SettingsFailure { get; set; }

	/// <summary>Gets or sets what listing fails with, or null.</summary>
	public Exception? ListingFailure { get; set; }

	/// <summary>Gets or sets a value indicating whether there is a scanner.</summary>
	public bool HasScanner { get; set; } = true;

	/// <summary>Gets or sets what the scanner can do.</summary>
	public ScannerCapabilities Capabilities { get; set; } = new ScannerCapabilities
	{
		Flatbed = FakeScanServices.Place(297),
		Feeder = FakeScanServices.Place(356)
	};

	/// <summary>Gets or sets the scan it starts.</summary>
	public FakeScanJob Job { get; set; } = new FakeScanJob();

	/// <summary>Gets the options of each scan started.</summary>
	public List<ScanOptions> Started { get; } = [];

	/// <inheritdoc/>
	public ScannerInfo Info { get; } = new ScannerInfo { Id = FakeScanServices.ScannerId, Name = "Hall", ScanSystemName = "eSCL" };

	/// <inheritdoc/>
	public IScannerCatalog GetCatalog(ScanningSettings settings)
	{
		if (this.SettingsFailure != null)
		{
			throw this.SettingsFailure;
		}

		this.Asked.Add(settings);

		return this;
	}

	/// <inheritdoc/>
	public Task<ScannerListing> GetScannerListingAsync(CancellationToken cancellationToken = default)
	{
		return this.ListingFailure != null
			? Task.FromException<ScannerListing>(this.ListingFailure)
			: Task.FromResult(new ScannerListing { Scanners = this.HasScanner ? [this.Info] : [] });
	}

	/// <inheritdoc/>
	public async Task<IReadOnlyList<ScannerInfo>> GetScannersAsync(CancellationToken cancellationToken = default)
	{
		return (await this.GetScannerListingAsync(cancellationToken)).Scanners;
	}

	/// <inheritdoc/>
	public Task<IScanner> GetScannerAsync(string scannerId, CancellationToken cancellationToken = default)
	{
		return Task.FromResult<IScanner>(this);
	}

	/// <inheritdoc/>
	public Task<ScannerCapabilities> GetCapabilitiesAsync(CancellationToken cancellationToken = default)
	{
		return Task.FromResult(this.Capabilities);
	}

	/// <inheritdoc/>
	public Task<ScannerStatus> GetStatusAsync(CancellationToken cancellationToken = default)
	{
		return Task.FromResult(new ScannerStatus { ScannerId = this.Info.Id, State = ScannerState.Idle, FeederState = ScanFeederState.Loaded, Timestamp = DateTimeOffset.Now });
	}

	/// <inheritdoc/>
	public Task<IScanJob> StartScanAsync(ScanOptions options, CancellationToken cancellationToken = default)
	{
		this.Started.Add(options);

		return Task.FromResult<IScanJob>(this.Job);
	}

	/// <inheritdoc/>
	public T? GetFeature<T>()
		where T : class
	{
		return null;
	}

	/// <summary>
	/// Makes what the scanner does from one place.
	/// </summary>
	/// <param name="height">The longest it scans there, in millimetres.</param>
	/// <returns>What it does.</returns>
	private static ScanSourceCapabilities Place(double height)
	{
		return new ScanSourceCapabilities
		{
			MaximumWidthMillimeters = 216,
			MaximumHeightMillimeters = height,
			ColorModes = [ScanColorMode.Grayscale, ScanColorMode.Color],
			Resolutions = [300, 100],
			Formats = [ScanFormat.Jpeg]
		};
	}
}
