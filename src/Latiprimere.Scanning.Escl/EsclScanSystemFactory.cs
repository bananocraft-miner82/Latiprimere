using Latiprimere.Scanning.Escl.Discovery;
using Microsoft.Extensions.Logging;

namespace Latiprimere.Scanning.Escl;

/// <summary>
/// Creates the scan system for network scanners that speak eSCL, for use without dependency injection.
/// </summary>
public static class EsclScanSystemFactory
{
	/// <summary>
	/// Creates the scan system.
	/// </summary>
	/// <param name="options">How to find and reach scanners, copied now; or <see langword="null"/> for the
	/// defaults.</param>
	/// <param name="loggerFactory">Where to log what it carries on without, or <see langword="null"/>.</param>
	/// <returns>The scan system. Dispose it when finished.</returns>
	/// <exception cref="ArgumentException">The options have a fingerprint that isn't one, a URI that isn't a scanner's or
	/// has a user name in it, a user name that can't be sent, or a plain URI while encryption is required.</exception>
	public static IScanSystem Create(EsclOptions? options = null, ILoggerFactory? loggerFactory = null)
	{
		options ??= new EsclOptions();
		EsclAccess access = new EsclAccess(options);
		EsclTimings timings = new EsclTimings { PageTimeout = options.PageTimeout };

		EsclContext context = new EsclContext
		{
			Client = new EsclClient(access, options.ConnectTimeout, timings, TimeProvider.System),
			Logger = EsclLog.CreateLogger(loggerFactory)
		};

		return new EsclScanSystem(context, access, new MdnsScannerDiscovery(), options);
	}

	/// <summary>
	/// Checks options without creating a scan system, so a mistake is reported where it was made.
	/// </summary>
	/// <param name="options">The options.</param>
	/// <exception cref="ArgumentException">As <see cref="Create"/>.</exception>
	internal static void ValidateOptions(EsclOptions options)
	{
		_ = new EsclAccess(options);
	}
}
