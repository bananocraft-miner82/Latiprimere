using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Hangfire;
using Latiprimere;
using Microsoft.Extensions.Logging;

namespace LatiprimereScheduledPrinting;

/// <summary>
/// Schedules PDFs to print at a given time, in one of two ways. Part of "Printing later, on a schedule".
/// </summary>
internal sealed partial class PrintScheduler
{
	private readonly IBackgroundJobClient jobs;     // Hangfire's scheduler
	private readonly IPrinterCatalog catalog;       // Finds the printers
	private readonly ILogger<PrintScheduler> logger; // Records what was scheduled

	/// <summary>
	/// Initialises a new instance of the <see cref="PrintScheduler"/> class.
	/// </summary>
	/// <param name="jobs">Hangfire's client, which stores and schedules background jobs.</param>
	/// <param name="catalog">The printer catalog.</param>
	/// <param name="logger">The logger.</param>
	public PrintScheduler(IBackgroundJobClient jobs, IPrinterCatalog catalog, ILogger<PrintScheduler> logger)
	{
		this.jobs = jobs;
		this.catalog = catalog;
		this.logger = logger;
	}

	/// <summary>
	/// Gets the folder where PDFs wait until they are due. A real application would use storage that lasts, such as
	/// a folder of its own or a database.
	/// </summary>
	public static string WaitingFolder { get; } = Path.Combine(Path.GetTempPath(), "LatiprimereScheduledPrints");

	/// <summary>
	/// Keeps a copy of a PDF, and schedules it to be sent to the printer when it's due.
	/// </summary>
	/// <param name="printerId">The printer's ID, from the catalog.</param>
	/// <param name="pdfPath">The PDF to print.</param>
	/// <param name="due">When to send it.</param>
	/// <returns>Hangfire's ID for the scheduled print.</returns>
	public string SchedulePrint(string printerId, string pdfPath, DateTimeOffset due)
	{
		// Hangfire stores a job's arguments, so it's given the path of a copy, not the document itself
		Directory.CreateDirectory(PrintScheduler.WaitingFolder);
		string copy = Path.Combine(PrintScheduler.WaitingFolder, $"{Guid.NewGuid():N}.pdf");
		File.Copy(pdfPath, copy);

		string jobName = Path.GetFileName(pdfPath);

		// Hangfire replaces CancellationToken.None with a token of its own when the job runs
		string scheduleId = this.jobs.Schedule<ScheduledPrints>(prints => prints.PrintAsync(printerId, copy, jobName, CancellationToken.None), due);

		PrintScheduler.LogScheduled(this.logger, jobName, printerId, due, scheduleId);

		return scheduleId;
	}

	/// <summary>
	/// Sends a PDF to the printer now, held, and schedules its release when it's due.
	/// </summary>
	/// <param name="printerId">The printer's ID, from the catalog.</param>
	/// <param name="pdfPath">The PDF to print.</param>
	/// <param name="due">When to release it.</param>
	/// <param name="cancellationToken">Cancels sending the PDF.</param>
	/// <returns>Hangfire's ID for the scheduled release, or <see langword="null"/> if the printer can't hold jobs.</returns>
	public async Task<string?> HoldUntilAsync(string printerId, string pdfPath, DateTimeOffset due, CancellationToken cancellationToken)
	{
		IPrinter printer = await this.catalog.GetPrinterAsync(printerId, cancellationToken);

		// Not every printer can hold a job, and one that can't refuses it rather than printing it at once
		PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync(cancellationToken);

		if (capabilities.SupportsHoldingJobs == false)
		{
			PrintScheduler.LogCantHold(this.logger, printer.Info.Name);

			return null;
		}

		PrintOptions options = new PrintOptions { JobName = Path.GetFileName(pdfPath), Hold = true };
		IPrintJob job;

		using (FileStream document = File.OpenRead(pdfPath))
		{
			job = await printer.SubmitAsync(PrintContent.FromPdf(document), options, cancellationToken);
		}

		// The document waits on the printer or print server, so only the job's ID is stored
		string jobId = job.Id;
		string scheduleId = this.jobs.Schedule<ScheduledPrints>(prints => prints.ReleaseAsync(printerId, jobId, CancellationToken.None), due);

		PrintScheduler.LogHeld(this.logger, jobId, printer.Info.Name, due, scheduleId);

		return scheduleId;
	}

	/// <summary>Logs that a PDF was scheduled to be sent.</summary>
	/// <param name="logger">The logger.</param>
	/// <param name="document">The PDF's file name.</param>
	/// <param name="printerId">The printer's ID.</param>
	/// <param name="due">When it's due.</param>
	/// <param name="scheduleId">Hangfire's ID for it.</param>
	[LoggerMessage(Level = LogLevel.Information, Message = "{Document} will be sent to {PrinterId} at {Due} (Hangfire job {ScheduleId}).")]
	private static partial void LogScheduled(ILogger logger, string document, string printerId, DateTimeOffset due, string scheduleId);

	/// <summary>Logs that a job was sent held, and its release scheduled.</summary>
	/// <param name="logger">The logger.</param>
	/// <param name="jobId">The held job's ID.</param>
	/// <param name="printerName">The printer's name.</param>
	/// <param name="due">When it will be released.</param>
	/// <param name="scheduleId">Hangfire's ID for the release.</param>
	[LoggerMessage(Level = LogLevel.Information, Message = "Job {JobId} is held on {PrinterName} until {Due} (Hangfire job {ScheduleId}).")]
	private static partial void LogHeld(ILogger logger, string jobId, string printerName, DateTimeOffset due, string scheduleId);

	/// <summary>Logs that a printer can't hold jobs.</summary>
	/// <param name="logger">The logger.</param>
	/// <param name="printerName">The printer's name.</param>
	[LoggerMessage(Level = LogLevel.Error, Message = "{PrinterName} can't hold jobs; schedule the print instead.")]
	private static partial void LogCantHold(ILogger logger, string printerName);
}
