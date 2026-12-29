using Microsoft.Extensions.Logging;

namespace Latiprimere.CloudPrinting.Proxy;

/// <summary>
/// The package's log messages. They name printers and jobs' numbers; never a document's name, a secret or anything of a
/// document.
/// </summary>
internal static partial class CloudPrintProxyLog
{
	/// <summary>
	/// The category the package logs under.
	/// </summary>
	internal const string Category = "Latiprimere.CloudPrinting.Proxy";

	[LoggerMessage(Level = LogLevel.Information, Message = "{PrinterName} is connected to {Host}.")]
	internal static partial void Connected(ILogger logger, string printerName, string host);

	[LoggerMessage(Level = LogLevel.Warning, Message = "{PrinterName} isn't connected: {Reason} It is tried again by itself.")]
	internal static partial void NotConnected(ILogger logger, string printerName, string reason, Exception? exception);

	[LoggerMessage(Level = LogLevel.Error, Message = "Sharing {PrinterName} failed. It is tried again by itself.")]
	internal static partial void SharingFailed(ILogger logger, string printerName, Exception exception);

	[LoggerMessage(Level = LogLevel.Warning, Message = "{PrinterName} only takes raw documents, which the cloud isn't let send it, so nothing can be printed on it. Add it to RawPrinters if the cloud may send it any command.")]
	internal static partial void OnlyRaw(ILogger logger, string printerName);

	[LoggerMessage(Level = LogLevel.Information, Message = "Collected job {JobId} for {PrinterName}: {Bytes} bytes.")]
	internal static partial void JobCollected(ILogger logger, int jobId, string printerName, long bytes);

	[LoggerMessage(Level = LogLevel.Information, Message = "Job {JobId} for {PrinterName} ended as {State}.")]
	internal static partial void JobEnded(ILogger logger, int jobId, string printerName, PrintJobState state);

	[LoggerMessage(Level = LogLevel.Warning, Message = "Refused job {JobId} for {PrinterName}: {Reason}")]
	internal static partial void JobRefused(ILogger logger, int jobId, string printerName, string reason);

	[LoggerMessage(Level = LogLevel.Warning, Message = "Job {JobId} for {PrinterName} wasn't printed: {Reason}")]
	internal static partial void JobNotPrinted(ILogger logger, int jobId, string printerName, string reason);

	[LoggerMessage(Level = LogLevel.Error, Message = "Job {JobId} for {PrinterName} can't be followed any more, so how it ends isn't known.")]
	internal static partial void JobNotFollowed(ILogger logger, int jobId, string printerName, Exception exception);

	[LoggerMessage(Level = LogLevel.Information, Message = "Job {JobId} for {PrinterName} was cancelled, but its printer can't cancel jobs.")]
	internal static partial void CancelNotSupported(ILogger logger, int jobId, string printerName);

	[LoggerMessage(Level = LogLevel.Debug, Message = "Job {JobId} for {PrinterName} couldn't be cancelled at its printer. It is tried again: {Reason}")]
	internal static partial void CancelFailed(ILogger logger, int jobId, string printerName, string reason);

	[LoggerMessage(Level = LogLevel.Warning, Message = "Job {JobId} for {PrinterName} couldn't be collected {Failures} times, though the cloud end answers otherwise, so the jobs after it go first. It is tried again now and then: {Reason}")]
	internal static partial void JobSetAside(ILogger logger, int jobId, string printerName, int failures, string reason);

	[LoggerMessage(Level = LogLevel.Error, Message = "Job {JobId} for {PrinterName} isn't printed, as its document couldn't be collected {Failures} times: {Reason}")]
	internal static partial void DocumentGivenUp(ILogger logger, int jobId, string printerName, int failures, string reason);

	[LoggerMessage(Level = LogLevel.Error, Message = "Job {JobId} for {PrinterName} can't be kept on disk. It is tried again.")]
	internal static partial void JobNotStored(ILogger logger, int jobId, string printerName, Exception exception);

	[LoggerMessage(Level = LogLevel.Debug, Message = "The cloud end refused a request about {PrinterName}: {Reason}")]
	internal static partial void RequestRefused(ILogger logger, string printerName, string reason);

	[LoggerMessage(Level = LogLevel.Warning, Message = "The printer for {PrinterName} doesn't answer, so its jobs wait until it does: {Reason}")]
	internal static partial void PrinterAway(ILogger logger, string printerName, string reason);

	[LoggerMessage(Level = LogLevel.Information, Message = "The printer for {PrinterName} answers again.")]
	internal static partial void PrinterBack(ILogger logger, string printerName);

	[LoggerMessage(Level = LogLevel.Debug, Message = "The printer for {PrinterName} doesn't answer: {Reason}")]
	internal static partial void PrinterNotAnswering(ILogger logger, string printerName, string reason);

	[LoggerMessage(Level = LogLevel.Warning, Message = "The printer for {PrinterName} can't be read, so it is shared as offline.")]
	internal static partial void PrinterNotReadable(ILogger logger, string printerName, Exception exception);
}
