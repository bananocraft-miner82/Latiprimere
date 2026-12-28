using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Latiprimere.Scanning.Escl;

/// <summary>
/// What scanning over eSCL logs: what it carries on without, which callers aren't told.
/// </summary>
internal static partial class EsclLog
{
	/// <summary>The category it logs under.</summary>
	internal const string Category = "Latiprimere.Scanning.Escl";

	/// <summary>
	/// Creates the logger.
	/// </summary>
	/// <param name="loggerFactory">The application's logger factory, or <see langword="null"/>.</param>
	/// <returns>The logger; one that logs nothing without a factory.</returns>
	internal static ILogger CreateLogger(ILoggerFactory? loggerFactory)
	{
		return loggerFactory?.CreateLogger(EsclLog.Category) ?? NullLogger.Instance;
	}

	/// <summary>
	/// Logs that the network couldn't be searched, so only configured scanners are listed.
	/// </summary>
	/// <param name="logger">The logger.</param>
	/// <param name="exception">Why.</param>
	[LoggerMessage(Level = LogLevel.Warning, Message = "The network couldn't be searched for scanners, so only those in EsclOptions.ScannerUris are listed.")]
	internal static partial void DiscoveryFailed(ILogger logger, Exception exception);

	/// <summary>
	/// Logs that a scanner's HTTPS address couldn't be used, so its plain one is.
	/// </summary>
	/// <param name="logger">The logger.</param>
	/// <param name="secureUri">The HTTPS address.</param>
	/// <param name="plainUri">The plain one.</param>
	/// <param name="exception">Why.</param>
	[LoggerMessage(Level = LogLevel.Warning, Message = "The scanner couldn't be reached at {SecureUri}, so it is reached without encryption at {PlainUri}. Set EsclOptions.RequireEncryption to refuse that.")]
	internal static partial void SecureAddressUnusable(ILogger logger, Uri secureUri, Uri plainUri, Exception exception);

	/// <summary>
	/// Logs that a scanner's status couldn't be read where it isn't essential.
	/// </summary>
	/// <param name="logger">The logger.</param>
	/// <param name="scannerUri">The scanner.</param>
	/// <param name="exception">Why.</param>
	[LoggerMessage(Level = LogLevel.Debug, Message = "The status of {ScannerUri} couldn't be read now.")]
	internal static partial void StatusUnreadable(ILogger logger, Uri scannerUri, Exception exception);

	/// <summary>
	/// Logs that a scan given up on couldn't be stopped, so the scanner may stay busy with it.
	/// </summary>
	/// <param name="logger">The logger.</param>
	/// <param name="scannerUri">The scanner.</param>
	/// <param name="exception">Why.</param>
	[LoggerMessage(Level = LogLevel.Warning, Message = "A scan at {ScannerUri} couldn't be stopped, so the scanner may stay busy with it for a while.")]
	internal static partial void ScanNotEnded(ILogger logger, Uri scannerUri, Exception exception);

	/// <summary>
	/// Logs that a scanner had no more pages but didn't say the scan was complete.
	/// </summary>
	/// <param name="logger">The logger.</param>
	/// <param name="scannerUri">The scanner.</param>
	/// <param name="documents">How many documents it gave.</param>
	[LoggerMessage(Level = LogLevel.Warning, Message = "{ScannerUri} had no more after {Documents} documents, but didn't say the scan was complete.")]
	internal static partial void EndNotConfirmed(ILogger logger, Uri scannerUri, int documents);
}
