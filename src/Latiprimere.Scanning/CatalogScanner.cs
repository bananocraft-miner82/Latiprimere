using System.Diagnostics;
using Latiprimere.Scanning.Telemetry;

namespace Latiprimere.Scanning;

/// <summary>
/// The catalog's own scanner, around a scan system's: one place for what holds for every scanner, whichever scan
/// system it is from (ADR 0091, S2).
/// </summary>
/// <remarks>
/// It settles a scan's options against what the scanner can do, wraps the scans it returns, and records spans and
/// metrics. Everything else is the scan system's scanner's.
/// </remarks>
internal sealed class CatalogScanner : IScanner
{
	private readonly IScanner scanner;      // The scan system's scanner
	private readonly string scanSystemName; // Its scan system, as telemetry names it

	/// <summary>
	/// Initialises a new instance of the <see cref="CatalogScanner"/> class.
	/// </summary>
	/// <param name="scanner">The scan system's scanner.</param>
	/// <param name="scanSystemName">Its scan system's name.</param>
	internal CatalogScanner(IScanner scanner, string scanSystemName)
	{
		this.scanner = scanner;
		this.scanSystemName = scanSystemName;

		// The catalog's name replaces any a scan system gave, so a scan system can't claim to be another
		this.Info = scanner.Info with { ScanSystemName = scanSystemName };
	}

	/// <inheritdoc/>
	/// <remarks>It names the scanner's scan system, in <see cref="ScannerInfo.ScanSystemName"/>.</remarks>
	public ScannerInfo Info { get; }

	/// <inheritdoc/>
	public Task<ScannerCapabilities> GetCapabilitiesAsync(CancellationToken cancellationToken = default)
	{
		return ScanTelemetry.TrackAsync
		(
			ScanTelemetry.GetCapabilitiesSpan,
			this.scanSystemName,
			this.Info.Id,
			activity => this.scanner.GetCapabilitiesAsync(cancellationToken),
			cancellationToken
		);
	}

	/// <inheritdoc/>
	public Task<ScannerStatus> GetStatusAsync(CancellationToken cancellationToken = default)
	{
		return this.scanner.GetStatusAsync(cancellationToken);
	}

	/// <inheritdoc/>
	/// <remarks>
	/// The scanner's capabilities are read first, and its status too when it has both a glass and a feeder and
	/// <see cref="ScanOptions.Source"/> is <see cref="ScanSource.Automatic"/>.
	/// </remarks>
	public async Task<IScanJob> StartScanAsync(ScanOptions options, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(options);

		long startTimestamp = Stopwatch.GetTimestamp();

		try
		{
			IScanJob job = await ScanTelemetry.TrackAsync
			(
				ScanTelemetry.StartSpan,
				this.scanSystemName,
				this.Info.Id,
				activity => this.StartSettledAsync(options, activity, cancellationToken),
				cancellationToken
			).ConfigureAwait(false);

			ScanTelemetry.RecordStart(startTimestamp, this.scanSystemName, null);

			return job;
		}
		catch (Exception exception) when (!CatalogFailures.IsCanceledByCaller(exception, cancellationToken))
		{
			// Recorded and thrown on as it was; the caller's cancellation isn't a failure, and isn't measured
			ScanTelemetry.RecordStart(startTimestamp, this.scanSystemName, exception);

			throw;
		}
	}

	/// <inheritdoc/>
	public T? GetFeature<T>()
		where T : class
	{
		// This one for IScanner itself, so the checks here are never skipped; the scan system's for its own interfaces
		return this as T ?? this.scanner.GetFeature<T>();
	}

	/// <summary>
	/// Settles the options, then starts the scan.
	/// </summary>
	/// <param name="options">The options asked for.</param>
	/// <param name="activity">The span, given what the scan is, or <see langword="null"/>.</param>
	/// <param name="cancellationToken">A token to cancel starting it.</param>
	/// <returns>The catalog's scan.</returns>
	private async Task<IScanJob> StartSettledAsync(ScanOptions options, Activity? activity, CancellationToken cancellationToken)
	{
		ScannerCapabilities capabilities = await this.scanner.GetCapabilitiesAsync(cancellationToken).ConfigureAwait(false);

		// Only worth asking when it decides something
		ScanFeederState feederState = ScanOptionSettling.NeedsFeederState(options, capabilities)
			? (await this.scanner.GetStatusAsync(cancellationToken).ConfigureAwait(false)).FeederState
			: ScanFeederState.Unknown;

		ScanOptions settled = ScanOptionSettling.Settle(this.Info.Id, options, capabilities, feederState);
		activity?.SetTag(ScanTelemetry.SourceTag, ScanTelemetry.ToTagValue(settled.Source));
		activity?.SetTag(ScanTelemetry.FormatTag, ScanTelemetry.ToTagValue(settled.Format));

		IScanJob job = await this.scanner.StartScanAsync(settled, cancellationToken).ConfigureAwait(false);
		activity?.SetTag(ScanTelemetry.JobIdTag, job.Id);

		return new CatalogScanJob(job, this.scanSystemName);
	}
}
