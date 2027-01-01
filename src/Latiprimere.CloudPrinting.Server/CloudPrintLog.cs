using Latiprimere.CloudPrinting.Server.Queue;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Latiprimere.CloudPrinting.Server;

/// <summary>
/// The package's log messages. They name offices, printers, clients and jobs' numbers; never a document's name, a secret
/// or anything of a document.
/// </summary>
internal static partial class CloudPrintLog
{
	/// <summary>
	/// The category the package logs under.
	/// </summary>
	internal const string Category = "Latiprimere.CloudPrinting.Server";

	/// <summary>
	/// Creates the package's logger.
	/// </summary>
	/// <param name="loggerFactory">The application's logger factory, or <see langword="null"/>.</param>
	/// <returns>The logger; one that logs nothing without a factory.</returns>
	internal static ILogger CreateLogger(ILoggerFactory? loggerFactory)
	{
		return loggerFactory?.CreateLogger(CloudPrintLog.Category) ?? NullLogger.Instance;
	}

	[LoggerMessage(Level = LogLevel.Warning, Message = "{Path} can't be read, so what is in it is left there and not used.")]
	internal static partial void StoredFileUnreadable(ILogger logger, string path, Exception exception);

	[LoggerMessage(Level = LogLevel.Warning, Message = "Couldn't delete {Path}.")]
	internal static partial void DeleteFailed(ILogger logger, string path, Exception exception);

	[LoggerMessage(Level = LogLevel.Error, Message = "{Name} can't be decrypted, so it is left out. The application's Data Protection keys must be kept between restarts, and be the same on every server.")]
	internal static partial void RecordUnreadable(ILogger logger, string name, Exception exception);

	[LoggerMessage(Level = LogLevel.Debug, Message = "Job {JobId} for {OfficeId}/{PrinterName} is now {State}.")]
	internal static partial void JobChanged(ILogger logger, string officeId, string printerName, int jobId, CloudJobState state);

	[LoggerMessage(Level = LogLevel.Warning, Message = "The office lost track of job {JobId} for {OfficeId}/{PrinterName} after collecting it, so whether it printed isn't known. It isn't printed again.")]
	internal static partial void JobLost(ILogger logger, string officeId, string printerName, int jobId);

	[LoggerMessage(Level = LogLevel.Information, Message = "Office {OfficeId} shares its printer {PrinterName}.")]
	internal static partial void PrinterShared(ILogger logger, string officeId, string printerName);

	[LoggerMessage(Level = LogLevel.Information, Message = "Office {OfficeId} no longer shares its printer {PrinterName}. Its jobs wait until it does again, or they expire.")]
	internal static partial void PrinterUnshared(ILogger logger, string officeId, string printerName);

	[LoggerMessage(Level = LogLevel.Warning, Message = "Another device in office {OfficeId} tried to share its printer {PrinterName}, which is shared already.")]
	internal static partial void PrinterTaken(ILogger logger, string officeId, string printerName);

	[LoggerMessage(Level = LogLevel.Warning, Message = "Office {OfficeId} tried to share more than {MaxPrinters} printers.")]
	internal static partial void TooManyPrinters(ILogger logger, string officeId, int maxPrinters);

	[LoggerMessage(Level = LogLevel.Warning, Message = "What office {OfficeId} says of its printer {PrinterName} can't be read, so it is listed without details.")]
	internal static partial void PrinterUnreadable(ILogger logger, string officeId, string printerName, Exception exception);

	[LoggerMessage(Level = LogLevel.Warning, Message = "A sign-in was refused, from {Address}.")]
	internal static partial void SignInRefused(ILogger logger, System.Net.IPAddress? address);

	[LoggerMessage(Level = LogLevel.Warning, Message = "A request from {Address} was refused, as it wasn't encrypted. Behind a reverse proxy, use ASP.NET Core's forwarded headers.")]
	internal static partial void NotEncrypted(ILogger logger, System.Net.IPAddress? address);

	[LoggerMessage(Level = LogLevel.Warning, Message = "A signed-in request was refused, as its claims of type {ClaimType} don't give one valid name.")]
	internal static partial void NoCaller(ILogger logger, string claimType);

	[LoggerMessage(Level = LogLevel.Debug, Message = "A request from {Caller} can't be read.")]
	internal static partial void RequestUnreadable(ILogger logger, string caller, Exception exception);

	[LoggerMessage(Level = LogLevel.Debug, Message = "Office {OfficeId} asked {Operation} of {PrinterName}: {Status}.")]
	internal static partial void RequestAnswered(ILogger logger, string officeId, string printerName, SharpIpp.Protocol.Models.IppOperation operation, SharpIpp.Protocol.Models.IppStatusCode status);

	[LoggerMessage(Level = LogLevel.Debug, Message = "Client {ClientId} asked {Operation} of {OfficeId}/{PrinterName}: {Status}.")]
	internal static partial void ClientAnswered(ILogger logger, string clientId, SharpIpp.Protocol.Models.IppOperation operation, string officeId, string printerName, SharpIpp.Protocol.Models.IppStatusCode status);

	[LoggerMessage(Level = LogLevel.Warning, Message = "Client {ClientId} asked for {OfficeId}/{PrinterName}, which none of its claims of type {ClaimType} name, so it was told there is no such printer.")]
	internal static partial void PrinterNotAllowed(ILogger logger, string? clientId, string officeId, string printerName, string claimType);

	[LoggerMessage(Level = LogLevel.Warning, Message = "Client {ClientId} may use '{Printer}', which is ignored, as it can't be an office or its printer. Write it as amsterdam/labels, or as amsterdam for all of an office's.")]
	internal static partial void PrinterClaimNotValid(ILogger logger, string? clientId, string? printer);

	[LoggerMessage(Level = LogLevel.Warning, Message = "Sending a document to office {OfficeId} for {PrinterName} failed partway. The office can collect it again.")]
	internal static partial void DocumentFailed(ILogger logger, string officeId, string printerName, Exception exception);

	[LoggerMessage(Level = LogLevel.Error, Message = "Cleaning up cloud print jobs failed; it is tried again in a minute.")]
	internal static partial void CleanUpFailed(ILogger logger, Exception exception);
}
