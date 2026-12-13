using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Hangfire;
using Latiprimere;
using Microsoft.Extensions.Logging;

namespace LatiprimereScheduledPrinting;

/// <summary>
/// The work Hangfire runs when a scheduled print is due: sending a PDF, or releasing a job held on the printer. Part
/// of "Printing later, on a schedule".
/// </summary>
/// <remarks>
/// Hangfire calls only public methods, and creates this class through dependency injection each time. It stores each
/// call's arguments, so they are IDs and paths rather than documents.
/// </remarks>
public sealed partial class ScheduledPrints
{
	private readonly IPrinterCatalog catalog;         // Finds the printers
	private readonly ILogger<ScheduledPrints> logger; // Records what happened to each print

	/// <summary>
	/// Initialises a new instance of the <see cref="ScheduledPrints"/> class.
	/// </summary>
	/// <param name="catalog">The printer catalog.</param>
	/// <param name="logger">The logger.</param>
	public ScheduledPrints(IPrinterCatalog catalog, ILogger<ScheduledPrints> logger)
	{
		this.catalog = catalog;
		this.logger = logger;
	}

	/// <summary>
	/// Sends a PDF kept for a scheduled print, then deletes it.
	/// </summary>
	/// <param name="printerId">The printer's ID, from the catalog.</param>
	/// <param name="documentPath">The kept copy of the PDF.</param>
	/// <param name="jobName">The job's name, or <see langword="null"/>.</param>
	/// <param name="cancellationToken">Cancelled by Hangfire when the application stops.</param>
	/// <returns>A task that completes when the printer has accepted the job.</returns>
	[AutomaticRetry(Attempts = 3, ExceptOn = [typeof(NotSupportedException)])] // Refused every time it's tried
	public async Task PrintAsync(string printerId, string documentPath, string? jobName, CancellationToken cancellationToken)
	{
		// The path comes from Hangfire's storage, so only a copy in the waiting folder is read and deleted, never a
		// file a job written into shared storage names
		if (!ScheduledPrints.IsWaitingCopy(documentPath))
		{
			ScheduledPrints.LogNotAWaitingCopy(this.logger, documentPath);

			return;
		}

		// The copy is deleted once the job is sent, so a retry after that finds it gone and doesn't print twice
		if (!File.Exists(documentPath))
		{
			ScheduledPrints.LogAlreadySent(this.logger, documentPath);

			return;
		}

		// The printer ID is looked up in the catalog, never trusted as an address
		IPrinter printer = await this.catalog.GetPrinterAsync(printerId, cancellationToken);
		PrintOptions options = new PrintOptions { JobName = jobName };
		IPrintJob job;

		try
		{
			using FileStream document = File.OpenRead(documentPath);
			job = await printer.SubmitAsync(PrintContent.FromPdf(document), options, cancellationToken);
		}
		catch (NotSupportedException exception)
		{
			// Not retried, and Hangfire doesn't log a job it won't retry, so it's logged here
			ScheduledPrints.LogRefused(this.logger, printer.Info.Name, exception);

			throw;
		}

		File.Delete(documentPath);
		ScheduledPrints.LogSent(this.logger, job.Id, printer.Info.Name);
	}

	/// <summary>
	/// Releases a job that was held on the printer when it was sent.
	/// </summary>
	/// <param name="printerId">The printer's ID, from the catalog.</param>
	/// <param name="jobId">The held job's ID.</param>
	/// <param name="cancellationToken">Cancelled by Hangfire when the application stops.</param>
	/// <returns>A task that completes when the job has been released, or found not to need it.</returns>
	[AutomaticRetry(Attempts = 3)]
	public async Task ReleaseAsync(string printerId, string jobId, CancellationToken cancellationToken)
	{
		IPrinter printer = await this.catalog.GetPrinterAsync(printerId, cancellationToken);

		// Someone may have cancelled the job, or the print system may have forgotten it, since it was held
		IPrintJob? job = await printer.GetJobAsync(jobId, cancellationToken);

		if (job is null)
		{
			ScheduledPrints.LogJobGone(this.logger, jobId, printer.Info.Name);

			return;
		}

		// False when it isn't held any more, for example because someone released it already
		bool released = await job.ReleaseAsync(cancellationToken);

		if (released)
		{
			ScheduledPrints.LogReleased(this.logger, jobId, printer.Info.Name);
		}
		else
		{
			ScheduledPrints.LogNotHeld(this.logger, jobId, printer.Info.Name);
		}
	}

	/// <summary>
	/// Tells whether a path is a copy <see cref="PrintScheduler"/> kept, directly in its waiting folder.
	/// </summary>
	/// <param name="path">The path.</param>
	/// <returns><see langword="true"/> if the file's folder, once the path is resolved, is the waiting folder.</returns>
	private static bool IsWaitingCopy(string path)
	{
		StringComparison comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

		return Path.GetDirectoryName(Path.GetFullPath(path)) is string folder
			&& string.Equals(folder, Path.GetFullPath(PrintScheduler.WaitingFolder), comparison);
	}

	/// <summary>Logs that a scheduled print named a file outside the waiting folder.</summary>
	/// <param name="logger">The logger.</param>
	/// <param name="documentPath">The path it named.</param>
	[LoggerMessage(Level = LogLevel.Error, Message = "A scheduled print named {DocumentPath}, which isn't in the waiting folder; it wasn't read, sent or deleted.")]
	private static partial void LogNotAWaitingCopy(ILogger logger, string documentPath);

	/// <summary>Logs that a scheduled PDF was sent.</summary>
	/// <param name="logger">The logger.</param>
	/// <param name="jobId">The job's ID.</param>
	/// <param name="printerName">The printer's name.</param>
	[LoggerMessage(Level = LogLevel.Information, Message = "Scheduled print sent as job {JobId} to {PrinterName}.")]
	private static partial void LogSent(ILogger logger, string jobId, string printerName);

	/// <summary>Logs that the printer refused a scheduled PDF, as it would every time.</summary>
	/// <param name="logger">The logger.</param>
	/// <param name="printerName">The printer's name.</param>
	/// <param name="exception">Why it was refused.</param>
	[LoggerMessage(Level = LogLevel.Error, Message = "{PrinterName} refused a scheduled print; it won't be tried again.")]
	private static partial void LogRefused(ILogger logger, string printerName, Exception exception);

	/// <summary>Logs that a scheduled PDF had been sent already.</summary>
	/// <param name="logger">The logger.</param>
	/// <param name="documentPath">The kept copy that is gone.</param>
	[LoggerMessage(Level = LogLevel.Warning, Message = "{DocumentPath} is gone, so it was sent already; not sending it again.")]
	private static partial void LogAlreadySent(ILogger logger, string documentPath);

	/// <summary>Logs that a held job was released.</summary>
	/// <param name="logger">The logger.</param>
	/// <param name="jobId">The job's ID.</param>
	/// <param name="printerName">The printer's name.</param>
	[LoggerMessage(Level = LogLevel.Information, Message = "Released job {JobId} on {PrinterName}.")]
	private static partial void LogReleased(ILogger logger, string jobId, string printerName);

	/// <summary>Logs that a job to release wasn't held any more.</summary>
	/// <param name="logger">The logger.</param>
	/// <param name="jobId">The job's ID.</param>
	/// <param name="printerName">The printer's name.</param>
	[LoggerMessage(Level = LogLevel.Warning, Message = "Job {JobId} on {PrinterName} wasn't held any more.")]
	private static partial void LogNotHeld(ILogger logger, string jobId, string printerName);

	/// <summary>Logs that a job to release couldn't be found.</summary>
	/// <param name="logger">The logger.</param>
	/// <param name="jobId">The job's ID.</param>
	/// <param name="printerName">The printer's name.</param>
	[LoggerMessage(Level = LogLevel.Warning, Message = "Job {JobId} isn't on {PrinterName} any more; nothing to release.")]
	private static partial void LogJobGone(ILogger logger, string jobId, string printerName);
}
