---
title: Jobs for printers that are off
description: Keep jobs on disk while a network printer is off or can't be reached, and send them when it is back, for hours if need be, in order and never printed twice.
sidebar:
  order: 15
---

A network printer is sometimes off: switched off for the night, asleep behind a switch that dropped it, or rebooting after a firmware update. A Windows queue or a CUPS queue holds a job until its printer is back, but a printer reached directly, over [IPP](/docs/print-systems/network-printers/) or [port 9100](/docs/guides/printers-on-port-9100/), has nothing in front of it to wait. `SubmitAsync` throws `PrinterUnreachableException`, and the job is lost unless the application keeps it.

`Latiprimere.Outbox` keeps it. A job queued in the outbox is written to disk, sent at once if its printer is on, and otherwise tried again until the printer is back, for a day unless you say otherwise. It survives the application stopping and starting again.

```sh
dotnet add package Latiprimere.Outbox --prerelease
```

## When to use it

Use the outbox for jobs that must print even if the printer is off when they are made, such as an order's packing slip or a kitchen ticket, sent to printers your application reaches directly. It isn't needed for a Windows or CUPS queue on the same computer, which holds jobs itself, and it doesn't replace a print server: the jobs are sent only while your application runs.

## Set it up

Register the outbox with the folder its jobs wait in. The host starts it, sending what was left waiting, and stops it, letting a job being sent finish:

```csharp
HostApplicationBuilder builder = Host.CreateApplicationBuilder(args);

builder.Services.AddLatiprimere();
builder.Services.AddLatiprimereIpp(options => options.PrinterUris.Add(printerUri));
builder.Services.AddLatiprimereOutbox(options =>
{
	options.Directory = folder;                     // Readable by this user only; one process at a time
	options.RetryFor  = TimeSpan.FromHours(8);      // A day unless set
});
```

Without a host, make a `PrintOutbox` with the catalog and the options, and call `StartAsync` and `StopAsync` yourself.

A folder the outbox makes is readable by the current user only; one that exists is left as it is. One outbox at a time can use it, in this process or another: a second fails with `IOException` as it opens the folder, so give each process, and each instance of a web farm, its own.

## Queue a job

`EnqueueAsync` takes the printer's ID, as the catalog knows it, the document and the options, as `SubmitAsync` does. It returns once the job and its documents are on disk, so the stream can be closed and the file deleted:

```csharp
await using FileStream document = File.OpenRead(path);

OutboxJob job = await outbox.EnqueueAsync(printerId, PrintContent.FromPdf(document), new PrintOptions { JobName = Path.GetFileName(path) }, cancellationToken);
```

Several documents go in one job, as with `SubmitAsync`, through the overload that takes a list.

A job with a secret is refused with `NotSupportedException`, as the secret would be kept on disk: a PDF's password, `ReleasePin`, `AccountId` and `AccountingUserId`, and the vendor options that carry the same, `job-password`, `job-account-id` and `job-accounting-user-id` after `ipp:` or `cups:`. Send those jobs with `SubmitAsync`.

## What is retried

Only failures where nothing reached the printer, so a job can't print twice:

| Failure | Retried? |
| ------- | -------- |
| `PrinterUnreachableException`: the printer or the CUPS server in front of it refused the connection, didn't answer within the connect timeout, or its name didn't resolve | Yes |
| An IPP printer or a CUPS queue is busy, or isn't accepting jobs | Yes |
| No access token could be got, because `AccessTokenProvider` failed, as when the sign-in service can't be reached: `PrintAuthenticationException.IsCredentialUnavailable` is true | Yes |
| A printer found by its DNS-SD name, such as `ipp:dnssd:Office Laser`, isn't announced: it may be off | Yes |
| Any other `PrinterNotFoundException`: the ID is wrong, or isn't configured | No: the job fails at once |
| A refusal, such as an option the printer doesn't take, or a sign-in it needs | No |
| A connection lost or timed out during the upload, or a printer that can't be reached once it has taken one of the job's documents: the printer may have some of the job | No |

The first retry is 30 seconds after the first attempt, and each wait doubles, up to 5 minutes, made up to a fifth shorter at random so printers coming back after a power cut aren't all sent to at once. When `RetryFor` runs out, the job expires. Each printer's jobs are sent one at a time, in the order they were queued; a printer that is off holds up only its own.

When the application knows a printer is back, it needn't wait for the next attempt:

```csharp
await outbox.RetryNowAsync(printerId);
```

## Follow a job

`WatchStatusAsync` gives the job's status now, then each change, until it has finished or needs a decision:

```csharp
await foreach (OutboxJobStatus status in job.WatchStatusAsync(cancellationToken))
{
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
```

| State | Means |
| ----- | ----- |
| `Waiting` | Not sent yet: queued, or waiting for its next attempt |
| `Sending` | Being looked up and sent |
| `Sent` | The printer took it. `PrinterJobId` is its ID there |
| `Failed` | It failed in a way that retrying wouldn't mend; `Reason` says how |
| `Expired` | Not sent within `RetryFor` |
| `Canceled` | Canceled while it waited |
| `Unknown` | The application stopped while it was being sent, so it may have printed |

The outbox's work ends once the printer has the job. Follow it there, as any job, by the ID the outbox gives:

```csharp
IPrinter printer = await catalog.GetPrinterAsync(status.PrinterId, cancellationToken);
IPrintJob? printed = await printer.GetJobAsync(status.PrinterJobId!, cancellationToken);
```

`GetJobAsync` and `GetJobsAsync` on the outbox give the jobs in it, waiting or finished in the last `KeepFinishedFor`, a week unless set. A finished job's documents are deleted at once, and its record when `KeepFinishedFor` has passed.

## Jobs that may have printed

A job being sent when the application crashed, or was stopped without waiting, may or may not have reached the printer. The outbox never risks printing it twice: it is `Unknown` when the outbox next opens the folder, and stays so until someone decides. Cancel it once someone has checked that it printed:

```csharp
foreach (OutboxJob job in await outbox.GetJobsAsync(cancellationToken))
{
	OutboxJobStatus status = await job.GetStatusAsync(cancellationToken);

	if (status.State == OutboxJobState.Unknown)
	{
		await job.CancelAsync(cancellationToken);
	}
}
```

Or set `ResendUnknown` to send such jobs again as the outbox starts, where a page printed twice matters less than one not printed.

## Tracing and metrics

The outbox reports under the `Latiprimere` source and meter, as the rest of Latiprimere does ([Tracing, metrics and health checks](/docs/guides/tracing-metrics-and-health-checks/)), each with the printer's ID in `latiprimere.printer.id`:

| Name | What it is |
| ---- | ---------- |
| `latiprimere.outbox.send` | A span for each attempt, with its outcome in `latiprimere.outbox.outcome` |
| `latiprimere.outbox.attempts` | Attempts, by outcome: `sent`, `retried`, `failed`, `expired`, `interrupted` or `abandoned` |
| `latiprimere.outbox.jobs` | The jobs in the outbox not finished, by state |
| `latiprimere.outbox.jobs.finished` | Jobs finished, by state |
| `latiprimere.outbox.job.queue_duration` | Seconds from queued to sent |

A `latiprimere.outbox.jobs` that keeps growing for one printer says it has been off for a while.

## From the command line

The [CLI sample](https://github.com/bananocraft-miner82/Latiprimere/tree/main/samples/Latiprimere.Cli) has the outbox too: `outbox print` queues a job and sends it, trying again until the printer is back, `outbox run` sends what is waiting, and `outbox list` and `outbox cancel` show and cancel jobs. The folder is in `LATIPRIMERE_OUTBOX`.

The code on this page is in [JobsForPrintersThatAreOff.cs](https://github.com/bananocraft-miner82/Latiprimere/blob/main/samples/Latiprimere.Examples/JobsForPrintersThatAreOff.cs).
