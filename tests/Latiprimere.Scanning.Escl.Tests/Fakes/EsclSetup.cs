using Latiprimere.FakeEsclScanner;
using Latiprimere.Scanning.Escl.Discovery;
using Latiprimere.Testing.Fakes;
using Xunit;

namespace Latiprimere.Scanning.Escl.Tests.Fakes;

/// <summary>
/// A scan system in a catalog, as an application has it, but with short waits and a scripted search of the network.
/// </summary>
internal sealed class EsclSetup : IDisposable
{
	/// <summary>
	/// Initialises a new instance of the <see cref="EsclSetup"/> class.
	/// </summary>
	/// <param name="options">The application's options.</param>
	/// <param name="timings">The waits, or <see langword="null"/> for short ones.</param>
	public EsclSetup(EsclOptions options, EsclTimings? timings = null)
	{
		EsclAccess access = new EsclAccess(options);

		this.Client = new EsclClient(access, options.ConnectTimeout, timings ?? EsclSetup.QuickTimings, TimeProvider.System);

		EsclContext context = new EsclContext
		{
			Client = this.Client,
			Logger = EsclLog.CreateLogger(this.Logs)
		};

		this.System = new EsclScanSystem(context, access, this.Discovery, options);
		this.Catalog = new ScannerCatalog([this.System]);
	}

	/// <summary>Gets waits short enough for tests, and long enough for a slow machine.</summary>
	public static EsclTimings QuickTimings { get; } = new EsclTimings
	{
		RetryInterval = TimeSpan.FromMilliseconds(10),
		EndInterval   = TimeSpan.FromMilliseconds(20),
		EndTimeout    = TimeSpan.FromMilliseconds(300)
	};

	/// <summary>Gets the client.</summary>
	public EsclClient Client { get; }

	/// <summary>Gets the network.</summary>
	public ScriptedDiscovery Discovery { get; } = new ScriptedDiscovery();

	/// <summary>Gets what is logged.</summary>
	public RecordingLoggerFactory Logs { get; } = new RecordingLoggerFactory();

	/// <summary>Gets the scan system.</summary>
	public EsclScanSystem System { get; }

	/// <summary>Gets the catalog it is in.</summary>
	public ScannerCatalog Catalog { get; }

	/// <summary>
	/// Sets up a scan system for one fake scanner, configured by its address.
	/// </summary>
	/// <param name="scanner">The scanner.</param>
	/// <param name="timings">The waits, or <see langword="null"/> for short ones.</param>
	/// <param name="configure">Changes the options.</param>
	/// <returns>The setup.</returns>
	public static EsclSetup For(FakeScanner scanner, EsclTimings? timings = null, Action<EsclOptions>? configure = null)
	{
		EsclOptions options = new EsclOptions();
		options.ScannerUris.Add(scanner.ScannerUri);
		configure?.Invoke(options);

		return new EsclSetup(options, timings);
	}

	/// <summary>
	/// Describes a fake scanner as found on the network.
	/// </summary>
	/// <param name="uri">Its plain address, or its only one.</param>
	/// <param name="secureUri">Its HTTPS address beside it.</param>
	/// <param name="uuid">Its UUID.</param>
	/// <returns>The scanner, named "Office".</returns>
	public static DiscoveredScanner Announce(Uri uri, Uri? secureUri = null, string? uuid = null)
	{
		return new DiscoveredScanner { InstanceName = "Office", ScannerUri = uri, SecureUri = secureUri, Uuid = uuid, Location = "Second floor", MakeAndModel = "Announced" };
	}

	/// <summary>
	/// Gets a scanner through the catalog.
	/// </summary>
	/// <param name="scanner">The fake scanner, configured by its address.</param>
	/// <returns>The catalog's scanner.</returns>
	public Task<IScanner> GetScannerAsync(FakeScanner scanner)
	{
		return this.Catalog.GetScannerAsync(EsclScanSystem.UriIdPrefix + scanner.ScannerUri.AbsoluteUri, TestContext.Current.CancellationToken);
	}

	/// <summary>
	/// Reads every document of a scan.
	/// </summary>
	/// <param name="job">The scan.</param>
	/// <param name="documents">Gets each document as it comes, so those before a failure are there too.</param>
	/// <returns>A task that completes when the scan has ended.</returns>
	public static async Task ReadAllAsync(IScanJob job, List<(int Number, ScanFormat Format, byte[] Bytes)> documents)
	{
		await foreach (ScannedDocument document in job.GetDocumentsAsync(TestContext.Current.CancellationToken))
		{
			using MemoryStream copy = new MemoryStream();
			await document.Content.CopyToAsync(copy, TestContext.Current.CancellationToken);
			documents.Add((document.Number, document.Format, copy.ToArray()));
		}
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		this.System.Dispose();
	}
}
