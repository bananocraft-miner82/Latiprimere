using Latiprimere.CloudPrinting.Proxy.Connections;
using Latiprimere.CloudPrinting.Proxy.Storage;
using Latiprimere.Outbox;
using Microsoft.Extensions.Logging;

namespace Latiprimere.CloudPrinting.Proxy.Sharing;

/// <summary>
/// What an office's printers share.
/// </summary>
internal sealed record ProxyServices
{
	/// <summary>
	/// Gets where the office's printers are looked up.
	/// </summary>
	internal required IPrinterCatalog Catalog { get; init; }

	/// <summary>
	/// Gets the outbox that prints the jobs.
	/// </summary>
	internal required PrintOutbox Outbox { get; init; }

	/// <summary>
	/// Gets the connection to the cloud end.
	/// </summary>
	internal required CloudConnection Connection { get; init; }

	/// <summary>
	/// Gets the proxy's folder.
	/// </summary>
	internal required ProxyFolder Folder { get; init; }

	/// <summary>
	/// Gets how often things are looked at.
	/// </summary>
	internal required ProxyTimings Timings { get; init; }

	/// <summary>
	/// Gets the clock.
	/// </summary>
	internal required TimeProvider TimeProvider { get; init; }

	/// <summary>
	/// Gets where to log.
	/// </summary>
	internal required ILogger Logger { get; init; }
}
