using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Latiprimere;

namespace LatiprimereExamples;

/// <summary>
/// The examples from "Print options and following jobs".
/// </summary>
internal static class PrintOptionsAndJobs
{
	/// <summary>
	/// Prints two double-sided copies in landscape, and follows the job for at most five minutes.
	/// </summary>
	/// <param name="printer">The printer.</param>
	/// <param name="pdfPath">The PDF to print.</param>
	/// <returns>A task that completes when the job has finished, or following it has stopped.</returns>
	public static async Task PrintWithOptionsAsync(IPrinter printer, string pdfPath)
	{
		PrintOptions options = new PrintOptions
		{
			JobName = "Quarterly report",
			Copies = 2,
			Duplex = DuplexMode.LongEdge,
			Orientation = PageOrientation.Landscape,
		};

		using FileStream document = File.OpenRead(pdfPath);
		IPrintJob job = await printer.SubmitAsync(PrintContent.FromPdf(document), options);

		using CancellationTokenSource timeout = new CancellationTokenSource(TimeSpan.FromMinutes(5));

		try
		{
			await foreach (PrintJobStatus status in job.WatchStatusAsync(timeout.Token))
			{
				string pages = status.PagesCompleted is int count ? $", {count} pages printed" : string.Empty;

				Console.WriteLine($"{status.State}{pages} {status.StateMessage}");
			}
		}
		catch (OperationCanceledException) when (timeout.IsCancellationRequested)
		{
			Console.WriteLine("Stopped following the job. It may still print.");
		}
	}

	/// <summary>
	/// Prints pages 2 and 3, two copies collated, at draft quality where the printer offers it.
	/// </summary>
	/// <param name="printer">The printer.</param>
	/// <param name="pdfPath">The PDF to print.</param>
	/// <returns>A task that completes when the job has been sent.</returns>
	public static async Task PrintPagesAsync(IPrinter printer, string pdfPath)
	{
		PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync();

		PrintOptions options = new PrintOptions
		{
			PageRanges = [new PageRange(2, 3)],
			Copies = 2,
			Collate = true,
			Quality = capabilities.PrintQualities.Contains(PrintQuality.Draft) ? PrintQuality.Draft : PrintQuality.PrinterDefault,
		};

		using FileStream document = File.OpenRead(pdfPath);
		IPrintJob job = await printer.SubmitAsync(PrintContent.FromPdf(document), options);

		Console.WriteLine($"Printing pages 2 and 3 as job {job.Id}");
	}

	/// <summary>
	/// Prints a handout: four pages on each sheet, at 600 dpi where the printer offers it (ADR 0083).
	/// </summary>
	/// <param name="printer">The printer.</param>
	/// <param name="pdfPath">The PDF to print.</param>
	/// <returns>A task that completes when the job has been sent.</returns>
	public static async Task PrintHandoutAsync(IPrinter printer, string pdfPath)
	{
		PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync();
		PrintResolution dpi600 = PrintResolution.Symmetric(600);

		PrintOptions options = new PrintOptions
		{
			PagesPerSheet = 4,
			Resolution = capabilities.Resolutions.Contains(dpi600) ? dpi600 : null,
		};

		using FileStream document = File.OpenRead(pdfPath);
		IPrintJob job = await printer.SubmitAsync(PrintContent.FromPdf(document), options);

		Console.WriteLine($"Printing four pages to a sheet as job {job.Id}");
	}

	/// <summary>
	/// Prints a PDF as a booklet, where the printer or Latiprimere can lay one out (ADR 0084).
	/// </summary>
	/// <param name="printer">The printer.</param>
	/// <param name="pdfPath">The PDF to print.</param>
	/// <returns>A task that completes when the job has been sent.</returns>
	public static async Task PrintBookletAsync(IPrinter printer, string pdfPath)
	{
		PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync();

		if (capabilities.SupportsBooklet != true)
		{
			Console.WriteLine($"{printer.Info.Name} can't print booklets.");

			return;
		}

		// Two pages on each side, two-sided on the short edge, in the order that folds into a booklet
		PrintOptions options = new PrintOptions { Booklet = true, Duplex = DuplexMode.ShortEdge };

		using FileStream document = File.OpenRead(pdfPath);
		IPrintJob job = await printer.SubmitAsync(PrintContent.FromPdf(document), options);

		Console.WriteLine($"Printing a booklet as job {job.Id}");
	}

	/// <summary>
	/// Prints a cover sheet and a PDF as one job, each starting on a new sheet, where the printer can (ADR 0087).
	/// </summary>
	/// <param name="printer">The printer.</param>
	/// <param name="pdfPath">The PDF to print after the cover sheet.</param>
	/// <returns>A task that completes when the job has been sent.</returns>
	public static async Task PrintWithCoverSheetAsync(IPrinter printer, string pdfPath)
	{
		PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync();

		if (capabilities.SupportsMultipleDocuments != true)
		{
			Console.WriteLine($"{printer.Info.Name} can't print several documents in one job.");

			return;
		}

		// A cover sheet, then the report: one job, so they come out together, and two copies are two whole sets
		PrintContent cover = PrintContent.FromText($"Report for the board{Environment.NewLine}{DateTime.Now:D}");

		using FileStream report = File.OpenRead(pdfPath);
		IPrintJob job = await printer.SubmitAsync([cover, PrintContent.FromPdf(report)], new PrintOptions { Copies = 2, Duplex = DuplexMode.LongEdge }, CancellationToken.None);

		Console.WriteLine($"Printing the cover sheet and report as job {job.Id}");
	}

	/// <summary>
	/// Prints a job charged to an account, held at the printer until a PIN is entered there where the printer takes
	/// one, and reports what it used when it's done (ADR 0084).
	/// </summary>
	/// <param name="printer">The printer.</param>
	/// <param name="pdfPath">The PDF to print.</param>
	/// <param name="account">The account to charge, such as a department or a project.</param>
	/// <param name="pin">The PIN to release it with, or <see langword="null"/> to print it at once.</param>
	/// <returns>A task that completes when the job has finished.</returns>
	public static async Task PrintChargedAsync(IPrinter printer, string pdfPath, string account, string? pin)
	{
		PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync();

		PrintOptions options = new PrintOptions
		{
			AccountId = capabilities.SupportsAccountId == true ? account : null,
			ReleasePin = pin is not null && capabilities.MaxReleasePinLength >= pin.Length ? pin : null,
			BannerPages = capabilities.BannerPages.Contains(BannerPages.Start) ? BannerPages.Start : BannerPages.PrinterDefault,
		};

		using FileStream document = File.OpenRead(pdfPath);
		IPrintJob job = await printer.SubmitAsync(PrintContent.FromPdf(document), options);

		PrintJobStatus? last = null;

		await foreach (PrintJobStatus status in job.WatchStatusAsync())
		{
			last = status;
		}

		// Each count is null where the print system doesn't give it
		string sides = last?.ImpressionsCompleted is int impressions ? $"{impressions} sides" : "sides not counted";
		string sheets = last?.SheetsCompleted is int used ? $"{used} sheets" : "sheets not counted";

		Console.WriteLine($"Job {job.Id} {last?.State}: {sides}, {sheets}");

		if (last?.ColorImpressionsCompleted is int color && last.MonochromeImpressionsCompleted is int black)
		{
			Console.WriteLine($"{color} in colour, {black} in black");
		}
	}

	/// <summary>
	/// Waits for a job to finish, checking every two seconds, and reports whether it printed.
	/// </summary>
	/// <param name="job">The job.</param>
	/// <param name="cancellationToken">A token to stop waiting. It doesn't cancel the job.</param>
	/// <returns><see langword="true"/> if the job completed; <see langword="false"/> if it was cancelled or
	/// aborted.</returns>
	public static async Task<bool> WaitForJobAsync(IPrintJob job, CancellationToken cancellationToken)
	{
		PrintJobStatus? finalStatus = null;

		await foreach (PrintJobStatus status in job.WatchStatusAsync(TimeSpan.FromSeconds(2), cancellationToken))
		{
			finalStatus = status;
		}

		return finalStatus?.State == PrintJobState.Completed;
	}

	/// <summary>
	/// Cancels a job that hasn't finished within a minute.
	/// </summary>
	/// <param name="job">The job.</param>
	/// <returns>A task that completes when the job has finished or been cancelled.</returns>
	public static async Task CancelIfSlowAsync(IPrintJob job)
	{
		using CancellationTokenSource timeout = new CancellationTokenSource(TimeSpan.FromMinutes(1));

		try
		{
			await foreach (PrintJobStatus status in job.WatchStatusAsync(timeout.Token))
			{
				Console.WriteLine(status.State);
			}
		}
		catch (OperationCanceledException) when (timeout.IsCancellationRequested)
		{
			bool cancelled = await job.CancelAsync();

			Console.WriteLine(cancelled ? "Cancelled the job." : "The job had already finished.");
		}
	}

	/// <summary>
	/// Reports a printer's state each time it changes, such as when it runs out of paper, until cancelled.
	/// </summary>
	/// <param name="printer">The printer.</param>
	/// <param name="cancellationToken">A token to stop following the printer.</param>
	/// <returns>A task that completes when following has stopped.</returns>
	public static async Task FollowPrinterAsync(IPrinter printer, CancellationToken cancellationToken)
	{
		try
		{
			await foreach (PrinterStatus status in printer.WatchStatusAsync(cancellationToken))
			{
				string reasons = status.StateReasons.Count > 0 ? $" ({string.Join(", ", status.StateReasons)})" : string.Empty;

				Console.WriteLine($"{status.State}{reasons} {status.StateMessage}");
			}
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
			Console.WriteLine("Stopped following the printer.");
		}
	}

	/// <summary>
	/// Reports a printer's supplies and how full each is, and the alerts among its reasons.
	/// </summary>
	/// <param name="printer">The printer.</param>
	/// <param name="cancellationToken">A token to cancel the request.</param>
	/// <returns>A task that completes when the supplies have been reported.</returns>
	public static async Task ReportSuppliesAsync(IPrinter printer, CancellationToken cancellationToken)
	{
		PrinterStatus status = await printer.GetStatusAsync(cancellationToken);

		if (status.Supplies.Count == 0)
		{
			Console.WriteLine("The printer reports no supplies.");
		}

		foreach (PrinterSupply supply in status.Supplies)
		{
			string level = supply.Level is int percent ? $"{percent}%" : "level unknown";
			string fills = supply.IsReceptacle ? ", fills as it prints" : string.Empty;

			Console.WriteLine($"{supply.Name} ({supply.Type}): {level}{fills}");
		}

		foreach (string reason in status.StateReasons.Where(reason => reason.EndsWith("-warning", StringComparison.Ordinal) || reason.EndsWith("-error", StringComparison.Ordinal)))
		{
			Console.WriteLine($"Alert: {reason}");
		}
	}

	/// <summary>
	/// Sends a job held, so it waits until the application releases it, then releases it and follows it to the end,
	/// for at most five minutes.
	/// </summary>
	/// <param name="printer">The printer.</param>
	/// <param name="pdfPath">The PDF to print.</param>
	/// <returns>A task that completes when the job has finished, or following it has stopped.</returns>
	public static async Task PrintHeldThenReleaseAsync(IPrinter printer, string pdfPath)
	{
		// Not every printer can hold a job, and one that can't refuses it rather than printing it at once
		PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync();

		if (capabilities.SupportsHoldingJobs == false)
		{
			Console.WriteLine($"{printer.Info.Name} can't hold jobs.");

			return;
		}

		PrintOptions options = new PrintOptions { JobName = "Signed contract", Hold = true };

		using FileStream document = File.OpenRead(pdfPath);
		IPrintJob job = await printer.SubmitAsync(PrintContent.FromPdf(document), options);

		PrintJobStatus held = await job.GetStatusAsync();
		Console.WriteLine($"Job {job.Id} is {held.State}.");

		// Later, when the user is at the printer, or the paper is loaded
		bool released = await job.ReleaseAsync();
		Console.WriteLine(released ? "Released it." : "It wasn't held any more.");

		using CancellationTokenSource timeout = new CancellationTokenSource(TimeSpan.FromMinutes(5));

		try
		{
			await foreach (PrintJobStatus status in job.WatchStatusAsync(timeout.Token))
			{
				Console.WriteLine(status.State);
			}
		}
		catch (OperationCanceledException) when (timeout.IsCancellationRequested)
		{
			Console.WriteLine("Stopped following the job. It may still print.");
		}
	}

	/// <summary>
	/// Moves a job that is still waiting ahead of the waiting jobs with a lower priority, where the printer orders
	/// jobs by priority. It doesn't make it print next: other jobs may have the same priority, and on Windows 100 is 99.
	/// </summary>
	/// <param name="job">The job.</param>
	/// <returns>A task that completes when the priority has been changed, or not.</returns>
	public static async Task MoveAheadAsync(IPrintJob job)
	{
		bool moved = await job.SetPriorityAsync(PrintOptions.MaximumPriority);

		Console.WriteLine(moved ? "Moved it ahead of jobs with a lower priority." : "It has started printing, or has finished.");
	}

	/// <summary>
	/// Reports the status of a job submitted before the application restarted, from the IDs it stored then.
	/// </summary>
	/// <param name="catalog">The printer catalog.</param>
	/// <param name="printerId">The job's <see cref="IPrintJob.PrinterId"/>, as stored.</param>
	/// <param name="jobId">The job's <see cref="IPrintJob.Id"/>, as stored.</param>
	/// <param name="cancellationToken">A token to cancel the request.</param>
	/// <returns>A task that completes when the status has been reported.</returns>
	public static async Task ReportStoredJobAsync(IPrinterCatalog catalog, string printerId, string jobId, CancellationToken cancellationToken)
	{
		IPrinter printer = await catalog.GetPrinterAsync(printerId, cancellationToken);
		IPrintJob? job = await printer.GetJobAsync(jobId, cancellationToken);

		if (job is null)
		{
			// Print systems forget finished jobs, so it has most likely finished
			Console.WriteLine("The print system no longer knows the job.");

			return;
		}

		PrintJobStatus status = await job.GetStatusAsync(cancellationToken);
		Console.WriteLine(status.State);
	}

	/// <summary>
	/// Lists a printer's queue: the jobs waiting or printing, then the finished jobs the print system remembers.
	/// </summary>
	/// <param name="printer">The printer whose queue to list.</param>
	/// <param name="cancellationToken">A token to cancel the request.</param>
	/// <returns>A task that completes when the queue has been listed.</returns>
	public static async Task ListQueueAsync(IPrinter printer, CancellationToken cancellationToken)
	{
		PrintJobQuery query = new PrintJobQuery { IncludeFinished = true, Limit = 50 };
		IReadOnlyList<PrintJobInfo> jobs = await printer.GetJobsAsync(query, cancellationToken);

		foreach (PrintJobInfo job in jobs)
		{
			// Name and UserName are null where the print system keeps them private
			string finished = job.Status.IsTerminal ? "finished" : "in the queue";
			Console.WriteLine($"{job.JobId}  {job.Status.State} ({finished})  {job.Name ?? "(private)"}  {job.UserName}  {job.SubmittedAt:g}");
		}
	}
}
