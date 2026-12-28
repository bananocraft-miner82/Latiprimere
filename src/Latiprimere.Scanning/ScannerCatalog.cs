using System.Diagnostics;
using System.Runtime.ExceptionServices;
using Latiprimere.Scanning.Resources;
using Latiprimere.Scanning.Telemetry;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Latiprimere.Scanning;

/// <summary>
/// Finds scanners across every scan system supported on the current platform.
/// </summary>
/// <remarks>
/// <para>
/// Scan systems are supplied by Latiprimere's scanning adapters. Those that report themselves as unsupported on the
/// current platform are ignored. When several are supported, their scanners are combined, and one that fails while
/// listing scanners is skipped with a logged warning, so it doesn't hide the scanners of the others. The call fails
/// only if every scan system fails.
/// </para>
/// <para>
/// The scanners it returns are its own, around the scan system's. They fill in what <see cref="ScanOptions"/> leave to
/// the scanner, and refuse with <see cref="NotSupportedException"/> what the scanner can't do, before it starts. Reach
/// what a scan system's scanner offers beyond <see cref="IScanner"/> with <see cref="IScanner.GetFeature{T}"/>, not a
/// cast.
/// </para>
/// <para>
/// The catalog doesn't own the scan systems it is given and never disposes them. A dependency injection container
/// disposes the ones it created; an application that created them itself disposes them itself, after it has finished
/// with the catalog.
/// </para>
/// </remarks>
public sealed partial class ScannerCatalog : IScannerCatalog
{
	private readonly List<IScanSystem> scanSystems; // Scan systems supported on this platform
	private readonly ILogger<ScannerCatalog> logger; // Diagnostic logger

	/// <summary>
	/// Initialises a new instance of the <see cref="ScannerCatalog"/> class.
	/// </summary>
	/// <param name="scanSystems">The scan systems registered by scanning adapters.</param>
	/// <param name="logger">The diagnostic logger, or <see langword="null"/> to disable logging.</param>
	/// <exception cref="ArgumentNullException"><paramref name="scanSystems"/> is <see langword="null"/>.</exception>
	public ScannerCatalog(IEnumerable<IScanSystem> scanSystems, ILogger<ScannerCatalog>? logger = null)
	{
		// Validate the arguments, falling back to a logger that discards everything
		ArgumentNullException.ThrowIfNull(scanSystems);
		this.logger = logger ?? NullLogger<ScannerCatalog>.Instance;

		// Keep only the scan systems that can run on this platform
		this.scanSystems = scanSystems.Where(scanSystem => scanSystem.IsSupported).ToList();

		this.LogAvailableScanSystems();
	}

	/// <inheritdoc/>
	/// <remarks>
	/// A scan system that fails is skipped and a warning is logged. If every scan system fails, the single failure is
	/// rethrown, or, when there are several, a <see cref="ScanException"/> wrapping them in an
	/// <see cref="AggregateException"/> is thrown.
	/// </remarks>
	public Task<IReadOnlyList<ScannerInfo>> GetScannersAsync(CancellationToken cancellationToken = default)
	{
		return ScanTelemetry.TrackAsync
		(
			ScanTelemetry.ListSpan,
			null,
			null,
			async activity =>
			{
				ScannerListing listing = await this.ListAsync(cancellationToken).ConfigureAwait(false);
				this.ThrowIfEveryScanSystemFailed(listing.SkippedScanSystems);

				return listing.Scanners;
			},
			cancellationToken
		);
	}

	/// <inheritdoc/>
	/// <remarks>
	/// A scan system that fails is skipped, a warning is logged, and it is listed in
	/// <see cref="ScannerListing.SkippedScanSystems"/>. A failure that isn't a <see cref="ScanException"/>, such as a
	/// network error, is given as one, with it as the inner exception.
	/// </remarks>
	public Task<ScannerListing> GetScannerListingAsync(CancellationToken cancellationToken = default)
	{
		return ScanTelemetry.TrackAsync(ScanTelemetry.ListSpan, null, null, activity => this.ListAsync(cancellationToken), cancellationToken);
	}

	/// <inheritdoc/>
	/// <remarks>
	/// A scanner identifier belongs to one scan system, so a failure while looking it up is not skipped.
	/// </remarks>
	public Task<IScanner> GetScannerAsync(string scannerId, CancellationToken cancellationToken = default)
	{
		// Validate the request before asking any scan system
		ArgumentException.ThrowIfNullOrWhiteSpace(scannerId);

		return ScanTelemetry.TrackAsync
		(
			ScanTelemetry.GetScannerSpan,
			null,
			scannerId,
			activity => this.FindScannerAsync(scannerId, activity, cancellationToken),
			cancellationToken
		);
	}

	/// <summary>
	/// Lists every scan system's scanners at once, skipping those that fail.
	/// </summary>
	/// <param name="cancellationToken">A token to cancel the listing.</param>
	/// <returns>The scanners, and the scan systems skipped.</returns>
	/// <exception cref="ScanSystemUnavailableException">No supported scan system is available.</exception>
	private async Task<ScannerListing> ListAsync(CancellationToken cancellationToken)
	{
		this.EnsureScanSystemAvailable();

		// Ask every scan system at once, so listing takes as long as the slowest rather than all of them added up
		(IReadOnlyList<ScannerInfo>? Scanners, ScanException? Failure)[] results = await Task
			.WhenAll(this.scanSystems.Select(scanSystem => ScannerCatalog.ListScannersAsync(scanSystem, cancellationToken)).ToList())
			.ConfigureAwait(false);

		// Combine the scanners from every scan system that answered, in the order they were registered, each named with
		// its scan system, replacing any name a scan system gave
		List<ScannerInfo> scanners = new List<ScannerInfo>();
		List<SkippedScanSystem> skipped = new List<SkippedScanSystem>();

		for (int index = 0; index < results.Length; index++)
		{
			string scanSystemName = this.scanSystems[index].Name;

			if (results[index].Failure is ScanException failure)
			{
				ScannerCatalog.LogScanSystemSkipped(this.logger, scanSystemName, failure);
				ScanTelemetry.RecordSkipped(scanSystemName, failure);
				skipped.Add(new SkippedScanSystem { ScanSystemName = scanSystemName, Exception = failure });

				continue;
			}

			foreach (ScannerInfo scanner in results[index].Scanners ?? [])
			{
				scanners.Add(scanner with { ScanSystemName = scanSystemName });
			}
		}

		return new ScannerListing { Scanners = scanners, SkippedScanSystems = skipped };
	}

	/// <summary>
	/// Lists one scan system's scanners, catching its failure so the others' scanners are still returned.
	/// </summary>
	/// <param name="scanSystem">The scan system.</param>
	/// <param name="cancellationToken">A token to cancel the listing.</param>
	/// <returns>Its scanners, or its failure.</returns>
	/// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled.</exception>
	private static async Task<(IReadOnlyList<ScannerInfo>? Scanners, ScanException? Failure)> ListScannersAsync
	(
		IScanSystem       scanSystem,
		CancellationToken cancellationToken
	)
	{
		try
		{
			return (await scanSystem.GetScannersAsync(cancellationToken).ConfigureAwait(false), null);
		}
		catch (ScanException exception)
		{
			return (null, exception);
		}
		catch (Exception exception) when (CatalogFailures.IsFailureOfSurroundings(exception, cancellationToken))
		{
			// A failure of its surroundings, such as a network that can't take multicast, mustn't lose the others'
			// scanners either
			return (null, new ScanException(ExceptionMessages.FormatScanSystemFailed(scanSystem.Name, exception.Message), exception));
		}
	}

	/// <summary>
	/// Asks each scan system in turn for a scanner, until one knows it.
	/// </summary>
	/// <param name="scannerId">The scanner's ID.</param>
	/// <param name="activity">The span, given the scan system that knows it, or <see langword="null"/>.</param>
	/// <param name="cancellationToken">A token to cancel the lookup.</param>
	/// <returns>The catalog's scanner.</returns>
	/// <exception cref="ScannerNotFoundException">No scan system knows it.</exception>
	/// <exception cref="ScanSystemUnavailableException">No supported scan system is available.</exception>
	private async Task<IScanner> FindScannerAsync(string scannerId, Activity? activity, CancellationToken cancellationToken)
	{
		this.EnsureScanSystemAvailable();

		foreach (IScanSystem scanSystem in this.scanSystems)
		{
			IScanner? scanner = await scanSystem.FindScannerAsync(scannerId, cancellationToken).ConfigureAwait(false);

			if (scanner is not null)
			{
				activity?.SetTag(ScanTelemetry.ScanSystemTag, scanSystem.Name);

				return new CatalogScanner(scanner, scanSystem.Name);
			}
		}

		// Report a missing scanner with its identifier so callers can show it
		throw ScannerNotFoundException.FromScannerId(scannerId);
	}

	/// <summary>
	/// Logs that a scan system is available and will be used.
	/// </summary>
	/// <param name="logger">The logger to write to.</param>
	/// <param name="scanSystemName">The name of the scan system.</param>
	[LoggerMessage(Level = LogLevel.Debug, Message = "Scan system {ScanSystemName} is available.")]
	private static partial void LogScanSystemAvailable(ILogger logger, string scanSystemName);

	/// <summary>
	/// Logs that no supported scan system is available.
	/// </summary>
	/// <param name="logger">The logger to write to.</param>
	[LoggerMessage(Level = LogLevel.Warning, Message = "No supported scan system is available on this platform.")]
	private static partial void LogNoScanSystemAvailable(ILogger logger);

	/// <summary>
	/// Logs that a scan system failed and was skipped.
	/// </summary>
	/// <param name="logger">The logger to write to.</param>
	/// <param name="scanSystemName">The name of the scan system.</param>
	/// <param name="exception">The failure.</param>
	[LoggerMessage(Level = LogLevel.Warning, Message = "Scan system {ScanSystemName} failed and was skipped.")]
	private static partial void LogScanSystemSkipped(ILogger logger, string scanSystemName, Exception exception);

	/// <summary>
	/// Logs which scan systems the catalog will use.
	/// </summary>
	private void LogAvailableScanSystems()
	{
		// Warn once at construction if scanning cannot work, rather than on every call
		if (this.scanSystems.Count == 0)
		{
			ScannerCatalog.LogNoScanSystemAvailable(this.logger);
		}

		foreach (IScanSystem scanSystem in this.scanSystems)
		{
			ScannerCatalog.LogScanSystemAvailable(this.logger, scanSystem.Name);
		}
	}

	/// <summary>
	/// Throws if every scan system failed, so callers never mistake a total failure for "no scanners".
	/// </summary>
	/// <param name="failures">The failures recorded during the call.</param>
	/// <exception cref="ScanException">Every scan system failed.</exception>
	private void ThrowIfEveryScanSystemFailed(IReadOnlyList<SkippedScanSystem> failures)
	{
		if (failures.Count < this.scanSystems.Count)
		{
			return;
		}

		// A single failure is rethrown as it was, keeping its stack trace and native error code
		if (failures.Count == 1)
		{
			ExceptionDispatchInfo.Throw(failures[0].Exception);
		}

		throw new ScanException(ExceptionMessages.AllScanSystemsFailed, new AggregateException(failures.Select(failure => failure.Exception)));
	}

	/// <summary>
	/// Ensures at least one scan system is available.
	/// </summary>
	/// <exception cref="ScanSystemUnavailableException">No supported scan system is available.</exception>
	private void EnsureScanSystemAvailable()
	{
		if (this.scanSystems.Count == 0)
		{
			throw new ScanSystemUnavailableException();
		}
	}
}
