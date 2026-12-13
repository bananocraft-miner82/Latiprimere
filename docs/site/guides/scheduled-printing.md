---
title: Printing later, on a schedule
description: Print a PDF at a time you choose from a background service, with Hangfire scheduling the work and Serilog writing the log, either sending it when it's due or holding it on the printer until then.
sidebar:
  order: 13
---

Some documents should print later: a picking list at the start of the morning shift, a report once the day's figures are in, a document that waits until someone is at the printer. Latiprimere prints when asked, so the waiting is your application's. This guide uses [Hangfire](https://www.hangfire.io/) to schedule it, and [Serilog](https://serilog.net/) to log what happened, in a background service that could run in a container.

:::caution[Examples only]
Hangfire and Serilog are named as examples only. Latiprimere doesn't depend on either, recommend them, or support them, and we haven't checked whether their licences suit your application. Hangfire is under the LGPL-3.0, or a commercial licence for private changes to it, and Serilog under the Apache-2.0. **Establish whether a library's licensing is right for you before you use it.** Other schedulers, such as Quartz.NET or a `BackgroundService` of your own, and other logging libraries work the same way.
:::

## Two ways to print later

| | Send it when it's due | Send it now, held, and release it when it's due |
| --- | --- | --- |
| Where the document waits | With your application | On the printer, or in the CUPS or Windows queue |
| Printers | Any | Those that can hold jobs: `SupportsHoldingJobs` |
| If the printer is off until then | It's sent when it's due, or fails then | It must take the job now |
| Who can see it waiting | Only your application | Anyone who can see the printer's queue, who can also release or cancel it there |
| A change of mind | Delete the scheduled job | Cancel the held job |

Sending it when it's due suits most applications. Holding it suits a document that should be on the printer already, ready for a release at the printer or by your application. See [Hold, release, restart and reorder a job](/docs/guides/print-options-and-jobs/#hold-release-restart-and-reorder-a-job).

Printers and print systems have times of day of their own for holding a job, such as `night`. They differ from one to the next, so Latiprimere has no time to hold until: your application decides when.

## Register everything

The sample is a console app on the .NET Generic Host. Serilog takes the place of the host's logging; Latiprimere and Hangfire both log through `Microsoft.Extensions.Logging`, so their messages reach Serilog with no change:

```csharp
// The arguments are this sample's own, so they aren't passed on to the host as configuration
HostApplicationBuilder builder = Host.CreateApplicationBuilder();

// Serilog takes the place of the host's own logging. Latiprimere and Hangfire log through
// Microsoft.Extensions.Logging, so their messages reach it with no change.
builder.Services.AddSerilog
(
	logger => logger
		.MinimumLevel.Information()
		.MinimumLevel.Override("Hangfire", LogEventLevel.Warning) // Hangfire is chatty at Information
		.Enrich.FromLogContext()
		.WriteTo.Console(formatProvider: CultureInfo.InvariantCulture)
);

builder.Services.AddLatiprimere();
builder.Services.AddLatiprimereCups();
builder.Services.AddLatiprimereWindows();
builder.Services.AddLatiprimerePdfium();

// In-memory storage loses scheduled prints when the application stops. Use storage that lasts, such as
// SQL Server, PostgreSQL or Redis, for prints that must happen.
builder.Services.AddHangfire(configuration => configuration.UseInMemoryStorage());
builder.Services.AddHangfireServer();
builder.Services.AddSingleton<PrintScheduler>();
```

The packages are `Hangfire.NetCore`, `Hangfire.InMemory`, `Serilog.Extensions.Hosting` and `Serilog.Sinks.Console`. Latiprimere's log categories all start with `Latiprimere`, so `.MinimumLevel.Override("Latiprimere", LogEventLevel.Debug)` shows more of what it does: see [Logging](/docs/guides/logging/#categories).

Hangfire.Core 1.8 asks for Newtonsoft.Json 11.0.1, which has a [known vulnerability](https://github.com/advisories/GHSA-5crp-9r3c-p9vr). The sample references Newtonsoft.Json 13.0.4 itself, so that version is used instead.

## Send it when it's due

Hangfire stores each scheduled job's arguments until it runs, so give it IDs and paths, not documents. Keep a copy of the PDF where it will still be when it's due, and schedule a call that sends it:

```csharp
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
```

When it's due, Hangfire creates `ScheduledPrints` through dependency injection and calls `PrintAsync`, which sends the PDF and deletes the copy:

```csharp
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
```

Hangfire retries a job that throws, so a printer that's busy or asleep when the print is due gets another chance. A retry must not print a document twice: deleting the copy once it's sent is what stops that here. A `NotSupportedException` means the printer can't do what was asked, such as print a PDF on a text-only driver, and would be refused every time, so it isn't retried: Hangfire marks the job failed at once, and the copy is kept for you to deal with. See [Errors and troubleshooting](/docs/guides/errors-and-troubleshooting/).

Hangfire stores the path with the job, and a storage shared with other applications can be written by them. `IsWaitingCopy` checks that the path, once resolved, is directly in the waiting folder, so a job someone else wrote can't make the worker send or delete another file.

## Send it now, held, and release it when it's due

Check that the printer can hold a job, send it with `Hold`, and schedule its release. Only the printer's and the job's IDs are stored:

```csharp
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
```

When it's due, the job is found again by its ID and released. By then someone may have cancelled or released it, so neither is an error:

```csharp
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
```

Releasing a job twice does nothing the second time, so retrying `ReleaseAsync` is safe.

## Things to decide for your app

- **Storage that lasts.** With in-memory storage, a scheduled print is lost when the application stops: a copy waiting to be sent stays in the folder with nothing to send it, and a held job stays held. Use one of Hangfire's lasting storages, and keep waiting PDFs somewhere that lasts too, such as a folder of your own or a database, rather than the temporary folder.
- **Time zones.** Hangfire keeps the time as UTC. "7:30 every morning" depends on whose morning: store times with their offset, or give a recurring job its time zone with `RecurringJobOptions.TimeZone`.
- **Recurring prints.** For a report every morning, a recurring job that makes the PDF and sends it at once needs no waiting folder: see [Printing PDFs from other libraries](/docs/guides/printing-pdfs-from-other-libraries/).
- **Following the job.** `PrintAsync` ends once the printer has taken the job. To know it printed, follow it as [Printing from a web app or background service](/docs/guides/web-app-and-background-service/#the-worker) does, or store the printer's and job's IDs and check later with `GetJobAsync`.
- **Who may schedule what.** Printer IDs given by users are looked up in the catalog, never used as addresses; leave `AllowAnyPrinterUri` and `AllowAnyPrinterName` off, as they are by default. Hangfire's dashboard, if you add it, can run and delete jobs: protect it as its documentation says.
- **Logs.** Serilog writes where its sinks say. The sample writes to the console, which suits a container; job names may be file names that say something about the document, so choose what's logged with that in mind.

## Try it

Find a printer's ID with the command-line sample, then schedule a PDF to it. From a clone of the repository:

```bash
dotnet run --project samples/Latiprimere.Cli -f net10.0 -- list
dotnet run --project samples/Latiprimere.ScheduledPrinting -f net10.0 -- print-at <printer-id> invoice.pdf 2
```

`print-at` sends the PDF in 2 minutes; `hold-until` sends it now, held, and releases it in 2 minutes. The time can also be a date and time, such as `2026-12-12T07:30`. Leave the sample running until the print is due: the log shows it being scheduled, sent or released.

The code on this page is in [Program.cs](https://github.com/bananocraft-miner82/Latiprimere/blob/main/samples/Latiprimere.ScheduledPrinting/Program.cs), [PrintScheduler.cs](https://github.com/bananocraft-miner82/Latiprimere/blob/main/samples/Latiprimere.ScheduledPrinting/PrintScheduler.cs) and [ScheduledPrints.cs](https://github.com/bananocraft-miner82/Latiprimere/blob/main/samples/Latiprimere.ScheduledPrinting/ScheduledPrints.cs).
