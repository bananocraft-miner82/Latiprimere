using Latiprimere.FakeEsclScanner;
using Latiprimere.Scanning;
using Latiprimere.Scanning.Escl;
using Microsoft.Extensions.DependencyInjection;

namespace Latiprimere.EndToEnd.Support;

/// <summary>
/// Starts scripted eSCL scanners for scenarios, and builds catalogs that reach them (ADR 0091).
/// </summary>
public static class FakeScanners
{
	/// <summary>
	/// Starts a fake scanner and notes where it is.
	/// </summary>
	/// <param name="context">The scenario.</param>
	/// <param name="options">How to set it up, or <see langword="null"/> for an office scanner with a feeder.</param>
	/// <returns>The running scanner. The caller disposes it.</returns>
	public static async Task<FakeScanner> StartAsync(ScenarioContext context, FakeScannerOptions? options = null)
	{
		ArgumentNullException.ThrowIfNull(context);

		FakeScanner scanner = await FakeScanner.StartAsync(options, context.CancellationToken);
		context.Note($"Fake scanner at {scanner.ScannerUri}");

		return scanner;
	}

	/// <summary>
	/// Registers scanning as an application does, with only this scanner configured and mDNS discovery off.
	/// </summary>
	/// <param name="scannerUri">The scanner's URI.</param>
	/// <param name="configure">Changes other options, or <see langword="null"/>.</param>
	/// <returns>The services, with the catalog. The caller disposes them.</returns>
	public static ServiceProvider CreateServices(Uri scannerUri, Action<EsclOptions>? configure = null)
	{
		ServiceCollection services = new ServiceCollection();

		services.AddLatiprimereScanning();
		services.AddLatiprimereEscl
		(
			options =>
			{
				options.EnableDiscovery = false;
				options.ScannerUris.Add(scannerUri);
				configure?.Invoke(options);
			}
		);

		return services.BuildServiceProvider();
	}

	/// <summary>
	/// Finds the one scanner a catalog has.
	/// </summary>
	/// <param name="context">The scenario.</param>
	/// <param name="services">The services, with the catalog.</param>
	/// <returns>The scanner.</returns>
	public static async Task<IScanner> GetOnlyScannerAsync(ScenarioContext context, IServiceProvider services)
	{
		ArgumentNullException.ThrowIfNull(context);

		IScannerCatalog catalog = services.GetRequiredService<IScannerCatalog>();
		IReadOnlyList<ScannerInfo> scanners = await catalog.GetScannersAsync(context.CancellationToken);

		context.RequireEqual("the catalog lists the scanner", 1, scanners.Count);
		context.Note($"{scanners[0].Name} ({scanners[0].Id})");

		return await catalog.GetScannerAsync(scanners[0].Id, context.CancellationToken);
	}

	/// <summary>
	/// Keeps every request the scanner received as evidence.
	/// </summary>
	/// <param name="context">The scenario.</param>
	/// <param name="scanner">The scanner.</param>
	/// <returns>A task that completes when the file is written.</returns>
	public static Task SaveRequestsAsync(ScenarioContext context, FakeScanner scanner)
	{
		ArgumentNullException.ThrowIfNull(context);
		ArgumentNullException.ThrowIfNull(scanner);

		return context.SaveEvidenceAsync
		(
			"scan-requests.txt",
			scanner.Requests.Select(request => $"{request.Method} {request.Path} -> {request.HttpStatus} {request.Settings}"),
			"Every request the fake scanner received"
		);
	}
}
