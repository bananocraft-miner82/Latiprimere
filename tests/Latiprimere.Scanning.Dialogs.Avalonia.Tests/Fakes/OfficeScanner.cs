namespace Latiprimere.Scanning.Dialogs.Avalonia.Tests.Fakes;

/// <summary>
/// An in-memory scanner that records how it was asked to scan.
/// </summary>
internal sealed class OfficeScanner : IScanner
{
	/// <summary>
	/// Initialises a new instance of the <see cref="OfficeScanner"/> class.
	/// </summary>
	/// <param name="id">Its ID.</param>
	/// <param name="name">Its name.</param>
	public OfficeScanner(string id = "test:office", string name = "Office")
	{
		this.Info = new ScannerInfo { Id = id, Name = name };
	}

	/// <summary>Gets a glass that takes A4 and Letter, in grey and colour.</summary>
	public static ScanSourceCapabilities Glass { get; } = new ScanSourceCapabilities
	{
		MaximumWidthMillimeters  = 215.9,
		MaximumHeightMillimeters = 297,
		ColorModes               = [ScanColorMode.Grayscale, ScanColorMode.Color],
		Resolutions              = [600, 75, 300],
		Formats                  = [ScanFormat.Jpeg, ScanFormat.Pdf]
	};

	/// <summary>Gets a feeder that takes longer paper, and does less.</summary>
	public static ScanSourceCapabilities SheetFeeder { get; } = OfficeScanner.Glass with
	{
		MinimumWidthMillimeters  = 140,
		MinimumHeightMillimeters = 200,
		MaximumHeightMillimeters = 355.6,
		Resolutions              = [75, 300]
	};

	/// <inheritdoc/>
	public ScannerInfo Info { get; init; }

	/// <summary>Gets or sets what it can do.</summary>
	public ScannerCapabilities Capabilities { get; set; } = new ScannerCapabilities { Flatbed = OfficeScanner.Glass };

	/// <summary>Gets or sets what reading what it can do fails with, or <see langword="null"/>.</summary>
	public Exception? ReadFailure { get; set; }

	/// <summary>Gets what reading it waits for.</summary>
	public Task Answer { get; init; } = Task.CompletedTask;

	/// <summary>Gets the scans it starts, in order, or fails to; then small ones of a page.</summary>
	public Queue<object> Scans { get; } = new Queue<object>();

	/// <summary>Gets the options each scan was asked for with.</summary>
	public List<ScanOptions> Asked { get; } = new List<ScanOptions>();

	/// <inheritdoc/>
	public async Task<ScannerCapabilities> GetCapabilitiesAsync(CancellationToken cancellationToken = default)
	{
		await this.Answer.WaitAsync(cancellationToken);

		return this.ReadFailure is null ? this.Capabilities : throw this.ReadFailure;
	}

	/// <inheritdoc/>
	public Task<ScannerStatus> GetStatusAsync(CancellationToken cancellationToken = default)
	{
		throw new NotSupportedException();
	}

	/// <inheritdoc/>
	public Task<IScanJob> StartScanAsync(ScanOptions options, CancellationToken cancellationToken = default)
	{
		cancellationToken.ThrowIfCancellationRequested();
		this.Asked.Add(options);
		object next = this.Scans.Count > 0 ? this.Scans.Dequeue() : new OfficeScanJob();

		if (next is Exception failure)
		{
			return Task.FromException<IScanJob>(failure);
		}

		OfficeScanJob job = (OfficeScanJob)next;
		job.Options = options;

		return Task.FromResult<IScanJob>(job);
	}

	/// <inheritdoc/>
	public T? GetFeature<T>()
		where T : class
	{
		return this as T;
	}
}
