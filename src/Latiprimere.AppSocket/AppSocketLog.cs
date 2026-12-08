using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Latiprimere.AppSocket;

/// <summary>
/// What the AppSocket print system logs: connections tried again, and jobs sent.
/// </summary>
internal static partial class AppSocketLog
{
	/// <summary>The category the AppSocket print system logs under.</summary>
	internal const string Category = "Latiprimere.AppSocket";

	/// <summary>
	/// Creates the logger the print system uses.
	/// </summary>
	/// <param name="loggerFactory">The application's logger factory, or <see langword="null"/>.</param>
	/// <returns>The logger; one that logs nothing without a factory.</returns>
	internal static ILogger CreateLogger(ILoggerFactory? loggerFactory)
	{
		return loggerFactory?.CreateLogger(AppSocketLog.Category) ?? NullLogger.Instance;
	}

	/// <summary>
	/// Logs that a printer refused the connection, or reset it before taking anything, so it is tried again, as one
	/// busy with another computer does (ADR 0073, D5).
	/// </summary>
	/// <param name="logger">The logger.</param>
	/// <param name="printerId">The printer.</param>
	/// <param name="retryInterval">How long until it is tried again.</param>
	/// <param name="exception">What the connection failed with.</param>
	[LoggerMessage(Level = LogLevel.Debug, Message = "{PrinterId} turned the connection away, so it is tried again in {RetryInterval}.")]
	internal static partial void ConnectionRetried(ILogger logger, string printerId, TimeSpan retryInterval, Exception exception);

	/// <summary>
	/// Logs that a job was sent, and how the connection ended.
	/// </summary>
	/// <param name="logger">The logger.</param>
	/// <param name="jobId">The job.</param>
	/// <param name="printerId">The printer.</param>
	/// <param name="bytes">How many bytes were sent.</param>
	/// <param name="closedByPrinter">Whether the printer closed the connection, rather than the wait running out.</param>
	[LoggerMessage(Level = LogLevel.Debug, Message = "Job {JobId} sent to {PrinterId}: {Bytes} bytes; the printer closed the connection: {ClosedByPrinter}.")]
	internal static partial void JobSent(ILogger logger, string jobId, string printerId, long bytes, bool closedByPrinter);

	/// <summary>
	/// Logs that a job failed while being sent.
	/// </summary>
	/// <param name="logger">The logger.</param>
	/// <param name="jobId">The job.</param>
	/// <param name="printerId">The printer.</param>
	/// <param name="exception">Why.</param>
	[LoggerMessage(Level = LogLevel.Warning, Message = "Job {JobId} to {PrinterId} failed.")]
	internal static partial void JobFailed(ILogger logger, string jobId, string printerId, Exception exception);
}
