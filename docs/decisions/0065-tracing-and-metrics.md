# 0065: Tracing and metrics

- Status: Accepted
- Date: 2026-12-01

## Context

The plan's tier 1, item 5: "an `ActivitySource` and a `Meter`, through `System.Diagnostics`, so OpenTelemetry sees jobs submitted, failures, durations and retries", in the layer the catalog puts around every printer ([ADR 0055](0055-catalog-printers.md)). Logging is Latiprimere's only telemetry today. A back-office service or a fleet of kiosks wants to see on a dashboard how many jobs went out, how many failed and why, and how long printing takes, and to see a slow request's time spent at the printer in its trace.

What exists:
- **The catalog's own printers and jobs** (`CatalogPrinter`, `CatalogPrintJob`) wrap every printer and job an application gets from `IPrinterCatalog`. Every submission, status read and cancellation passes through them, whatever the print system. They don't know which print system a printer came from, though its ID's prefix (`ipp:`, `cups:`, `windows:`) says.
- **Retries and fallbacks happen inside the adapters,** out of the catalog's sight: IPP resends a job while the printer is busy ([ADR 0017](0017-retry-busy-ipp-printers.md)), sends a PDF as raster to a printer that doesn't take PDF ([ADR 0035](0035-printing-pdfs-as-raster.md)), and a Windows queue may route a PDF over IPP and fall back to its driver ([ADR 0027](0027-direct-ipp-for-windows-queues.md)). Each is logged.
- **IPP and CUPS requests go through `HttpClient`,** which in .NET emits its own spans and metrics (`System.Net.Http`) to anyone listening. So a span of Latiprimere's around a submission would have the HTTP requests beneath it without more work.
- **No new dependency is needed:** `ActivitySource` and `Meter` are in `System.Diagnostics` and `System.Diagnostics.Metrics`, part of .NET 10 and 11, and work with trimming and Native AOT. They cost almost nothing when nobody listens: `StartActivity` returns `null`, and an instrument with no listener records nothing.
- **There are no OpenTelemetry semantic conventions for printing,** so the names are Latiprimere's own. OpenTelemetry's general rules apply: lowercase names in dotted namespaces, durations as histograms in seconds, counters without a `_total` suffix, and `error.type` for the kind of failure. Its instrumentation scope is the library's name.

Each name becomes a commitment once published: dashboards and alerts are built on them. That is the reason to settle them before 1.0, though adding them after would break no code.

## Decision

Owner, 2026-12-01: "Let's build all of these now and not wait for 1.0": D1 to D4 as recommended, and D5 and D6 changed, as below.

**D1. Where it is emitted.** Recommended: the catalog's layer owns the spans and the job metrics, as the plan says, so every print system gets them the same way. The adapters add what only they know to the span that is current, `Activity.Current`, as attributes and events, and count their retries on the same meter (D4):
- IPP: each busy retry as an event, and the document format actually sent, such as `image/pwg-raster` for a PDF sent as raster;
- Windows: whether a PDF went over IPP or through the driver, and a fallback to the driver as an event.

Printers used through an `IPrintSystem` directly, without the catalog, get the adapters' metrics but no spans of their own.
- *Alternatives:* every adapter emits everything, which repeats the same code in three places and lets the names drift apart; or the catalog alone, which can't see retries or routes.

**D2. The names to listen to.** Recommended: one `ActivitySource` and one `Meter`, both named `Latiprimere`, with the package's version. Each package creates its own instances under that name, which .NET and OpenTelemetry allow, so an application turns everything on with two lines:

```csharp
builder.Services.AddOpenTelemetry()
	.WithTracing(tracing => tracing.AddSource("Latiprimere"))
	.WithMetrics(metrics => metrics.AddMeter("Latiprimere"));
```

The name is public as `LatiprimereTelemetry.Name` in `Latiprimere.Abstractions`, a `static readonly string` as CONTRIBUTING.md asks, so the adapters and applications needn't type it.
- *Alternative:* a name for each package (`Latiprimere`, `Latiprimere.Ipp`, `Latiprimere.Windows`), which says where each measurement came from but asks applications for a wildcard or a list of names.

**D3. Spans.** Recommended: one span for each operation an application starts, not for status reads:

| Span | For |
|---|---|
| `latiprimere.catalog.list` | `GetPrintersAsync` and `GetPrinterListingAsync`, with each skipped print system as an event |
| `latiprimere.catalog.get_printer` | `GetPrinterAsync` and `GetDefaultPrinterAsync` |
| `latiprimere.printer.get_capabilities` | `GetCapabilitiesAsync` and `GetPrintableAreaAsync` |
| `latiprimere.job.submit` | `SubmitAsync` and `PrintTestPageAsync`, from the call until the print system has the job |
| `latiprimere.job.cancel` | `CancelAsync` |

- **Not status reads:** `GetStatusAsync` and the watch members read every second or so for as long as a job prints, which would bury a trace in near-identical spans. A job's final state is recorded on the job's metrics instead (D4), and as an event on the span that is current when it is seen.
- **Attributes:** `latiprimere.print_system` (`IPP`, `CUPS`, `Windows spooler`, as `IPrintSystem.Name` gives it), `latiprimere.printer.id`, `latiprimere.job.id` once known, `latiprimere.document.format` (`pdf`, `raw`, `jpeg`, `png`, `text`), and on failure `error.type`, the exception's type name, with the span's status set to error and the exception recorded as an event.
- **Never recorded:** the document, `PrintOptions.JobName`, `OutputFile`, a PDF's password, credentials, vendor option values, or anything else the application gives in a job beyond its format. Printer IDs are recorded: they name a queue or a printer's address, which a trace needs to be useful, and a printer URI with a user name or password in it has been refused since `11.0.13-preview`. A lookup's span records the ID as given, before any print system refuses it, so any user name and password are left out of it ([ADR 0076](0076-second-audit-fixes.md)).
- *Alternatives:* spans for status reads too, sampled away by the application; or only a submission span.

**D4. Metrics.** Recommended: four instruments, each with low-cardinality attributes only:

| Instrument | Kind, unit | Attributes | Counts |
|---|---|---|---|
| `latiprimere.job.submit.duration` | histogram, `s` | `latiprimere.print_system`, `latiprimere.document.format`, `error.type` on failure | each submission and how long it took; its count gives jobs submitted, and with `error.type`, those that failed |
| `latiprimere.job.finished` | counter, `{job}` | `latiprimere.print_system`, `latiprimere.job.state` (`completed`, `canceled`, `aborted`) | each job whose final state the application read, once |
| `latiprimere.catalog.print_system.skipped` | counter, `{print_system}` | `latiprimere.print_system`, `error.type` | each time listing or finding the default skipped a print system |
| `latiprimere.ipp.busy_retries` | counter, `{retry}` | none beyond the meter's | each time a busy printer was sent a job again, from IPP and CUPS |

- **No printer ID on metrics:** a metric's attributes multiply its time series, and printers found on the network are as many as announce themselves. Traces carry the printer.
- **A job's final state is counted only when the application reads it,** through `GetStatusAsync` or a watch, as the catalog doesn't follow jobs on its own. The documentation says so.
- *Alternatives:* a printer attribute on metrics, opt-in through an option; or separate counters for submissions and failures, which the histogram's count already gives, as OpenTelemetry's HTTP metrics do.

**D5. A health check.** Decided: built now, with the rest (the recommendation was to leave it for later). A new package, `Latiprimere.HealthChecks`, named as the other packages are, which uses only the public API:
- **`AddLatiprimerePrinter(printerId)`** on `IHealthChecksBuilder`, in the `Microsoft.Extensions.DependencyInjection` namespace as Latiprimere's other registration methods are, with the usual optional name, failure status, tags and timeout. The name defaults to `latiprimere:` and the printer ID.
- **What it checks:** the catalog finds the printer and reads its status.
  - **Healthy:** the printer is idle or printing, and doesn't say it refuses jobs.
  - **Degraded:** it answers, but is stopped, refuses jobs, or its state is unknown, as with a Windows queue whose printer is off.
  - **The failure status, unhealthy by default:** it can't be found or read, with the exception.
  - The state, its message and its reasons go in the result's data, for a health endpoint to show.
- **Dependencies:** `Latiprimere.Abstractions`, for `IPrinterCatalog`, and `Microsoft.Extensions.Diagnostics.HealthChecks`, not ASP.NET Core, so a worker service can use it too.

**D6. When.** Decided: now, released in the next preview, not held for 1.0. The work is the layer, the adapters' attributes and counters, the health check package, tests with an `ActivityListener` and a `MeterListener`, and a guide.

### Tests and docs

- **Unit tests:** each span and instrument, its attributes, failures with `error.type`, nothing recorded without a listener, and nothing of D3's "never recorded" in any attribute, checked with `ActivityListener` and `MeterListener`, which need no OpenTelemetry package.
- **A harness scenario:** a job to the scripted printer while busy, listening to both, checks the submit span with its retry events and the HTTP requests beneath it, and the four instruments.
- **Docs:** a new guide, "Tracing and metrics", beside [Logging](/docs/guides/logging/): the two lines to turn it on, every span, attribute and instrument, and what is never recorded. The changelog.

## Amendment after review (2026-12-01)

A review of the built code (owner: "Yes, fix them") changed four details:

- **A job's final state is counted only for a job submitted through the catalog** in this process, once, however often it is read. A job looked up by its ID with `GetJobAsync` isn't counted: an application following a job by its ID looks it up afresh each time, and each lookup would count it again.
- **A failure is recorded by its exception's type alone:** the span's status is set to error without a description, and its `exception` event carries only `exception.type`. Some messages repeat a value the application gave, such as a vendor option's, which D3 says is never recorded. The logs keep the message.
- **The caller's own cancellation isn't a failure:** the span gets `latiprimere.caller_canceled`, its status isn't set, and a cancelled submission isn't measured, so failure alerts don't fire on aborted requests.
- **No `latiprimere.job.finished` event:** no span of Latiprimere's is current while a job's status is read, so the event would have gone on the application's own spans, which the adapters are careful never to touch. The counter is unchanged.

Also: IPP records the format sent only once the printer has the job, so a Windows job that falls back to the driver isn't said to have gone over IPP; and `Latiprimere.HealthChecks` has no package validation baseline only while the shared one is `11.0.13-preview`, so it is compared with its own last release from its second release on.

## Consequences

- **New public API:** `LatiprimereTelemetry.Name`, and the `Latiprimere.HealthChecks` package with its `AddLatiprimerePrinter` method. The span, attribute and instrument names are a commitment of their own, listed in the guide, and change only as the public API does ([ADR 0044](0044-room-to-grow-after-1-0.md)).
- **No new dependency,** and nothing to turn on: an application that doesn't listen pays almost nothing.
- **Dashboards and alerts** can be built on jobs submitted, failed, finished and retried, by print system and format, and a trace shows the time a request spent printing, down to its HTTP requests.
- **The catalog's printers learn their print system's name,** given to them by the catalog when it wraps a printer.
