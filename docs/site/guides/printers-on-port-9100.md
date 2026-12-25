---
title: Printers on port 9100
description: Send ZPL, ESC/POS and other raw printer data straight to label and receipt printers on port 9100, with no print queue set up and no driver.
sidebar:
  order: 10
---

Most network label and receipt printers, and many office printers, take jobs on TCP port 9100: the computer connects, sends the printer's own language, and closes the connection. The protocol is called AppSocket; some makers call it JetDirect, or raw port 9100. `Latiprimere.AppSocket` prints this way, with no driver, no CUPS queue and no Windows printer set up, which suits containers, servers and point-of-sale terminals. Build the data with the [ZPL and ESC/POS builders](/docs/guides/labels-and-receipts/).

```sh
dotnet add package Latiprimere.AppSocket --prerelease
```

## When to use it

Where a printer already has a Windows or CUPS queue, print through the queue: it reports more, such as whether the printer is out of paper, and holds jobs while the printer is off; without one, [the outbox](/docs/guides/jobs-for-printers-that-are-off/) can. Use port 9100 when there is no queue and you would rather not set one up, or for a printer that speaks [IPP](/docs/print-systems/network-printers/) badly or not at all, as many label printers do.

## Set it up

Add each printer by its address, a `socket://` URI. The port is 9100 unless the address gives another:

```csharp
ServiceCollection services = new ServiceCollection();

services.AddLatiprimere();
services.AddLatiprimereAppSocket(options =>
{
	options.Printers.Add(new AppSocketPrinterSettings
	{
		Address      = new Uri("socket://192.168.1.30"), // Port 9100 unless the address gives another
		Name         = "Dock 3 labels",
		Location     = "Warehouse, dock 3",
		MakeAndModel = "Zebra ZD421"
	});

	options.Printers.Add(new AppSocketPrinterSettings { Address = new Uri("socket://192.168.1.31"), Name = "Till 1" });

	options.BusyRetryDuration = TimeSpan.FromMinutes(1); // A printer serving another computer refuses for a while
});
```

The printers are listed with the rest, as the catalog lists every print system's. A printer's ID is its address with the port written out, such as `socket://192.168.1.30:9100`, and never changes. Name, location and model are only shown: the printer can't be asked for them. Set `DefaultPrinterAddress` to one of the printers' addresses to make it the default.

Without dependency injection, pass the same settings to `AppSocketPrintSystemFactory.Create(new AppSocketOptions { … }, loggerFactory)`, with no logger factory if you don't log, and dispose the print system when you've finished.

## Print a label

Send raw data, such as a label from `ZplLabel`:

```csharp
IPrinter printer = await catalog.GetPrinterAsync("socket://192.168.1.30:9100");

ZplLabel label = new ZplLabel(new ZplLabelSettings { WidthMillimeters = 102, LengthMillimeters = 152 })
	.Text(50, 50, $"Order {orderNumber}", ZplFont.Scalable(40))
	.Code128(50, 110, orderNumber, heightDots: 100);

IPrintJob job = await printer.SubmitAsync(label.ToPrintContent(copies: 2), new PrintOptions { JobName = $"Order {orderNumber}" });

PrintJobStatus status = await job.GetStatusAsync();
Console.WriteLine($"Job {job.Id}: {status.State}. {status.StateMessage}");
```

`SubmitAsync` returns once the data has been sent and the printer has closed the connection, or after `CloseTimeout` if it doesn't. The printer takes only raw data, so a PDF, an image or text is refused with `NotSupportedException` before anything is sent: build a label or receipt instead, or print through a queue that has a driver.

The printer follows the commands in the data, so `PrintOptions` settings have no effect, except `JobName`, which names the job in Latiprimere's list. `GetCapabilitiesAsync` says so: raw data is its only format, and `AppliedOptions` is `JobName` alone. Set copies, darkness and paper in the data, as `ToPrintContent(copies: 2)` does.

## What a job's status means

A printer on port 9100 says nothing about a job. So once it is sent, its state is `Completed`, with the message "Sent to the printer. AppSocket printers don't report whether a job printed." That is all Latiprimere can know: a printer that is out of labels takes the data and prints nothing. If you need to know, ask the printer in its own language, such as ZPL's `~HS`, or print through a Windows or CUPS queue.

Jobs are kept in memory while the print system is open: every unfinished job, and the last 100 finished for each printer, which `GetJobsAsync` lists. A job waiting for another to finish can be cancelled, and so can one being sent, which stops sending at once; what the printer already has, it may print.

## What a printer's status means

`GetStatusAsync` opens a connection and closes it again, without sending anything:

- `Idle` if the printer took the connection.
- `Unknown` if it refused it, with a message saying so: it may be busy with another computer's job, or not take raw jobs on that port.
- A `PrintException` if it can't be reached, or doesn't answer within `ConnectTimeout`.
- `Processing`, without connecting, while one of your jobs is being sent to it or is waiting for it to take the connection. The check waits its turn like a job, so it never takes the printer's one connection from a job of yours.

It says nothing about paper or errors. Set `CheckConnectionForStatus = false` to never connect: the status is then `Unknown`, or `Processing` while a job is being sent. Some printers print a blank label, or log an error, for a connection that sends nothing; turn the check off for those.

## One job at a time

A printer on port 9100 takes one connection at a time, so Latiprimere sends one job at a time to each printer, and the others wait their turn. A printer busy with another computer's job refuses the connection, so Latiprimere tries again, every second, until `BusyRetryDuration` runs out: two minutes by default, or zero to try once.

Only a refused connection, or one reset while the first 64 KiB of the job is being sent, is tried again, and never once more of the job has gone. A printer that resets the connection as soon as it takes it, as some busy ones do, is the usual case, but one that took part of that first 64 KiB before resetting gets it again, and may print that part twice. The stream needn't be seekable.

## Only known addresses, unless you allow any

By default, `GetPrinterAsync` finds only the printers in `Printers`. An ID with any other address finds no printer, without connecting to it.

That matters when printer IDs come from outside your application, such as from a web request. If any address were accepted, anyone who can send you an ID could make your server connect to any host and port, and send it data, an attack called server-side request forgery. Set `AllowAnyPrinterAddress = true` only when every printer ID your application looks up is trusted.

## Other settings

| Setting              | Default     | What it does |
| -------------------- | ----------- | ------------ |
| `ConnectTimeout`     | 10 seconds  | How long to wait for a connection to open. |
| `UploadStallTimeout` | 5 minutes   | How long a printer may go without taking any more of a job before the job fails. The job is written 64 KiB at a time, and each part must be taken within this time, so a printer that reads a large job slowly is cut short only if it takes less than 64 KiB in that time. `Timeout.InfiniteTimeSpan` waits as long as it takes. |
| `CloseTimeout`       | 10 seconds  | How long to wait, once a job is sent, for the printer to close the connection. Waiting lets the printer take the last of the data; zero doesn't wait. The job is sent either way. |

The code on this page is in [PrintersOnPort9100.cs](https://github.com/bananocraft-miner82/Latiprimere/blob/main/samples/Latiprimere.Examples/PrintersOnPort9100.cs).
