---
title: Tracing, metrics and health checks
description: See Latiprimere's work in OpenTelemetry traces and metrics, and report whether a printer is ready through a health check.
sidebar:
  order: 14
---

Latiprimere emits traces and metrics through `System.Diagnostics`, the APIs OpenTelemetry and other monitoring tools listen to. A trace shows how long a request spent printing, down to each request to the printer. Metrics show how many jobs went out, how many failed and why, and how long printing takes. Nothing is emitted until something listens, so an application that doesn't pays almost nothing.

## Turn it on

Every Latiprimere package emits under one name, `Latiprimere`, which `LatiprimereTelemetry.Name` holds. With the `OpenTelemetry.Extensions.Hosting` package, listen to it for both:

```csharp
builder.Services.AddOpenTelemetry()
	.WithTracing(tracing => tracing
		.AddSource(LatiprimereTelemetry.Name)
		.AddHttpClientInstrumentation())
	.WithMetrics(metrics => metrics.AddMeter(LatiprimereTelemetry.Name));
```

Add an exporter to send them on, such as OTLP. With HTTP client instrumentation, or any listener to `System.Net.Http`, the requests to network printers and CUPS servers appear beneath Latiprimere's spans.

Spans and metrics come from the catalog's printers and jobs, so a printer must come from `IPrinterCatalog` to have its spans. A printer used through an `IPrintSystem` directly still counts its busy retries.

## Spans

One span for each operation your application starts:

| Span | For |
|---|---|
| `latiprimere.catalog.list` | `GetPrintersAsync` and `GetPrinterListingAsync` |
| `latiprimere.catalog.get_printer` | `GetPrinterAsync` and `GetDefaultPrinterAsync` |
| `latiprimere.printer.get_capabilities` | `GetCapabilitiesAsync` and `GetPrintableAreaAsync` |
| `latiprimere.job.submit` | `SubmitAsync` and `PrintTestPageAsync`, until the print system has the job |
| `latiprimere.job.cancel` | `CancelAsync` |

Status reads aren't spans: following a job reads its status every second or so, which would bury a trace in near-identical spans.

Their attributes:

| Attribute | Value |
|---|---|
| `latiprimere.print_system` | The print system: `IPP`, `CUPS` or `Windows spooler` |
| `latiprimere.printer.id` | The printer's ID |
| `latiprimere.job.id` | The job's ID, once the print system has the job |
| `latiprimere.document.format` | `pdf`, `raw`, `jpeg`, `png` or `text` |
| `latiprimere.document.format_sent` | For network printers and CUPS, the MIME type the document went as, such as `image/pwg-raster` for a PDF sent as raster |
| `latiprimere.windows.route` | On Windows, `ipp` when a PDF went straight to the queue's printer, `driver` when it went through the driver |
| `latiprimere.job.canceled` | On a cancellation, whether it was in time |
| `error.type` | On a failure, the exception's full type name, with the span's status set to error and an `exception` event carrying the type. Not its message, which may repeat a value you gave, such as a vendor option's: the logs have it |
| `latiprimere.caller_canceled` | `true` when your own cancellation token ended the operation. That isn't a failure, so the span's status isn't set to error |

And their events:

| Event | When |
|---|---|
| `latiprimere.print_system.skipped` | A print system failed while listing printers or finding the default, with its name and `error.type` |
| `latiprimere.ipp.busy_retry` | A busy printer is sent the job again, with the wait before it |
| `latiprimere.windows.ipp_fallback` | A job meant for a Windows queue's printer over IPP goes through the driver instead |

## Metrics

| Instrument | Kind, unit | Attributes | Counts |
|---|---|---|---|
| `latiprimere.job.submit.duration` | histogram, `s` | `latiprimere.print_system`, `latiprimere.document.format`, `error.type` on failure | Each submission and how long it took. Its count is the jobs submitted; with `error.type`, those that failed. A submission your own token cancelled isn't measured |
| `latiprimere.job.finished` | counter, `{job}` | `latiprimere.print_system`, `latiprimere.job.state` (`completed`, `canceled`, `aborted`) | Each job submitted through the catalog whose final state your application read |
| `latiprimere.catalog.print_system.skipped` | counter, `{print_system}` | `latiprimere.print_system`, `error.type` | Each print system skipped while listing printers or finding the default |
| `latiprimere.ipp.busy_retries` | counter, `{retry}` | none | Each time a busy printer was sent a job again |

A job's final state is counted only when your application reads it, with `GetStatusAsync` or `WatchStatusAsync`, from the `IPrintJob` that `SubmitAsync` or `PrintTestPageAsync` returned: the catalog doesn't follow jobs on its own. It counts once, however often its final state is read. A job looked up by its ID with `GetJobAsync` isn't counted, as an application following a job by its ID looks it up afresh each time, and would count it each time.

Metrics carry no printer ID, as every printer found on the network would add time series. Traces carry it.

## What is never recorded

Not the document, the job's name (`PrintOptions.JobName`), its output file, a PDF's password, credentials, or vendor option values. Only the print system, the printer's and job's IDs, the document's format, and the kind of failure, by its exception's type, never its message. A printer's ID names a queue or a printer's address. Latiprimere's print systems refuse an address with a user name or password in it, and any that an ID has, as one an application looks up or one from a print system of its own, are left out of what's recorded.

## Health checks

The `Latiprimere.HealthChecks` package reports whether a printer is ready, through `Microsoft.Extensions.Diagnostics.HealthChecks`, for ASP.NET Core's health endpoints or a worker service's own checks:

```bash
dotnet add package Latiprimere.HealthChecks --prerelease
```

```csharp
builder.Services.AddLatiprimere();
builder.Services.AddLatiprimereIpp();

builder.Services.AddHealthChecks()
	.AddLatiprimerePrinter("ipp:dnssd:Office Laser", tags: ["ready"]);

app.MapHealthChecks("/health");
```

Each check finds the printer through the catalog and reads its status:

- **Healthy** when the printer is idle or printing and doesn't say it refuses jobs.
- **Degraded** when it answers but is stopped, refuses jobs, or doesn't say its state, as a Windows queue whose printer is off may not.
- **Unhealthy**, or the `failureStatus` you give, when it can't be found or read, with the exception.

The printer's state, its message, its reasons and whether it takes jobs are in the result's data, and its supplies under `supplies` when it reports any. A low or empty supply doesn't change the result, as a printer low on ink still prints. To mark a printer degraded when its toner runs low, write a check of your own that reads `GetStatusAsync` and looks for `toner-low-warning` among its reasons. The check is named `latiprimere:` and the printer's ID, unless you give it a name.

Each run does what printing would:

- **It asks the printer.** Each run looks the printer up and reads its status, a request to a network printer or CUPS server. A printer named by `ipp:dnssd:` is tried at the address it was last seen at, and if that doesn't answer, searched for on the network, which takes up to two seconds (`IppNetworkOptions.DiscoveryDuration`). Give the check a `timeout`, and don't probe more often than you'd want the printer asked.
- **It appears in traces.** Each run is a `latiprimere.catalog.get_printer` span, so a probe every few seconds adds a span every few seconds. Filter health checks' spans out in your sampler if they are noise.
- **Its data may say more than you want public.** ASP.NET Core's default response writer shows only the overall status. A writer that shows each check's description and data shows the printer's ID, which may be an internal address, and its state message: keep such an endpoint private.
