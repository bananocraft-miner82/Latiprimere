using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Latiprimere;
using Latiprimere.Outbox;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace LatiprimereExamples;

/// <summary>
/// The examples from "Jobs for printers that are off": the durable outbox, Latiprimere.Outbox, which keeps a job on
/// disk while its printer can't be reached and sends it once the printer is back.
/// </summary>
internal static class JobsForPrintersThatAreOff
{
	/// <summary>
	/// Registers Latiprimere with a network printer by its address, and the outbox, which the host starts and stops:
	/// a worker service's host, or a web app's.
	/// </summary>
	/// <param name="args">The command line.</param>
	/// <param name="printerUri">The printer's address, such as <c>ipp://192.168.1.20/ipp/print</c>.</param>
	/// <param name="folder">Where the jobs wait.</param>
	/// <returns>The host, which the caller runs and disposes.</returns>
	public static IHost BuildHost(string[] args, Uri printerUri, string folder)
	{
		HostApplicationBuilder builder = Host.CreateApplicationBuilder(args);

		builder.Services.AddLatiprimere();
		builder.Services.AddLatiprimereIpp(options => options.PrinterUris.Add(printerUri));
		builder.Services.AddLatiprimereOutbox(options =>
		{
			options.Directory = folder;                     // Readable by this user only; one process at a time
			options.RetryFor  = TimeSpan.FromHours(8);      // A day unless set
		});

		return builder.Build();
	}

	/// <summary>
	/// Queues a PDF for a printer. The outbox has its own copy once this returns, so the file can be deleted.
	/// </summary>
	/// <param name="outbox">The outbox.</param>
	/// <param name="printerId">The printer, as the catalog knows it.</param>
	/// <param name="path">The PDF.</param>
	/// <param name="cancellationToken">A token to stop queueing it.</param>
	/// <returns>The job.</returns>
	public static async Task<OutboxJob> QueueAsync(PrintOutbox outbox, string printerId, string path, CancellationToken cancellationToken)
	{
		await using FileStream document = File.OpenRead(path);

		return await outbox.EnqueueAsync(printerId, PrintContent.FromPdf(document), new PrintOptions { JobName = Path.GetFileName(path) }, cancellationToken);
	}

	/// <summary>
	/// Follows a job in the outbox until it is sent, has failed, or needs a decision.
	/// </summary>
	/// <param name="job">The job.</param>
	/// <param name="cancellationToken">A token to stop following it; the job carries on.</param>
	/// <returns>Its status at the end.</returns>
	public static async Task<OutboxJobStatus> FollowAsync(OutboxJob job, CancellationToken cancellationToken)
	{
		OutboxJobStatus last = await job.GetStatusAsync(cancellationToken);

		await foreach (OutboxJobStatus status in job.WatchStatusAsync(cancellationToken))
		{
			last = status;

			switch (status.State)
			{
				case OutboxJobState.Waiting when status.Attempts > 0:
					Console.WriteLine($"Waiting: tried {status.Attempts} times, next at {status.NextAttemptAt:T}. {status.Reason}");
					break;

				case OutboxJobState.Sent:
					Console.WriteLine($"Sent as the printer's job {status.PrinterJobId}.");
					break;

				case OutboxJobState.Failed or OutboxJobState.Expired:
					Console.WriteLine($"{status.State}: {status.Reason}");
					break;

				case OutboxJobState.Unknown:
					// Stopped while it was being sent: it may have printed, so the outbox doesn't send it again
					Console.WriteLine($"Unknown: {status.Reason} Check the printer, then cancel the job or send it again.");
					break;
			}
		}

		return last;
	}

	/// <summary>
	/// Follows a sent job on the printer, as any job: the outbox's work ends once the printer has it.
	/// </summary>
	/// <param name="catalog">The printer catalog.</param>
	/// <param name="status">The job's status in the outbox, once sent.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>The job on the printer, or <see langword="null"/> if the printer no longer knows it.</returns>
	public static async Task<IPrintJob?> FindOnPrinterAsync(IPrinterCatalog catalog, OutboxJobStatus status, CancellationToken cancellationToken)
	{
		if (status.PrinterJobId is not string printerJobId)
		{
			return null;
		}

		IPrinter printer = await catalog.GetPrinterAsync(status.PrinterId, cancellationToken);

		return await printer.GetJobAsync(printerJobId, cancellationToken);
	}

	/// <summary>
	/// Cancels the jobs left <see cref="OutboxJobState.Unknown"/> by a crash, once someone has checked they printed.
	/// </summary>
	/// <param name="outbox">The outbox.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>The jobs canceled.</returns>
	public static async Task<IReadOnlyList<OutboxJob>> CancelUnknownAsync(PrintOutbox outbox, CancellationToken cancellationToken)
	{
		List<OutboxJob> canceled = [];

		foreach (OutboxJob job in await outbox.GetJobsAsync(cancellationToken))
		{
			OutboxJobStatus status = await job.GetStatusAsync(cancellationToken);

			if (status.State == OutboxJobState.Unknown && await job.CancelAsync(cancellationToken))
			{
				canceled.Add(job);
			}
		}

		return canceled;
	}

	/// <summary>
	/// Queues a PDF for a network printer, runs the outbox until the job has finished, and finds it on the printer.
	/// </summary>
	/// <param name="printerUri">The printer's address.</param>
	/// <param name="folder">Where the job waits.</param>
	/// <param name="path">The PDF.</param>
	/// <returns>A task that completes once the job has finished.</returns>
	public static async Task RunAsync(Uri printerUri, string folder, string path)
	{
		using IHost app = JobsForPrintersThatAreOff.BuildHost([], printerUri, folder);
		await app.StartAsync();

		PrintOutbox outbox = app.Services.GetRequiredService<PrintOutbox>();
		OutboxJob job = await JobsForPrintersThatAreOff.QueueAsync(outbox, "ipp:" + printerUri.AbsoluteUri, path, CancellationToken.None);
		Console.WriteLine($"Queued job {job.Id} in {folder}.");

		OutboxJobStatus status = await JobsForPrintersThatAreOff.FollowAsync(job, CancellationToken.None);
		IPrintJob? printed = await JobsForPrintersThatAreOff.FindOnPrinterAsync(app.Services.GetRequiredService<IPrinterCatalog>(), status, CancellationToken.None);

		if (printed is not null)
		{
			Console.WriteLine($"On the printer: {(await printed.GetStatusAsync()).State}.");
		}

		await app.StopAsync();
	}
}
