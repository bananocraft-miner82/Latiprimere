using Latiprimere.CloudPrinting.Proxy.Sharing;
using Latiprimere.CloudPrinting.Server.Tests.Fakes;
using Latiprimere.Outbox.Tests.Fakes;
using Latiprimere.Testing.Fakes;
using Microsoft.Extensions.Logging;

namespace Latiprimere.CloudPrinting.Proxy.Tests.Fakes;

/// <summary>
/// An office with one printer, which a proxy shares as <c>labels</c>, looking at everything often.
/// </summary>
internal sealed class ProxyTestOffice : IDisposable
{
	/// <summary>
	/// The printer's ID in the office.
	/// </summary>
	internal const string PrinterId = "ipp://10.1.2.3/ipp/print";

	private readonly TemporaryFolder folder = new TemporaryFolder();  // The proxy's folder
	private readonly ILoggerFactory loggers;                          // Where it logs

	/// <summary>
	/// Initialises a new instance of the <see cref="ProxyTestOffice"/> class.
	/// </summary>
	internal ProxyTestOffice()
	{
		this.Catalog = new OfficeCatalog(this.Printer);
		this.loggers = LoggerFactory.Create(builder => builder.SetMinimumLevel(LogLevel.Debug).AddProvider(new RecordingLoggerProvider(this.Log)));
	}

	/// <summary>
	/// Gets the printer.
	/// </summary>
	internal OfficePrinter Printer { get; } = new OfficePrinter(ProxyTestOffice.PrinterId);

	/// <summary>
	/// Gets where the printer is looked up.
	/// </summary>
	internal OfficeCatalog Catalog { get; }

	/// <summary>
	/// Gets what is logged.
	/// </summary>
	internal RecordingLogger Log { get; } = new RecordingLogger();

	/// <summary>
	/// Gets the proxy's folder.
	/// </summary>
	internal string Folder
	{
		get
		{
			return this.folder.Path;
		}
	}

	/// <summary>
	/// Gets how often things are looked at.
	/// </summary>
	internal static ProxyTimings Timings { get; } = new ProxyTimings
	{
		ReconnectAfter  = TimeSpan.FromMilliseconds(20),
		ReconnectAtMost = TimeSpan.FromMilliseconds(100),
		PrinterInterval = TimeSpan.FromMilliseconds(50),
		JobInterval     = TimeSpan.FromMilliseconds(10),
		DiskRetry       = TimeSpan.FromMilliseconds(20),
		Leave           = TimeSpan.FromSeconds(1)
	};

	/// <summary>
	/// Starts the proxy.
	/// </summary>
	/// <param name="host">The cloud end.</param>
	/// <param name="configure">Changes the options.</param>
	/// <param name="timings">How often things are looked at, or <see langword="null"/> for as often as it goes.</param>
	/// <returns>The proxy, to dispose.</returns>
	internal async Task<CloudPrintProxy> StartAsync(CloudTestHost host, Action<CloudPrintProxyOptions>? configure = null, ProxyTimings? timings = null)
	{
		CloudPrintProxyOptions options = new CloudPrintProxyOptions
		{
			Server    = new Uri(host.Address, "ipp/print"),
			OfficeId  = "amsterdam",
			Secret    = host.AmsterdamSecret,
			Directory = this.folder.Path
		};

		options.Printers["labels"] = ProxyTestOffice.PrinterId;
		configure?.Invoke(options);
		CloudPrintProxy proxy = new CloudPrintProxy(this.Catalog, options, this.loggers, timeProvider: null, timings ?? ProxyTestOffice.Timings);
		await proxy.StartAsync().ConfigureAwait(false);

		return proxy;
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		this.loggers.Dispose();
		this.folder.Dispose();
	}
}
