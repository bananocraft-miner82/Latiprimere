using Microsoft.Extensions.Logging;

namespace Latiprimere.Outbox;

/// <summary>
/// The outbox's log messages.
/// </summary>
internal static partial class OutboxLog
{
	/// <summary>
	/// The category the outbox logs under.
	/// </summary>
	internal const string Category = "Latiprimere.Outbox";

	[LoggerMessage(Level = LogLevel.Warning, Message = "The outbox job {JobId} can't be read, so it is left in {JobFolder} and not sent.")]
	internal static partial void JobUnreadable(ILogger logger, string jobId, string jobFolder, Exception exception);

	[LoggerMessage(Level = LogLevel.Debug, Message = "Removed {Folder}, a job left half-written when the outbox last stopped.")]
	internal static partial void PartialJobRemoved(ILogger logger, string folder);

	[LoggerMessage(Level = LogLevel.Debug, Message = "Deleted {Count} outbox jobs that finished more than {KeepFinishedFor} ago.")]
	internal static partial void JobsPurged(ILogger logger, int count, TimeSpan keepFinishedFor);

	[LoggerMessage(Level = LogLevel.Warning, Message = "Couldn't delete {Path} from the outbox; it is tried again later.")]
	internal static partial void DeleteFailed(ILogger logger, string path, Exception exception);

	[LoggerMessage(Level = LogLevel.Information, Message = "Outbox job {JobId} sent to {PrinterId}, as its job {PrinterJobId}, at attempt {Attempts}.")]
	internal static partial void JobSent(ILogger logger, string jobId, string printerId, string printerJobId, int attempts);

	[LoggerMessage(Level = LogLevel.Warning, Message = "Outbox job {JobId} couldn't be sent to {PrinterId} at attempt {Attempts}; it is tried again at {NextAttemptAt}.")]
	internal static partial void JobRetried(ILogger logger, string jobId, string printerId, int attempts, DateTimeOffset nextAttemptAt, Exception exception);

	[LoggerMessage(Level = LogLevel.Error, Message = "Outbox job {JobId} for {PrinterId} failed at attempt {Attempts}, and isn't tried again.")]
	internal static partial void JobFailed(ILogger logger, string jobId, string printerId, int attempts, Exception exception);

	[LoggerMessage(Level = LogLevel.Warning, Message = "Outbox job {JobId} for {PrinterId} expired after {Attempts} attempts, not sent within {RetryFor}.")]
	internal static partial void JobExpired(ILogger logger, string jobId, string printerId, int attempts, TimeSpan retryFor);

	[LoggerMessage(Level = LogLevel.Warning, Message = "Outbox job {JobId} for {PrinterId} was being sent when the outbox stopped, so whether it printed isn't known; it is left for the application.")]
	internal static partial void JobInterrupted(ILogger logger, string jobId, string printerId);

	[LoggerMessage(Level = LogLevel.Warning, Message = "Outbox job {JobId} for {PrinterId} was being sent when the outbox stopped; it is sent again, as ResendUnknown is set, so it may print twice.")]
	internal static partial void JobResent(ILogger logger, string jobId, string printerId);

	[LoggerMessage(Level = LogLevel.Error, Message = "Outbox job {JobId}'s new state, {State}, couldn't be written to the outbox's folder.")]
	internal static partial void SaveFailed(ILogger logger, string jobId, string state, Exception exception);

	[LoggerMessage(Level = LogLevel.Error, Message = "The outbox couldn't use its folder while sending to {PrinterId}; it tries again in {Wait}.")]
	internal static partial void PrinterQueueFailed(ILogger logger, string printerId, TimeSpan wait, Exception exception);
}
