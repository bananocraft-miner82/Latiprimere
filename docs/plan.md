# Project Plan

> Status: **Agreed** (2026-11-10), kept up to date since, last on 2026-12-29. Phase 0 (proof of concept) is detailed in [poc-plan.md](poc-plan.md).

## Vision

Latiprimere lets any .NET application, with or without a UI, find printers, learn what they can do, send them work and follow that work to completion, with the same code on Windows, Linux and macOS.

## Goals

- One API for printer discovery, capabilities, job submission, job status and cancellation on Windows, Linux and macOS.
- Headless first: usable from console apps, services, containers and web backends.
- No UI framework dependency in the core packages.
- Native platform integration (spooler APIs and IPP), not shelling out to command-line tools.
- Trimming and Native AOT compatible.
- Future-proof by being IPP-first, in line with where Windows and CUPS are heading.

## Non-goals (for v1)

- Print dialogs and print preview. These belong in optional per-framework add-on packages later.
- Layout, reporting or document-generation engines. Callers bring PDF, images or raw printer language. A companion product that makes documents, outside the core packages, comes after 1.0 ([ADR 0053](decisions/0053-document-generation-companion.md)).
- Android and iOS.
- Printer installation, driver management or print-server administration.

## Target users and scenarios

| Scenario | Example | Needs |
|---|---|---|
| Server/back-office printing | Web app prints invoices to an office printer | PDF jobs, status, no UI |
| Label and receipt printing | Warehouse app prints ZPL labels; POS prints ESC/POS receipts | Raw jobs, low latency, Linux support |
| Kiosk and edge devices | Raspberry Pi kiosk prints tickets | Linux ARM64, small footprint, AOT |
| Cross-platform desktop apps | Avalonia/MAUI app needs a "Print" button | PDF jobs, capabilities (dialogs come later) |

## Proposed architecture

```
┌──────────────────────────────────────────────────────────────┐
│  Consumers: apps, services, optional UI add-ons (later)      │
└──────────────────────────────┬───────────────────────────────┘
                               │
┌──────────────────────────────▼───────────────────────────────┐
│  Latiprimere (services)                                       │
│  IPrinterCatalog · IPrintJobService · platform selection     │
│  DI registration (Microsoft.Extensions.DependencyInjection)  │
└───────┬──────────────────────┬──────────────────────┬────────┘
        │                      │                      │
┌───────▼────────┐  ┌──────────▼──────────┐  ┌────────▼────────┐
│ .Windows       │  │ .Cups               │  │ .Ipp            │
│ winspool, GDI, │  │ (Linux, macOS)      │  │ (direct to      │
│ PrintTicket    │  │ IPP to local CUPS   │  │ network printer)│
│                │  │ scheduler           │  │ + mDNS discovery│
└───────┬────────┘  └──────────┬──────────┘  └────────┬────────┘
        │                      └──────────┬───────────┘
        │                      ┌──────────▼──────────┐
        │                      │ IPP transport       │
        │                      │ (SharpIppNext)      │
        │                      └─────────────────────┘
┌───────▼──────────────────────┐
│ .Rendering.Pdfium            │  optional, native dependency;
│ PDF → raster for GDI path    │  only needed where PDF can't be sent as-is
└──────────────────────────────┘

Latiprimere.Abstractions: interfaces, models, enumerations only.
Referenced by every package above. No implementations, no UI types.
Names starting with "." are Latiprimere.* packages.
```

### Package plan

Namespaces, assemblies, project names and NuGet package IDs all use the `Latiprimere` root ([ADR 0004](decisions/0004-naming-and-poc-approach.md)). Every project multi-targets `net10.0` and `net11.0` ([ADR 0013](decisions/0013-target-net10-and-net11.md)).

| Project | Contents | Dependencies |
|---|---|---|
| `Latiprimere.Abstractions` | Interfaces (`IPrinterCatalog`, `IPrinter`, `IPrintJob`, …), records (`PrinterInfo`, `PrintCapabilities`, `PrintOptions`, `PrintJobStatus`), enumerations, exceptions | None |
| `Latiprimere` | Service implementations, platform selection, DI extension methods | Abstractions, M.E.DependencyInjection.Abstractions, M.E.Logging.Abstractions |
| `Latiprimere.Windows` | Spooler adapter (`LibraryImport` P/Invoke) | Abstractions |
| `Latiprimere.Cups` | CUPS adapter over IPP | Abstractions, Ipp transport |
| `Latiprimere.Ipp` | Shared IPP transport, direct IPP adapter and mDNS discovery | Abstractions, SharpIppNext, mDNS library (TBD) |
| `Latiprimere.Rendering.Pdfium` | PDF rasteriser used by the Windows GDI path | Abstractions, PDFium native binaries |
| `Latiprimere.HealthChecks` | A health check that a printer is ready ([ADR 0065](decisions/0065-tracing-and-metrics.md)) | Abstractions, M.E.Diagnostics.HealthChecks |
| `Latiprimere.AppSocket` | Raw data to printers on port 9100 ([ADR 0073](decisions/0073-appsocket-print-system.md)) | Abstractions |
| `Latiprimere.Preview` | Pages as they would print, as pixels or PNG ([ADR 0074](decisions/0074-preview-without-a-ui-framework.md)) | Abstractions, Ipp |
| `Latiprimere.Outbox` | Jobs kept on disk until the printer can be reached ([ADR 0088](decisions/0088-durable-outbox.md)) | Abstractions, M.E.Hosting.Abstractions |
| `Latiprimere.Documents` | Documents and templates, as PDF ([ADR 0078](decisions/0078-documents-page-model-and-pdf.md), [ADR 0079](decisions/0079-document-templates.md)) | Abstractions |
| `Latiprimere.Documents.Commands` | ZPL and ESC/POS builders ([ADR 0072](decisions/0072-zpl-and-esc-pos-builders.md)) | Abstractions |
| `Latiprimere.Documents.Rendering` | Documents as ZPL and ESC/POS ([ADR 0090](decisions/0090-documents-as-zpl-and-esc-pos.md)) | Abstractions, Documents, Documents.Commands |
| `Latiprimere.Documents.Designer` | The visual designer, an Avalonia control ([ADR 0081](decisions/0081-visual-document-designer.md)) | Documents, Rendering.Pdfium, Avalonia, CommunityToolkit.Mvvm |
| `Latiprimere.Scanning` | Scanning's contracts and catalog ([ADR 0091](decisions/0091-scanning-fax-and-cloud-printing.md)) | Abstractions |
| `Latiprimere.Scanning.Escl` | Network scanners over eSCL | Scanning, Tmds.MDns |
| `Latiprimere.CloudPrinting.Server` | The cloud end of printing to an office ([ADR 0094](decisions/0094-cloud-printing.md)) | Abstractions, Ipp, ASP.NET Core |
| `Latiprimere.CloudPrinting.Proxy` | The office end | Abstractions, Ipp, Outbox |
| `Latiprimere.Dialogs.Avalonia` | Built, not yet released: a print dialog and preview for Avalonia ([ADR 0096](decisions/0096-print-dialog-for-avalonia.md)) | Abstractions, Preview, Avalonia, CommunityToolkit.Mvvm |
| `Latiprimere.Scanning.Dialogs.Avalonia` | Built, not yet released: a scan dialog for Avalonia ([ADR 0099](decisions/0099-scan-dialog-for-avalonia.md)) | Scanning, Avalonia, CommunityToolkit.Mvvm |

The layering follows the architecture section of [CONTRIBUTING.md](../CONTRIBUTING.md): contracts at the bottom, a strict one-way dependency rule, and no UI types in any core package.

### Public API shape (0.1)

As decided in [ADR 0018](decisions/0018-api-review-0-1.md). Choosing paper, colour and tray in `PrintOptions` comes in Phase 2.

```csharp
using Latiprimere;
using Microsoft.Extensions.DependencyInjection;

ServiceCollection services = new ServiceCollection();
services.AddLatiprimere();
services.AddLatiprimereCups();
services.AddLatiprimereWindows();
services.AddLatiprimerePdfium();
services.AddLatiprimereIpp();

using ServiceProvider serviceProvider = services.BuildServiceProvider();
IPrinterCatalog catalog = serviceProvider.GetRequiredService<IPrinterCatalog>();

IReadOnlyList<PrinterInfo> printers = await catalog.GetPrintersAsync();
IPrinter printer = await catalog.GetPrinterAsync(printers[0].Id);

PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync();

PrintOptions options = new PrintOptions
{
	Copies = 2,
	Duplex = DuplexMode.LongEdge
};

IPrintJob job = await printer.SubmitAsync(PrintContent.FromPdf(pdfStream), options);

await foreach (PrintJobStatus status in job.WatchStatusAsync(cancellationToken))
{
	// React to Pending / Processing / Completed / Cancelled / Aborted
}

bool isCancelled = await job.CancelAsync(); // false if the job had already finished
```

## Phases and milestones

Tick items off here as they complete; record detail in [progress.md](progress.md).

### Phase 0: Proof of concept (1–2 weeks)

Prove each technical route works by building thin vertical slices of the real packages. See [poc-plan.md](poc-plan.md).

- [x] Adapt CONTRIBUTING.md for Latiprimere
- [x] Review and agree this plan and resolve the open questions
- [x] Spike 0: Solution scaffold, standards enforcement, core contracts, CI (reviewed with the go/no-go; CI has run on every change since, green on all three runners from 2026-11-17)
- [ ] Spike 1: CUPS over IPP (Linux and macOS) (done on Linux, and against the macOS runner's own CUPS in CI; the manual test on a real Mac is P3-8)
- [x] Spike 2: Windows spooler, raw jobs and job status (built and unit-tested; read-only spooler and AOT checks pass; raw jobs, status and cancel end to end in CI since Phase 1, green on 2026-11-17)
- [x] Spike 3: Windows PDF via PDFium + GDI (100 pages at 600 DPI in 66 s, 225 MiB peak; see ADR 0009)
- [ ] Spike 4: Direct IPP to a network printer (works against `ippeveprinter` and the HP ENVY over Wi-Fi, with mDNS discovery and Validate-Job, and mDNS discovery in CI on Ubuntu; see ADR 0010. Discovery on a real Mac is P3-8)
- [x] Spike 5: Capability model (one model from Windows, CUPS and direct IPP; see ADR 0011, and ADR 0012 for the escape hatch)
- [x] Go / no-go review: **Go** (owner, 2026-11-12; see [go-no-go.md](go-no-go.md))

### Phase 1: Harden core and raw printing (≈2–3 weeks)

Phase 0 leaves working slices; Phase 1 completes them.

- [x] `Latiprimere.Abstractions` v0.1 API review and full unit tests ([api-review-0.1.md](api-review-0.1.md); decisions in [ADR 0018](decisions/0018-api-review-0-1.md), applied 2026-11-13)
- [x] Windows adapter: complete discovery, raw jobs, status, cancel, error mapping. Error mapping done 2026-11-13 ([ADR 0019](decisions/0019-windows-error-mapping.md), accepted); raw jobs, status and cancel run end to end in CI, green on 2026-11-17 (owner)
- [x] Refuse raw data to drivers that drop it silently, starting with Microsoft Print to PDF, which accepts the job and writes an empty file (owner decision 2026-11-13; [ADR 0019](decisions/0019-windows-error-mapping.md))
- [x] CUPS adapter: complete discovery, raw and PDF jobs, status, cancel, authentication. Authentication done 2026-11-13: user name and password over TLS, and explained refusals ([ADR 0020](decisions/0020-cups-authentication.md), accepted); raw and PDF jobs, status and cancel run end to end against the test container, in CI too, green on 2026-11-17 (owner)
- [x] End-to-end test harness: every package together through the public API, run locally or by hand, not in CI ([test-harness-plan.md](test-harness-plan.md), [ADR 0029](decisions/0029-end-to-end-test-harness.md)). H0 to H3 done 2026-11-17: scenario library, xUnit host, console harness with reports, run scripts, a scripted IPP printer, printed-PDF inspection, and 47 scenarios, the docs examples and both samples among them. H4 done 2026-11-17: manual mode for real printers, with attribute capture ([docs/manual-tests](manual-tests/README.md)); every manual check passed on the HP ENVY 5640. H5 built the same day: packaged and Native AOT modes pass locally; the mDNS trial passed in every CI run from 2026-11-17 to 2026-11-19, and is now a normal CI job (ADR 0029, "Outcome of the mDNS trial")
- [x] Integration tests against virtual printers in CI (Windows, Ubuntu, macOS runners). Written 2026-11-13 for Ubuntu (the CUPS container: CUPS queues and direct IPP) and Windows (the spooler test printers and Microsoft Print to PDF); pass locally against the container. First Ubuntu CI run (2026-11-13): the raw-bytes checks failed because the capture backend's files were readable by `lp` only; fixed. macOS added 2026-11-13: the runner's own CUPS gets the Raw, Paused and Virtual-IPP queues and `ippeveprinter` (tools/macos-test-printers). Green on all three runners on 2026-11-17 (owner), after the fix for the CI build failure
- [x] Connect timeout for IPP requests: 10 s by default, set through `IppNetworkOptions.ConnectTimeout` and `CupsOptions.ConnectTimeout` (done 2026-11-13). Without it, the default `HttpClient` waited about 21 s on Windows for an address with nothing behind it
- [x] Connect over IPv4 and IPv6 together (Happy Eyeballs, RFC 8305; done 2026-11-13). .NET tried a name's addresses one at a time, so `localhost` on Windows spent about 2 s on IPv6 before reaching a server that listens on IPv4 only; now 250 ms
- [x] Resend jobs that a busy printer turns away with `server-error-busy`, for up to 2 minutes by default (owner decision 2026-11-13; [ADR 0017](decisions/0017-retry-busy-ipp-printers.md))
- [x] First preview package on NuGet (`0.1.0-preview`). Published 2026-11-15 by the Release workflow. Prepared 2026-11-13: version, package README, symbols and Source Link, and a tag-triggered release workflow with nuget.org trusted publishing ([ADR 0022](decisions/0022-release-process.md), accepted; steps in [releasing.md](releasing.md)). Licensing contact added to COMMERCIAL.md 2026-11-14. Still to do: the owner's one-time setup, then the release

### Phase 2: PDF and capabilities (≈3–4 weeks)

- [x] Capability model: media sizes, duplex, colour, copies, orientation, input trays. Reading them done in Spike 5 ([ADR 0011](decisions/0011-capability-model.md), accepted 2026-11-18); choosing them in `PrintOptions` done 2026-11-16 (below). Media types, margins and finishing stay out of the model; vendor options reach them
- [x] Choose paper size, colour mode and tray in `PrintOptions`, and apply them through IPP job attributes and the DEVMODE. Done 2026-11-16 ([ADR 0025](decisions/0025-choose-paper-colour-and-tray.md), accepted); checked with Microsoft Print to PDF and against the CUPS container's `ippeveprinter`
- [x] Windows PDF printing via `Latiprimere.Rendering.Pdfium`. Spike 3 built it ([ADR 0009](decisions/0009-windows-pdf-printing.md)); shipped since 0.1.0-preview, with copies, duplex, paper, colour (grey rendering for drivers that ignore monochrome), trays and a render resolution cap. Checked on real paper 2026-11-17: every manual check passed on the HP ENVY 5640 through its own Windows driver
- [x] **Make the Windows PDF render resolution configurable** (owner decision 2026-11-11). Default stays at full device resolution; expose `GdiRasterPrinter`'s existing `maxRenderDpi` cap, for example as a Windows adapter option. Measured trade-offs in [ADR 0009](decisions/0009-windows-pdf-printing.md). Done 2026-11-16 as `WindowsOptions.MaxRenderDpi`
- [x] Prefer direct IPP on Windows where the queue supports it. Done 2026-11-16 as `WindowsOptions.PrintPdfOverIpp` ([ADR 0027](decisions/0027-direct-ipp-for-windows-queues.md), accepted): PDF jobs to queues with a known IPP URI, off by default. Examined 2026-11-18 with [tools/windows-queue-report](../tools/windows-queue-report/README.md): a WSD queue's port records the printer's IPP `printer-uuid`, so it can be matched to the printer found over mDNS (ADR 0027, "Follow-up"; built with Phase 3's raster printing). A queue on Microsoft's IPP Class Driver is still unexamined
- [x] Vendor-specific option escape hatch: a dictionary of `ipp:`, `cups:` and `windows:` settings on `PrintOptions` (ADR 0012, accepted). Done 2026-11-16 as `PrintOptions.VendorOptions` ([ADR 0026](decisions/0026-vendor-options-in-detail.md), accepted), with `windows:devmode`
- [x] `windows:print-ticket`: merge a Print Ticket through `prntvpt.dll` (ADR 0012). Done 2026-11-18 ([ADR 0031](decisions/0031-windows-print-tickets.md)): merged onto the driver's defaults or `windows:devmode` before the typed options, with COM streams called through function pointers so Native AOT still works; checked with Microsoft Print to PDF, natively too
- [x] Vendor options in the capabilities, and Windows Print Capabilities. Done 2026-11-18 ([ADR 0032](decisions/0032-vendor-options-in-capabilities.md)): `PrinterCapabilities.VendorOptions` lists IPP job attributes and Windows driver features with their values and defaults, ready to set; `windows:feature:` and `windows:parameter:` keys are checked against the driver's Print Capabilities; `IWindowsPrinter` reads the Print Capabilities and the default Print Ticket; the CLI's `print-capabilities` command writes them
- [x] Trimming and Native AOT verification. Done 2026-11-16: CI publishes the CLI sample with Native AOT for both targets on all three runners, fails on any IL2xxx/IL3xxx warning, and runs the native program against the runner's test printers (`tools/aot-check/check-aot.sh`). Since 2026-11-17 it also publishes the end-to-end harness natively and runs four of its scenarios instead of the CLI's commands (ADR 0029). Green in CI on 2026-11-17 (owner); since 2026-11-18 it also runs `windows.output.print-ticket` and the two vendor option scenarios, `windows.vendor-options.listed-and-sent` and `ipp.vendor-options.listed-and-sent`, and since P3-3 `ipp.raster.apple-raster-two-sided`, which renders, encodes, gzips and streams a PDF natively

### Phase 3: Direct IPP and v1.0 (≈2–3 weeks)

Broken into work packages P3-1 to P3-9, with what exists and the decisions taken, in [phase-3-plan.md](phase-3-plan.md) (accepted 2026-11-18).

- [x] Direct IPP adapter with mDNS discovery (started in Spike 4; hardened through Phases 1 to 3 with Happy Eyeballs, busy retries, remembered addresses, raster printing and IPPS; mDNS discovery checked in CI. Discovery on a real Mac is P3-8)
- [x] Validate-Job before submitting to network printers. Done 2026-11-18 (P3-1, [ADR 0033](decisions/0033-validate-job.md)): on by default for printers that list it, `IppNetworkOptions.ValidateJobs` to turn it off; Windows queues routed to IPP check too. Still to do: a check on the real HP, which was off
- [ ] Print PDFs to printers that don't accept PDF, by rendering with PDFium to Apple raster (`image/urf`), PCLm or PWG raster. The HP ENVY 5640 is one: over IPP it takes PCL, JPEG, PCLm, Apple raster and octet-stream, but not PDF. Encoders done 2026-11-18 (P3-2, [ADR 0034](decisions/0034-raster-encoders.md)): PWG raster and Apple raster, grey, colour and 1-bit black, with back-side transforms. Printing with them over direct IPP built 2026-11-18 (P3-3, [ADR 0035](decisions/0035-printing-pdfs-as-raster.md)); Windows WSD queues route to such printers too, matched by UUID over mDNS (P3-4, [ADR 0036](decisions/0036-wsd-queues-over-ipp.md)); the checks on the HP's paper remain
- [ ] IPPS (TLS) and authentication. Built 2026-11-18 (P3-5, [ADR 0037](decisions/0037-ipps-and-authentication.md)): pinned certificates by SHA-256 fingerprint or a callback, credentials sent only over IPPS, and IPPS preferred for discovered printers once trust is configured. Checked over real TLS on the scripted printer; the HP over `ipps://` waits for the manual check. Windows queues sent over IPP take the same settings since 2026-11-20 ([ADR 0042](decisions/0042-ipps-for-windows-queues-and-uri-authentication.md))
- [x] Optionally persist the remembered addresses of name IDs, so a printer that stops answering mDNS while asleep is still found after a restart (the HP ENVY did this on 2026-11-12). Done 2026-11-18 (P3-6, [ADR 0038](decisions/0038-remembered-addresses.md)): `IppNetworkOptions.AddressStorePath`
- [x] Documentation site and samples (console, ASP.NET Core, worker service). Done 2026-11-19 (P3-7), with the API reference ([ADR 0039](decisions/0039-api-reference.md)), and reviewed again against the 1.0 API (P3-9)
- [x] macOS verification on real hardware (2027-01-01, P3-8: see [progress.md](progress.md))
- [ ] `1.0.0` release, after Phase 4 (Phase 4's decision D1): the first stable release, `11.0.<n>` (Phase 3's decision D8). The sign-off and the switch are listed in [releasing.md](releasing.md#the-first-stable-release-10); the switch is ready to run (2026-11-20)

### Phase 4: PCLm, images and text, and events (before 1.0)

Three of the later items come forward, so 1.0 starts with them (owner, 2026-11-20). Work packages P4-1 to P4-7, what exists, and the decisions are in [phase-4-plan.md](phase-4-plan.md), accepted 2026-11-20 with every decision as recommended.

- [x] A small PDF writer, internal (P4-1). Done 2026-11-20 ([ADR 0045](decisions/0045-pdf-writer.md)): objects and streams written as they come, Flate, run-length and pass-through compression, images and Courier text, checked through PDFium
- [x] PCLm, and a choice of raster format (P4-2). Done 2026-11-20 ([ADR 0046](decisions/0046-pclm-and-raster-format-order.md)): PCLm strips written as they fill, Flate or run-length as the printer prefers, and `IppNetworkOptions.RasterFormats` and `WindowsOptions.IppRasterFormats` to order or leave out raster formats. The HP on paper is in the sign-off
- [x] Images: JPEG and PNG (P4-3). Done 2026-11-20 ([ADR 0047](decisions/0047-printing-images.md)): `PrintContent.FromJpeg` and `FromPng`, `PrintOptions.Scaling` and `PrinterCapabilities.DocumentFormats`; JPEGs passed through, a PNG decoder written here, and images placed on a page as a PDF where they can't go as they are. A photo on the HP's paper is in the sign-off
- [x] Plain text (P4-4). Done 2026-11-20 ([ADR 0048](decisions/0048-printing-plain-text.md)): `PrintContent.FromText`; CUPS lays text out, and elsewhere Latiprimere does, as a PDF in Courier, with Windows-1252 characters only. Text on the HP's paper is in the sign-off
- [x] Printer and job events (P4-5). Done 2026-11-20 ([ADR 0049](decisions/0049-following-printers-and-jobs.md)): `PrinterStatus`, `IPrinter.GetStatusAsync` and `WatchStatusAsync`, and `IPrintJob.WatchStatusAsync` as a member. Windows follows the spooler's change notifications; CUPS and network printers are polled, as CUPS doesn't wait on IPP notifications
- [x] Options for the PDF rasteriser: pixel format, smoothing and passwords, while its interfaces can still change (P4-8, accepted 2026-11-23). Done 2026-11-23 ([ADR 0054](decisions/0054-rasteriser-options.md)): `RasterPixelFormat` and `Gray8` bands, `RasterRenderOptions`, `PdfOpenOptions` and `PrintContent.FromPdf(stream, password)`; IPP raster in grey and black and Windows monochrome jobs rendered in grey. The HP on paper is in the sign-off
- [x] A layer of Latiprimere's own around every printer, with platform features through a member instead of a cast, and options an adapter doesn't apply refused (P4-9, accepted 2026-11-23). Done 2026-11-23 ([ADR 0055](decisions/0055-catalog-printers.md)): `CatalogPrinter` and `CatalogPrintJob`, `GetFeature<T>()`, `IPrinter.AppliedOptions` and `PrintOptionKinds`
- [x] Typed options before 1.0: page ranges, collation, custom and roll paper, quality, finishings, output bin and media type (P4-10, accepted 2026-11-23). Done 2026-11-23 ([ADR 0056](decisions/0056-typed-options-before-1-0.md)): on IPP and CUPS all of them; on Windows all but finishings and output bins, which Windows printers refuse through `AppliedOptions`
- [x] Docs, samples and an API review of the additions (P4-6, [ADR 0057](decisions/0057-api-review-phase-4.md))
- [ ] The sign-off extended to them (P4-7)

### Later: now, not held for 1.0

Owner, 2026-12-01: "I'd like everything to proceed without waiting for 1.0". The licence's timing is unknown, so the items below are built now, each with its own ADR first, and released in previews; 1.0 waits only for the sign-off and the completed licence. Each is additive, so it could equally come after 1.0 without breaking the API; [ADR 0044](decisions/0044-room-to-grow-after-1-0.md) sets out how.

- UI add-ons: print dialogs and preview for Avalonia, MAUI, WPF/WinForms (new packages, over the public API). Avalonia chosen first, 2026-12-29, on `feature/print-dialog-avalonia`, and accepted the same day, every decision as recommended, in [ADR 0096](decisions/0096-print-dialog-for-avalonia.md) (owner: "Accept, add Dutch"): `Latiprimere.Dialogs.Avalonia`, in English and Dutch. PD-1 to PD-6 are built; its API review is accepted ([ADR 0097](decisions/0097-api-review-print-dialog.md)). Before release, the Dutch has to be checked by a native speaker, and a page printed on paper. **Save as PDF**, a split button in its footer, comes next (owner, 2026-12-30), accepted in [ADR 0098](decisions/0098-save-as-pdf-in-the-print-dialog.md), on `feature/print-dialog-save-as-pdf`: SP-1, the button and the standard PDF, and SP-2, its menu to save with the print settings, are built, as is SP-3, the demo, guide and sample; its API review is accepted ([ADR 0100](decisions/0100-api-review-save-as-pdf.md)); then a **scan dialog**, accepted in [ADR 0099](decisions/0099-scan-dialog-for-avalonia.md), SD-1 to SD-4, on `feature/scan-dialog-avalonia`; SD-1, `ScanPdfWriter`, SD-2, the dialog's package and logic, SD-3, its window, and SD-4, the demo, guide, sample and trials, are built; its API review is accepted ([ADR 0101](decisions/0101-api-review-scan-dialog.md)); after its release, both sides on a one-sided feeder, in two passes, is accepted ([ADR 0102](decisions/0102-both-sides-on-a-one-sided-feeder.md)), TS-1 to TS-3, on `feature/scan-duplex-manually`; all three are built, and the whole is still to be tried on the Canon. Page tools, to crop, straighten and brighten a page, are accepted in [ADR 0103](decisions/0103-page-tools-in-the-scan-dialog.md) and built, PT-1 to PT-4, except for a trial on real scans, and reading the text (OCR) comes after them. WPF/WinForms and MAUI follow, each with an ADR of its own
- A cross-platform demo app: every feature in one desktop app, on Windows, Linux and macOS, in Avalonia, as a sample beside the CLI. Planned 2026-12-01 ([ADR 0068](decisions/0068-demo-app.md), accepted), in work packages DA-1 to DA-7, each reviewed before it starts. All seven built by 2026-12-03, with ready-built copies for six targets as CI artifacts, not yet attached to releases while a question about redistributing their components is open. It is also where the UI add-ons and the preview without a UI framework are tried
- Image and plain-text content helpers: proposed for Phase 4. Beyond it: text in any script, which needs an embedded font
- Printer event subscriptions: proposed for Phase 4, for jobs and printers' states. Beyond it: printers appearing and going (a default-implemented catalog member)
- Android/iOS (new adapter packages and target frameworks)

Gaps found by the capability review of 2026-11-23 (owner: "Add the relevant items to our plan"). Each fits the rules after 1.0 by the same routes:

- **A printer's queue of jobs:** `IPrinter.GetJobsAsync`, listing the jobs waiting or printing, not only one looked up by its ID. IPP has Get-Jobs, which CUPS and network printers answer, and the Windows spooler has `EnumJobs`. A member with a default implementation that throws `NotSupportedException`, so other `IPrinter` classes keep compiling. Whether it lists other users' jobs, and what CUPS lets one user see of another's, is for its ADR. Accepted and built 2026-12-07 ([ADR 0070](decisions/0070-a-printers-queue-of-jobs.md)): `PrintJobInfo` descriptions, everyone's unfinished jobs by default, with `PrintJobQuery` for finished jobs, the user's own and a limit
- **Raw printer languages, built for you:** builders for ZPL (Zebra labels) and ESC/POS (receipts), with text, barcodes, QR codes, images as raster commands, cutting and the cash drawer, each giving a `PrintContent.FromRaw` stream. A new package that uses only the public API. Part of the companion product in [ADR 0053](decisions/0053-document-generation-companion.md), which also renders whole documents to these languages
- **Raw connections without IPP:** a print system for printers reached at a host and port, AppSocket (port 9100, often called JetDirect), as many label and receipt printers are. Only raw data, and no job status beyond "sent", as the protocol has none. A new adapter package implementing `IPrintSystem`, with printers configured by address as for direct IPP. USB and serial printers stay with the spooler and CUPS, which already reach them. Chosen 2026-12-08 as the next item, and accepted the same day ([ADR 0073](decisions/0073-appsocket-print-system.md)): `Latiprimere.AppSocket`, printers configured by `socket://` address, raw content only, jobs `Completed` once sent, and status from a connection check. Built the same day on `feature/app-socket`, with its API for review in its PR; tried on paper when a Zebra and a receipt printer are on hand
- **Preview without a UI framework:** a page of any `PrintContent` as an image, laid out as it would print, so a web app can show a preview. PDFs already render through `IPdfRasterizer`; images and text would need the layout that is internal to `Latiprimere.Ipp` today, through a public converter to PDF. Comes before, and is used by, the UI add-ons. Chosen 2026-12-08 as the next item, and accepted the same day ([ADR 0074](decisions/0074-preview-without-a-ui-framework.md)): `Latiprimere.Preview`, using `Latiprimere.Ipp`'s layout rather than a copy, each page the paper with the document on it, as bands or a PNG; the converter to PDF stays internal. Built the same day on `feature/preview-without-ui-framework`, with the CLI's `preview` command, the Examples sample, a guide and the demo's Print tab using it, and a test that the preview is the PWG raster a printer receives, pixel for pixel; its API for review in its PR
- **Vector PDF printing on Windows:** PDFs, images and text drawn through the driver as text and shapes, not only as pictures of the pages, for smaller jobs, the driver's own fonts and searchable PDFs from Microsoft Print to PDF. Raised by a developer after the announcement, who moved a Zebra printer to ZPL. PDFium draws to a device context with `FPDF_RenderPage`. An option, with raster staying the default. Accepted and built 2026-12-07 ([ADR 0071](decisions/0071-vector-pdf-printing-on-windows.md)): `WindowsOptions.PdfRendering`, `IPdfPageDrawer` in the abstractions, raster the default, after a spike. Reviewed the same day: black-and-white pages drawn in grey, and the route documented as for trusted PDFs, as a page can't be stopped part way
- **Not planned:** installing printers, drivers, or changing a queue's own settings. That stays a non-goal

More gaps in the core, found by a second review the same day (owner: "Add all, tiered"). Each is additive: a new property, a member with a default implementation, or a new package. Each gets its own ADR before it's built.

**Tier 1: common needs, modest effort.** Items 1 to 3 come first, as the Documents companion's stages 1 to 3 rely on 2 and 3.

1. **Page ranges:** moved to Phase 4 as P4-10, with collation (accepted 2026-11-23). `PrintOptions.PageRanges`, to print some pages, not all. Today there's no way: `page-ranges` is refused as a vendor option ([ADR 0032](decisions/0032-vendor-options-in-capabilities.md)), and the Windows PDF path draws every page. IPP and CUPS send `page-ranges`; Windows and the raster path draw only the pages chosen
2. **Custom and roll paper sizes:** moved to Phase 4 as part of P4-10 (accepted 2026-11-23). The limits a printer reports for them (`custom_min_…`, `roll_max_…` in IPP, left out by [ADR 0011](decisions/0011-capability-model.md)) as a new `PrinterCapabilities` property, and a size within them accepted in `PrintOptions.MediaSize`. Label and receipt printers rely on them
3. **Printable area and borderless printing:** where on each paper size the printer can print, and whether it can print to the edge. From IPP's `media-*-margin` attributes and `media-col`, and the Windows driver's printable area. Any layout needs it, the Documents companion's included. Planned 2026-11-29 for 1.0 ([ADR 0061](decisions/0061-printable-area-and-borderless-printing.md), accepted; API review in [ADR 0062](decisions/0062-api-review-printable-area.md), accepted): margins and borderless for each paper size in `PrinterCapabilities.PrintableAreas`, and `PrintOptions.Borderless`. Built 2026-11-29: on Windows one size's margins are read when asked, through `IPrinter.GetPrintableAreaAsync`
4. **Supplies and alerts:** ink, toner and paper levels, and the printer's alerts, on `PrinterStatus`. From IPP's `marker-*` attributes; what Windows drivers report is to be examined. For back-office and kiosk monitoring. Built 2026-12-01 ([ADR 0066](decisions/0066-supplies-and-alerts.md), accepted): `PrinterSupply` on `PrinterStatus.Supplies`, from `printer-supply` or `marker-*`; alerts stay as state reasons; Windows through the IPP route and the driver's bidi consumables
5. **Tracing and metrics:** in P4-9's layer around printers (accepted 2026-11-23). An `ActivitySource` and a `Meter`, through `System.Diagnostics`, so OpenTelemetry sees jobs submitted, failures, durations and retries. Logging is the only telemetry today. A separate package may add an ASP.NET Core health check for "is the printer reachable". Built 2026-12-01, not held for 1.0 ([ADR 0065](decisions/0065-tracing-and-metrics.md), accepted): spans for listing, lookup, capabilities, submission and cancellation; four instruments; under `LatiprimereTelemetry.Name`; and the `Latiprimere.HealthChecks` package

**Tier 2: valuable, more work.**

6. **Typed settings for what vendor options reach today:** quality, finishings, output bin and media type moved to Phase 4 as part of P4-10 (accepted 2026-11-23); resolution and pages per sheet stay here. Print quality, resolution, finishings (staple, punch), pages per sheet, output bin and media type, so they work the same on every print system instead of through `ipp:` or `windows:feature:` keys. Each also listed in `PrinterCapabilities`. Resolution and pages per sheet chosen 2026-12-17 and accepted the same day ([ADR 0083](decisions/0083-resolution-and-pages-per-sheet.md)): `PrintOptions.Resolution` and `PagesPerSheet`, any count to 100, placed by Latiprimere wherever it renders the pages; on Windows resolution wins over quality unless `WindowsOptions.QualityWithResolution` says otherwise. Built and merged as #84 on 2026-12-18, released in `11.0.16-preview`
7. **Holding and releasing jobs:** hold, release and restart (IPP's Hold-Job and Release-Job, the operation for restarting that printers support, which its ADR checks, and the spooler's `SetJob`), printing later (`job-hold-until`) and job priority. Members on `IPrintJob` with default implementations that throw `NotSupportedException`. Chosen 2026-12-09 and accepted the same day ([ADR 0077](decisions/0077-holding-releasing-and-restarting-jobs.md)): `HoldAsync`, `ReleaseAsync`, `RestartAsync` and `SetPriorityAsync`; `PrintOptions.Hold`, held until released, with no time to hold until; `PrintOptions.Priority` from 1 to 100; and three capabilities saying what a printer can do. A Windows spike comes first. The spike showed a Windows job paused before its first byte stays held, and that `Hold` with `OutputFile` must be refused there. Built 2026-12-09 on `feature/hold-and-release-jobs`, with the samples, the demo and the guide; [ADR 0077's "What building found"](decisions/0077-holding-releasing-and-restarting-jobs.md#what-building-found-2026-12-09) gives the differences
8. **Kerberos (Negotiate) authentication** for CUPS and print servers that require it, left out by [ADR 0020](decisions/0020-cups-authentication.md), as answering the server's challenge sends the document twice. Needs a way round that, such as a request without the document first. Proposed 2026-12-24 ([ADR 0086](decisions/0086-kerberos-authentication.md)): a Kerberos token made before the server asks and sent with every request, so no document is sent twice; Kerberos only, not NTLM; for CUPS and direct IPP through `KerberosOptions`; in work packages KB-1 to KB-5, starting with a spike against a KDC and cupsd in containers. Eight questions for the owner. Answered so far (2026-12-24): Kerberos only, with NTLM for Windows print servers behind IIS later; delegation offered, off by default; tried against the container's realm only; and KB-1 started now. KB-1 done the same day: a token sent up front prints with CUPS 2.4, and a document is sent once; delegation does nothing with CUPS 2.4, so question 4 is reopened. Accepted 2026-12-24, every decision as recommended, with delegation left out (owner: "Accept all"). KB-2, the realm and the `Kerberos` queue in the virtual printers' container, KB-3, `KerberosOptions` and `CupsOptions.Kerberos`, KB-4, `IppNetworkOptions.Kerberos` and `PrinterKerberos`, and KB-5, the CLI, the demo, the guides, a CUPS scenario and the changelog, built the same day. Merged as #92 on 2026-12-25, released in `11.0.16-preview`
9. **Several documents in one job,** such as a cover sheet and a PDF printed and stapled together: IPP's Create-Job and Send-Document, and one spooler job on Windows. Proposed 2026-12-24 ([ADR 0087](decisions/0087-several-documents-in-one-job.md)): `IPrinter.SubmitAsync` with a list of documents, each starting on a new sheet, copies as whole sets and finishings on the set; Create-Job and Send-Document where the printer takes several documents, and one raster upload where it takes one, as the HP and ippeveprinter do; one GDI document on Windows; built test first, in work packages MD-1 to MD-6, starting with a spike against CUPS and Windows. Accepted the same day, every decision as recommended (owner: "Recommended options are all fine"); stapling on paper stays untried, as there is no printer with a stapler. MD-1, the spike, done the same day: CUPS copies and staples each document of a job on its own, whatever `multiple-document-handling` asks, and a driverless CUPS queue sends a printer that takes one document both PDFs as one broken file; so one combined PDF, made with PDFium, is proposed for every job of rendered documents, with Create-Job and Send-Document kept for raw data. Accepted the same day (owner: "Go ahead"). Built the same day, test first: combined PDFs on every print system; raw data by Create-Job and Send-Document where a printer takes several documents and one copy is asked for, otherwise in one upload so copies are whole sets (questions 13 and 14 settled in the ADR); the demo's Print tab too. Checked on paper on the HP the same day, two-sided (owner: "The HP printed it correctly, three sheets as expected"). Merged as #93 on 2026-12-25, released in `11.0.16-preview`
10. **A durable outbox, as a separate package:** jobs for a network printer that is off wait on disk and are retried for hours, not only the 2 minutes of the busy retry ([ADR 0017](decisions/0017-retry-busy-ipp-printers.md)). The Windows spooler and CUPS already hold jobs; direct IPP doesn't. Proposed and accepted 2026-12-24 ([ADR 0088](decisions/0088-durable-outbox.md)), every decision as recommended (owner: "Accept all"): `Latiprimere.Outbox`, over the catalog, for any printer; jobs queued by printer ID, written to disk before they're sent, one at a time per printer and in order; retried for 24 hours only where nothing reached the printer, through a new public `PrinterUnreachableException`; a job interrupted mid-send marked `Unknown`, not sent again; jobs with secrets refused for now; in work packages DO-1 to DO-6, test first, starting with a spike of what each print system throws for a printer that is off. Built the same day, DO-1 to DO-6 (owner: "Start DO-1" to "Start DO-6"): `PrinterUnreachableException` from direct IPP, CUPS and port 9100; the package, with its store, sender, `PrintOutbox` and registration; the harness, the CLI, the demo, the guide and the examples. Merged as #95 on 2026-12-26, released in `11.0.16-preview`

**Tier 3: small items earlier ADRs left for later.**

11. **Common paper sizes built in,** and a `MediaSize` from a PWG name, so a caller needn't give the dimensions ([ADR 0025](decisions/0025-choose-paper-colour-and-tray.md)). Built 2026-12-01 for 1.0, with item 12 ([ADR 0064](decisions/0064-common-paper-sizes-and-skipped-print-systems.md), accepted): thirteen sizes on `MediaSize`, and `MediaSize.FromPwgName`
12. **Which print systems the catalog skipped,** in its result, not only in the log ([ADR 0008](decisions/0008-print-system-failure-isolation.md), option c). Built 2026-12-01 for 1.0 ([ADR 0064](decisions/0064-common-paper-sizes-and-skipped-print-systems.md), accepted): `IPrinterCatalog.GetPrinterListingAsync`, with the printers and the print systems skipped
13. **IPP notifications** for printers that wait on `notify-wait`, behind the existing watch members ([ADR 0049](decisions/0049-following-printers-and-jobs.md)), and reverse orientations and the `auto` colour mode, in the enums that may grow ([ADR 0011](decisions/0011-capability-model.md), [ADR 0044](decisions/0044-room-to-grow-after-1-0.md)). Built 2026-12-01 ([ADR 0067](decisions/0067-reverse-orientations-and-more-colour-modes.md), accepted): `ReverseLandscape` and `ReversePortrait`, turned by Latiprimere wherever it lays pages out; `ColorMode.Auto`, page by page on Windows; and `ColorMode.BiLevel`, thresholded black and white. IPP notifications are left to an ADR of their own

More printer functions, found by a review of what printers offer that Latiprimere doesn't (2026-11-25; owner: "Do 1, 2 and 3 now and add the remainder to the plan to do later"):

- [x] **Identifying a printer,** a **test page** and the **printer's details** (web page, supplies page, icons, firmware, identify actions). Done 2026-11-25 ([ADR 0059](decisions/0059-identify-test-page-and-printer-details.md)): `IPrinter.IdentifyAsync`, `PrintTestPageAsync` and `GetDetailsAsync`, with `PrinterDetails`, `PrinterFirmware` and `IdentifyAction`. Identifying it and printing the page on the HP are in the sign-off

The rest, each additive by the routes above, and each with its own ADR first. Items 14 to 16 extend what exists; 17 to 19 are new kinds of device or service, so each needs a decision on scope before its ADR:

14. **Settings offices and label printers ask for,** as typed options and capabilities:
    - **secure release:** a job held at the printer until someone enters a PIN there (IPP's `job-password`, PWG 5100.11);
    - **accounting:** an account or department code for the job (`job-account-id`, `job-accounting-user-id`);
    - **banner pages** before or after a job (`job-sheets`);
    - **what the page holds,** text, photo or graphics, so the printer renders it to suit (`print-content-optimize`);
    - **booklets,** beyond pages per sheet (`imposition-template`);
    - **label printers:** darkness, speed, and how the label is found, by gap, mark or continuous (`print-darkness`, `print-speed`, `media-tracking`).

    On Windows several reach the driver only through its Print Capabilities, so their ADR decides how they map there, or whether Windows refuses them through `AppliedOptions`, as it does finishings. Proposed 2026-12-23 with item 15 ([ADR 0084](decisions/0084-office-and-label-settings-and-job-accounting.md)), in work packages OL-1 to OL-6, and accepted the same day, every decision as recommended (owner: "Accept and start"). All six built the same day, merged as #90 on 2026-12-24 and released in `11.0.16-preview`; a PIN and an account through a Windows queue's IPP route, and real printers, are still to be tried
15. **Job accounting:** what a job used, sheets, impressions and colour against monochrome pages, on `PrintJobStatus` beside `PagesCompleted`, from IPP's `job-media-sheets-completed` and `job-impressions-completed` counts, and the spooler's `TotalPages`. Its ADR checks which printers really report them, as many report only what CUPS or the printer counts itself. Proposed and accepted 2026-12-23 with item 14 ([ADR 0084](decisions/0084-office-and-label-settings-and-job-accounting.md)), and built with it (OL-5): `PrintJobStatus.ImpressionsCompleted`, `SheetsCompleted`, `ColorImpressionsCompleted` and `MonochromeImpressionsCompleted`, kept for a job the printer no longer lists. Which printers report them is still to be tried
16. **A printer's names for its options in a language,** from `printer-strings-uri` and `printer-strings-languages-supported`: a request in each language and a reader for the `.strings` files it points to. Left out of ADR 0059, as only a dialog needs it, so it was to come with the UI add-ons. It gets an ADR of its own instead, after the Avalonia dialog ([ADR 0096](decisions/0096-print-dialog-for-avalonia.md))
17. **Scanning,** as separate packages, as it is a second kind of device: **eSCL** (AirScan) first, which most network multifunction printers take, over HTTP, found by mDNS as `_uscan._tcp`, reusing direct IPP's discovery, address rules, TLS and stall guard. IPP Scan (PWG 5100.17) where printers take it. Scanners reached only through local drivers, WIA on Windows and SANE on Linux, later, as legacy print drivers are through the spooler. Its first ADR decides the scope: whether scanning belongs in Latiprimere, its packages, and an API that matches printing's. Accepted 2026-12-26 and built, eSCL only, as `Latiprimere.Scanning` and `Latiprimere.Scanning.Escl` ([ADR 0091](decisions/0091-scanning-fax-and-cloud-printing.md)). Merged as #101 on 2026-12-28, to be published with the next release
18. **Fax,** through IPP FaxOut (PWG 5100.15): a job to a printer's `/ipp/faxout`, with the recipient's number. Cheap on the IPP code, but few need it now. CUPS fax queues already take it as a job
19. **Cloud printing:** a print system for printers reached through a cloud service, such as Microsoft Universal Print, over its Graph API, or IPP's own infrastructure printers (PWG 5100.18), so a service in the cloud prints to an office's printer without a VPN. A new adapter package implementing `IPrintSystem`. Proposed and accepted 2026-12-28 ([ADR 0094](decisions/0094-cloud-printing.md)): an office connector first, as a server package and a proxy package, then Universal Print once there is a tenant, in work packages CP-1 to CP-8. CP-1 to CP-7 are built, but for a trial across the internet, and merged as #102 on 2026-12-29; the packages go out with the next preview, and an independent security review of the server is recommended before 1.0
20. **Maintenance commands,** lowest priority: cleaning the heads, a nozzle check, the printer's own self-test page. No print system has a common way: CUPS has commands only for some PPD drivers (`application/vnd.cups-command`), IPP has none, and on Windows each maker has its own. Until one does, they stay with vendor options and the makers' tools

### Licensing: a reminder at build time

- [x] A licence reminder at build time with NuSeal: a warning in applications with neither a `Community` declaration nor a licence file, and a licence file from the website with each Commercial Licence ([ADR 0080](decisions/0080-build-time-licence-reminder.md)). Accepted and built 2026-12-12, after ICT Recht's answers; change 25 of the Commercial terms awaits the owner's check, and the website's licence-file keys are set as Worker secrets before sales open.

### Shared source: Latiprimere.Common

- [x] One home for source that more than one library compiles (owner, 2026-12-23: "Can we put these into a new project (Latiprimere.Common) and link them from there?"). Accepted 2026-12-23 ([ADR 0085](decisions/0085-shared-source-in-latiprimere-common.md)), all three decisions as recommended: `src/Latiprimere.Common`, linked by area into the libraries, never referenced and never shipped, and tested once in `tests/Latiprimere.Common.Tests`. Its areas are `Checks`, `Units` and `Status`, and the files already linked between libraries, which have moved into `Connections`, `Images`, `Pdf`, `Barcodes`, `Text` and `PrinterIds`. No public API changes; millimetres become points in one order everywhere, which can move a length in its last digit. All six work packages, CO-1 to CO-6, built the same day, merged as #91 on 2026-12-24 and released in `11.0.16-preview`

### Companion product: documents (now, beside the core)

Making documents stays out of the core packages. A companion product beside them was accepted on 2026-11-23 ([ADR 0053](decisions/0053-document-generation-companion.md)):

- **Print-first, not a general report engine:** labels, receipts, tickets, packing slips and simple invoices, laid out once and rendered to PDF, ZPL or ESC/POS, at the size the printer's capabilities give
- **Separate packages,** `Latiprimere.Documents.*`, which the core never references, so printing stays free of them
- **Starts now,** not after the 1.0 sign-off as first planned (owner, 2026-12-01: "I'd like everything to proceed without waiting for 1.0"). Its packages are separate, so it doesn't hold 1.0 up

Stages, each useful alone (sizes rough, from ADR 0053):

- [x] Stage 0: a guide to printing PDFs made with QuestPDF, PDFsharp/MigraDoc and HTML-to-PDF tools (a day). Chosen 2026-12-09, on `feature/hold-and-release-jobs`: snippets only, not compiled in the Examples sample, each library named as an example only, with its licence for the reader to check (owner). Written 2026-12-09 as [Printing PDFs from other libraries](site/guides/printing-pdfs-from-other-libraries.md), with PuppeteerSharp and Playwright for HTML; its licensing questions are in the legal review log
- [x] Stage 1: ZPL and ESC/POS builders, `Latiprimere.Documents.Commands` (1–2 weeks). Chosen 2026-12-07; accepted the same day in [ADR 0072](decisions/0072-zpl-and-esc-pos-builders.md), built the same day, and merged as #63: `ZplLabel` and `EscPosReceipt` builders ending as `PrintContent`, `MonochromeImage` from PNGs and grey pixels, barcode data checked before it reaches the printer. Tried on paper when a Zebra and a receipt printer are on hand
- [x] Stage 2: the page model and PDF output in the standard 14 fonts, `Latiprimere.Documents` (3–4 weeks). Chosen 2026-12-10, on `feature/docs-stage-two`; [ADR 0078](decisions/0078-documents-page-model-and-pdf.md) accepted the same day, as recommended: a tree of flowing elements with absolute placement beside it, margins from the printer's printable area, the standard 14 fonts' metrics compiled in, tables, images, and every barcode stage 1 has, QR codes, Data Matrix and PDF417 included, drawn as shapes. The owner added templates: documents saved with placeholders as `.lpdt` files and filled from an object of the type they expect, or from JSON, accepted the same day in [ADR 0079](decisions/0079-document-templates.md): a ZIP of JSON and assets, placeholders checked against a source-generated model when loaded, and misspelt ones a build warning. Built in six work packages in one PR, each shown before the next: DS-1 fonts and text, DS-2 layout, DS-3 images, shapes and tables, DS-4 barcodes, DS-5 templates, DS-6 docs, samples and the demo. All six built by 2026-12-10, merged as #71 on 2026-12-11 and released in `11.0.14-preview`. Tried on paper on the HP when the owner says.
- [x] Stage 2b: embedded TrueType and OpenType fonts, subset, for Latin, Greek, Cyrillic and CJK (2–3 weeks). Chosen 2026-12-25, on `feature/embedded-truetype-opentype-fonts`; [ADR 0089](decisions/0089-embedded-truetype-and-opentype-fonts.md) accepted the same day, as recommended (owner: "Accept all five"): TrueType, OpenType CFF and collections, read without new dependencies and treated as untrusted; each font's embedding licence honoured; subset and embedded as Type0 fonts with `ToUnicode`; GPOS and kern kerning, no shaping; code points, NFC and CJK line breaking; `FontFace` and `FontFamily.Create`, with bold and italic made where a face is missing, and fallback families; fonts in templates as assets; the system's fonts in the designer; Noto fonts under the OFL in the tests, the samples and the demo. `PrintContent.FromText` in other scripts stays for a decision of its own. In six work packages in one PR, each shown before the next: EF-1 reading fonts, EF-2 TrueType in the PDF, EF-3 CFF, EF-4 the public API and layout, EF-5 templates and the designer, EF-6 docs and samples. EF-1 built the same day (owner: "Start EF-1"): the font reader, checked against Windows's fonts and WPF's reader. EF-2 built the same day (owner: "Start EF-2"): TrueType subsets embedded as Type0 fonts, read back through PDFium; the standard fonts' PDFs byte for byte as before. EF-3 built the same day (owner: "Start EF-3"): CFF fonts read, their charstrings checked, and CID-keyed subsets embedded, with Chinese and Japanese read back through PDFium. EF-4 built the same day (owner: "Start EF-4"): `FontFace`, `FontFamily.Create`, made bold and italic faces, fallbacks, composition and CJK line breaking, with an [API review](api-review-embedded-fonts.md), decided the same day. EF-5 built the same day (owner: "Start EF-5"): fonts in templates, and the computer's fonts, fonts from files and fallbacks in the designer. EF-6 built the same day (owner: "Start EF-6"): the guides, a thank-you note in Greek, Russian and Chinese in the Examples sample and the demo, with Noto Sans and a Noto Sans SC subset in `samples/Fonts`, and a Native AOT scenario. Merged as #96 on 2026-12-26, released in `11.0.16-preview`
- [x] Stage 3: documents to label and receipt printers as ZPL or ESC/POS, `Latiprimere.Documents.Rendering` (1–2 weeks, before rolls were added). Chosen 2026-12-25, on `feature/docs-rendered-zpl-esc-pos`; [ADR 0090](decisions/0090-documents-as-zpl-and-esc-pos.md) accepted the same day, as recommended (owner: "Accepted, as recommended"): every page sent as dots, barcodes and text included, laid out so that barcodes are exact to the dot; the builders of stage 1 given back, to cut, copy or add to; pages as long as their content, for receipts, in PDFs, templates and the designer too; grey text black, pale areas white and images dithered. In five work packages in one PR, each shown before the next: RD-1 pages as dots, RD-2 ZPL, RD-3 rolls and ESC/POS, RD-4 rolls in templates and the designer, RD-5 docs and samples. All built the same day; the [API review](api-review-documents-rendering.md) accepted as recommended (owner: "Accept all four"); merged as #97 on 2026-12-26 and released in `11.0.16-preview`; a test on paper waits for a Zebra and a receipt printer
- [x] A visual designer for documents and templates (owner, 2026-12-10: "absolutely what I'd like … It should be both standalone as an app and also showcased in the demo app"): laying out a document by hand, placing placeholders from a model, previewing it filled with sample data, and saving `.lpdt` files ([ADR 0079](decisions/0079-document-templates.md)). A standalone app, and a page of the demo app. Accepted 2026-12-12 in [ADR 0081](decisions/0081-visual-document-designer.md), as recommended (owner: "Accept all five"): an Avalonia control, `Latiprimere.Documents.Designer`, hosted by the standalone app "Latiprimere Designer" in `apps/`, both under the split licence, and by a Designer page in the demo; `.lpdt` files saved with nothing added to the format; a canvas drawn by PDFium as printed; models from a `.lpdm` description the source generator writes, or sample JSON; the app as CI artifacts, as the demo is; text edited in the properties panel, not yet on the canvas. Built on `feature/visual-designer` in work packages, each shown before the next:
  - [x] VD-1: the control library and the app's skeleton; opening and saving `.lpdt`; the outline and the properties panel
  - [x] VD-2: the canvas: layout, PDFium drawing, zoom and selection by click
  - [x] VD-3: editing: the toolbox, commands, undo and redo, drag and drop in the outline, dragging and resizing on the canvas
  - [x] VD-4: models and placeholders: the generator's `.lpdm` output, sample data, the model panel, design and filled views, `DocumentTemplate.WithModelName`, and their API review
  - [x] VD-5: the demo's Designer page, printing and PDF from the app, and the app published as CI artifacts for six targets
  - [x] VD-6: docs: the "Designing documents" guide, the `.lpdm` format and its schema, the app's README and the changelog
  - [x] VD-7: editing on the canvas ([ADR 0081](decisions/0081-visual-document-designer.md)'s amendments of 2026-12-16 and 2026-12-18), each part shown before the next. All parts merged as #87 on 2026-12-23, with P2 as #88, released in `11.0.16-preview`:
    - [x] VD-7a: a right-click menu on the canvas and in the outline, also opened with Shift+F10 and the Menu key. Built on `feature/designer-wysiwyg-editor` and merged with #81 and #82
    - [x] VD-7b: the toolbox and placing by drag, on `feature/designer-toolbox-drag-drop` (amendment of 2026-12-18, accepted), all three steps built and merged as #87: where a drop on the canvas lands in the tree, and flowing elements dragged there; a toolbox of tiles with vector icons replacing the Insert menu; and tiles dragged, clicked then clicked, or placed by keyboard onto the canvas or the outline. Also new elements placed where dropped in absolute and layers elements, Ctrl to copy while dragging, refused drops that say why, and focus on a new element's main property
    - [x] VD-7d: sizing elements on the canvas (amendment of 2026-12-19, accepted), all four steps built and merged as #87, before VD-7c, in four steps, each shown before the next: an element moved with its decorations, and a row item's width kept; size handles on any chosen element, an image's corner keeping its proportions; a row's item widths and least height dragged; and sizes shown while dragging, typed in the chosen element's panel, and changed with Ctrl+Shift and the arrow keys
    - [x] VD-7e: handles on every edge, alignment and images (amendment of 2026-12-20, accepted), all four steps built and merged as #87, before VD-7c, in four steps, each shown before the next: fit-inside images sized only from their corners, in proportion, keeping only a width; an Alignment choice, left, centre, right or fill, and top, middle or bottom; eight handles on every element; and Choose image… to embed a picture, with PNG and JPEG files dropped on the pages
    - [x] VD-7f: decorations as properties of the elements they decorate (amendment of 2026-12-20, accepted), all three steps built and merged as #87, before VD-7c, in three steps, each shown before the next: decorations read and written as an element's properties, in one order, keeping runs in another; only elements chosen, in the outline, on the pages and with Esc; and the panel's Layout, Appearance and Behaviour headings, with conditions on the outermost decoration and Wrap and Unwrap taken away
    - [x] VD-7c: cut, copy and paste of elements, within the designer, built and merged as #87
    - [x] The Panel ([ADR 0078](decisions/0078-documents-page-model-and-pdf.md)'s amendment of 2026-12-20, accepted): P1 built and merged as #87: one `PanelElement` with modes, stacked vertically, stacked horizontally and absolute positioning, with items that fill it and drawing order, in place of the column, row, layers and absolute elements, through the library, its templates and the designer as it stands; P2, flowing horizontally and vertically, built on `feature/p2-flow-stack-modes` and merged as #88 on 2026-12-23
    - [x] VD-7g: the Panel in the designer (ADR 0081's amendment of 2026-12-20, accepted), built with the three modes after P1 and merged as #87: one Panel tile, its Mode converting its items, placement by mode, drawing order, and "column" and "row" said only of tables; the two flows added after P2, merged as #88
    - [x] VD-7h: tables that hold columns and rows (ADR 0081's amendment of 2026-12-20, accepted), folded into VD-8 step 4 and merged as #87: columns and cells in the outline and chosen, their widths and spans, insert and delete columns and rows from anywhere inside, a drop replacing an empty cell's text, and column and row counts
  - [x] VD-8: a designer an invoice can be made in ([ADR 0081](decisions/0081-visual-document-designer.md)'s amendment of 2026-12-21, accepted), the content of the next update, in six steps, each shown before the next: widths in a row kept as they're seen; an editor for each kind of value (numbers, lengths, edges, colours, model paths, formats, fonts); toolbars with icons; tables an invoice is made of, with VD-7h folded in; examples to start from; and printing an object, with a guide tried by hand. All six built and merged as #87 on 2026-12-23, released in `11.0.16-preview`
  - [x] Table lines, column alignment and `PrintAsync` ([ADR 0078](decisions/0078-documents-page-model-and-pdf.md)'s amendment of 2026-12-21, accepted), built before VD-8 step 4 and merged as #87
  - [x] VD-9: typing on the pages, choosing several, aligning and blocks ([ADR 0081](decisions/0081-visual-document-designer.md)'s amendment of 2026-12-26, accepted), kept for later since 2026-12-16 and 2026-12-18, merged as #98 on 2026-12-26 and released in `11.0.16-preview`, in seven steps after a trial, each shown before the next:
    - [x] Step 0: a trial of several styles in one text box, which passed (2026-12-26)
    - [x] Step 1: choosing several elements, by click, keyboard and rectangle, and editing them together (2026-12-26)
    - [x] Step 2: the properties they share (2026-12-26)
    - [x] Step 3: aligning and spacing, with guide lines (2026-12-26)
    - [x] Step 4: dragging into and out of absolute positioning (2026-12-26)
    - [x] Step 5: typing on the pages, and formatting parts of a text (2026-12-26)
    - [x] Step 6: seven ready-made blocks (2026-12-26)
    - [x] Step 7: your own blocks, after an [API review](api-review-saved-blocks.md) (2026-12-26)

## Risks

Brought up to date 2026-11-19 (P3-9).

| Risk | Likelihood | Impact | Mitigation |
|---|---|---|---|
| Windows PDF path is slower or lower quality than expected | Low | High | Spike 3 passed (ADR 0009); printed on the HP ENVY 5640 through its own driver, every manual check passing (2026-11-17); `WindowsOptions.MaxRenderDpi` caps the resolution |
| macOS behaviour differs from Linux CUPS (sandboxing, socket paths) | Low | Low | The macOS runner's own CUPS runs the integration tests in CI, green since 2026-11-17; the checks on a real Mac are P3-8 |
| Another library or service is confused with Latiprimere | Low | Medium | Renamed from CrossPrint before the first release ([ADR 0016](decisions/0016-rename-to-latiprimere.md)) |
| Someone else publishes `Latiprimere.*` packages | Low | Medium | The six package IDs are ours since 0.1.0-preview. The `Latiprimere.` prefix isn't reserved yet (the packages aren't shown as verified on nuget.org, 2026-11-19): request it as [releasing.md](releasing.md) says |
| PrintingTools matures and covers the same ground | Medium | Medium | Differentiate on headless use, direct IPP, raster printing and Native AOT; consider contributing instead |
| Printer-specific bugs swamp the issue tracker | High | Medium | Officially support IPP-conformant behaviour only; the harness's manual mode captures a printer's IPP attributes for a report ([docs/manual-tests](manual-tests/README.md)) |
| Only one real printer has been tried | High | Medium | `ippeveprinter` and the scripted printer stand in for IPP Everywhere printers in CI; the HP ENVY 5640 covers PDF over its Windows driver, raster and IPPS. Reports from users with other printers, through manual mode, will widen it |
| SharpIppNext gaps or abandonment | Low | Medium | Kept behind `IIppClient`; attributes it doesn't model are read from its raw attribute list |
| Tmds.MDns is pre-1.0 | Low | Low | Small and dependency-free, behind `IIppPrinterDiscovery`; mDNS discovery runs in CI since 2026-11-17 ([ADR 0029](decisions/0029-end-to-end-test-harness.md)) |
| PDFium native packaging across RIDs | Low | Medium | Isolated in `Latiprimere.Rendering.Pdfium`; shipped since 0.1.0-preview, and published with Native AOT on all three runners in CI |
| The Windows spooler doesn't record how a job ended | Certain | Medium | Reported as `Completed` with a note, or `Canceled`; PDF jobs to queues routed over IPP report the printer's own outcome ([ADR 0027](decisions/0027-direct-ipp-for-windows-queues.md), [ADR 0036](decisions/0036-wsd-queues-over-ipp.md)) |
| A design mistake in the API is found after 1.0 | Medium | Medium | The 1.0 review ([ADR 0040](decisions/0040-api-review-1-0.md)); after it, additions only, by the rules in CONTRIBUTING.md, with breaking changes waiting for the next .NET major ([ADR 0030](decisions/0030-release-numbering.md)) |

## Open questions for review

None at present.

### Resolved

| Question | Decision | Date |
|---|---|---|
| CONTRIBUTING.md in a public repo | Adapted into a Latiprimere-specific version; ERP and company sections removed | 2026-11-10 |
| Layer mapping | Abstractions → adapters → services → consumers, defined in CONTRIBUTING.md | 2026-11-10 |
| Namespaces and package IDs | `CrossPrint.*` for both (renamed to `Latiprimere.*` on 2026-11-12). `Prodigy.CrossPrint.*` was dropped because the `Prodigy.` NuGet prefix belongs to another owner | 2026-11-10 |
| macOS hardware | A Mac is available for testing | 2026-11-10 |
| Proof-of-concept code | The start of the real packages, built in `src/` and `tests/` | 2026-11-10 |
| Localised strings | Exception messages come from `.resx` resources (English only) | 2026-11-10 |
| Target frameworks | Multi-target `net8.0` and `net10.0` (superseded 2026-11-12) | 2026-11-10 |
| One failing print system breaks the catalog | Skip it with a logged warning when listing or finding the default; fail only if every print system fails ([ADR 0008](decisions/0008-print-system-failure-isolation.md)) | 2026-11-11 |
| `PrintOptions.OutputFile` | Keep it in the cross-platform options; print systems that can't honour it throw `NotSupportedException` ([ADR 0009](decisions/0009-windows-pdf-printing.md)) | 2026-11-11 |
| Default render resolution for Windows PDF | Full device resolution; make the cap configurable later (Phase 2 checklist) | 2026-11-11 |
| Lines over 120 characters | One-off rewrap, plus a 120-column guide in `.editorconfig` | 2026-11-11 |
| Target frameworks, after .NET 8's end of support | `net10.0;net11.0`, built with the .NET 11 SDK ([ADR 0013](decisions/0013-target-net10-and-net11.md)) | 2026-11-12 |
| Vendor-specific settings | A dictionary of print-system-specific settings on `PrintOptions` (`ipp:`, `cups:`, `windows:`), with typed options added for common settings over time ([ADR 0012](decisions/0012-vendor-option-escape-hatch.md)) | 2026-11-11 |
| Licence | A split licence: a free Community Licence for small organisations, non-profits, open source, evaluation and indirect use, and a paid Commercial Licence for everyone else. Contributors sign a CLA ([ADR 0015](decisions/0015-split-licence.md)) | 2026-11-12 |
| Rename before the first release | Rename CrossPrint to **Latiprimere** ("to print broadly"), with every domain checked, the GitHub name and the NuGet ID free ([ADR 0016](decisions/0016-rename-to-latiprimere.md)) | 2026-11-12 |
| Stable IDs for discovered network printers | Identify them by DNS-SD name (`ipp:dnssd:Office Laser`). A lookup tries the known address first, then searches by name, so a new address doesn't lose the printer. Configured printers keep URI IDs ([ADR 0010](decisions/0010-direct-ipp-adapter-design.md)) | 2026-11-11 |
| Retrying a printer that answers `server-error-busy` | Direct IPP resends the job, with growing waits, for up to `IppNetworkOptions.BusyRetryDuration` (2 minutes by default; zero turns it off). Seekable documents only ([ADR 0017](decisions/0017-retry-busy-ipp-printers.md)) | 2026-11-13 |
| Public API before 0.1 | Contracts in the `Latiprimere` namespace; `Add…()` methods in `Microsoft.Extensions.DependencyInjection`; rendering contracts in `Latiprimere.Rendering`; `CancelAsync` on `IPrintJob` returning whether it was in time; token defaults; `IPrintSystem : IDisposable`; `Id` rather than `ID`; the public API analyzer ([ADR 0018](decisions/0018-api-review-0-1.md)) | 2026-11-13 |