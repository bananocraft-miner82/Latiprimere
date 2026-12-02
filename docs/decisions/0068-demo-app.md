# 0068: A cross-platform demo app

- Status: Accepted
- Date: 2026-12-01

## Context

Owner, 2026-12-01: "I'd like to add a demo app that will implement as many features of Latiprimere as we can reasonably fit in - ideally all of them. It must be fully cross-platform and purely focus on printers and printing, including finding and listing printers, displaying their attributes, status etc and as far as printing documents and images."

What exists:
- **The CLI sample** (`samples/Latiprimere.Cli`) lists printers, shows capabilities and status, and prints. It shows a subset, one command at a time, and nothing live.
- **The Examples sample** (`samples/Latiprimere.Examples`) runs each guide's example. Each shows one feature on its own.
- **Nothing shows the whole library at once,** or what it looks like behind a desktop app's Print button, one of the plan's four scenarios ("Cross-platform desktop apps: Avalonia/MAUI app needs a 'Print' button").
- **The plan's UI add-ons** (print dialogs and preview for Avalonia, MAUI, WPF and WinForms) have no app to try them in. Neither does the planned preview without a UI framework.
- **Avalonia and MAUI ship no desktop printing API** ([feasibility.md](../feasibility.md)), which is the gap Latiprimere fills.

Which desktop UI runs on all three platforms:
- **Avalonia** runs on Windows, macOS and Linux (X11, and Wayland through XWayland), is MIT-licensed, supports Native AOT with compiled bindings, and is the framework the plan names first for UI add-ons. 12.2.0 is the current stable release (23 November 2026).
- **MAUI** has no Linux desktop.
- **Uno Platform** runs on all three, but is less proven on the Linux desktop.
- **A local web app** (ASP.NET Core and a browser) runs everywhere, but shows the web scenario, which the Examples sample's web service already covers, not a desktop app.

## Decision

Owner, 2026-12-01: "Use recommendations", for the stack and for questions Q1 to Q7 put with it. D1 to D12 record them. Then, on the five points the draft left open: "Accept all open points as recommended" (see "Settled on review").

**D1. The stack.**

| Layer | Choice |
|---|---|
| UI | Avalonia 12, the current stable release when the skeleton is built, with its Fluent theme, light or dark as the system is |
| Pattern | MVVM with `CommunityToolkit.Mvvm`, whose source generators need no reflection, and Avalonia's compiled bindings |
| Hosting | `Microsoft.Extensions.Hosting`: dependency injection, logging and configuration as an application has them |
| Settings | JSON through a `System.Text.Json` source-generated context, so it trims |

New dependencies, all MIT: `Avalonia`, `Avalonia.Desktop`, `Avalonia.Themes.Fluent`, `Avalonia.Fonts.Inter`, `CommunityToolkit.Mvvm`, `Microsoft.Extensions.Hosting`, and `Avalonia.Headless` for the tests. They go in `Directory.Packages.props`, for the demo only; nothing in `src/` gains a dependency. Dependabot already watches the file, with the Avalonia packages in a group of their own.

**Avalonia's build-time telemetry is kept out** (owner, 2026-12-01: "Exclude the task"). Every Avalonia package depends on `Avalonia.BuildServices`, whose build task sends Avalonia a record of each build: a hashed project name, the target framework, the operating system, a random ID for the machine, its processor count and memory, whether it is a virtual machine or server, the IDE, and whether an AI coding agent ran the build. Its README says a build with no Avalonia licence is always free to opt out; the demo uses only Avalonia's MIT packages, with no licence. So:
- **`samples/Directory.Build.props`** references `Avalonia.BuildServices` without its build assets in every project whose name starts with `Latiprimere.Demo`, so its targets are never imported and the task never runs, on any machine, without anyone setting anything. Each project needs it, as an exclusion doesn't flow through a project reference.
- **CI sets `AVALONIA_TELEMETRY_OPTOUT=1`** as a backstop, for a project that forgets.
- **CONTRIBUTING.md says** any other project that references Avalonia needs the same exclusion.

**D2. Where it lives.** `samples/Latiprimere.Demo`, in the solution's `/samples/` folder, with project references to every package in `src/`, as the CLI sample has, so it always shows `main`. Its tests in `samples/Latiprimere.Demo.Tests`.

**D3. Build rules (Q1, Q2).**
- **`net10.0` only,** the LTS release, set in its project file over the repository's `net10.0;net11.0`. A desktop app gains nothing from both.
- **Warnings stay errors,** with the analysers as for the rest of the repository.
- **XML documentation not required** in the demo, as view models, views and Avalonia's generated code would need it on every member for no reader: `GenerateDocumentationFile` off and StyleCop's documentation rules off for the demo's two projects only. Comments still explain anything not obvious, as CONTRIBUTING.md asks.

**D4. Strings (Q3).** Every string the user sees in `.resx` files, through the source generator, as the CLI sample does, so a translation needs no code change. English only for now.

**D5. Credentials (Q4).** Passwords for CUPS, IPP printers and PDFs are asked for when needed and kept in memory for the session only: never written to the settings file, the logs or the diagnostics. User names are saved. No OS secure store, so no platform-specific dependency.

**D6. Without printers (Q5).** No fake printer in the demo: the scripted printer is test code and pulls in ASP.NET Core. To try it without paper, the virtual printers ([tools/virtual-printers](../../tools/virtual-printers/README.md)) give CUPS queues on Linux and macOS, and `ippeveprinter` on `127.0.0.1` as a network printer on any platform. The demo's README says how.

**D7. Packaging (Q6).** A self-contained build for each platform and architecture, zipped: `win-x64`, `win-arm64`, `linux-x64`, `linux-arm64`, `osx-x64`, `osx-arm64`. No installers, and no signing. Native AOT where it holds up (see DA-7), otherwise trimmed. Built by CI and kept as workflow artifacts for a few days, not attached to GitHub releases (see "Settled on review").

**D8. Scope (Q7).** Everything in the coverage table, including the Windows Print Ticket viewer and the raw ZPL and ESC/POS samples.

**D9. Settings and the print systems.**
- **Saved in** the user's application data folder (`%APPDATA%`, `~/.config` or `~/Library/Application Support`), under `Latiprimere.Demo/settings.json`.
- **A service owns the container:** the demo builds its `ServiceProvider` from the settings, with `AddLatiprimere()`, `AddLatiprimereCups()`, `AddLatiprimereWindows()`, `AddLatiprimereIpp(…)` and `AddLatiprimerePdfium(…)` as each is turned on, as the README shows. Applying changed settings stops every watch, disposes the old provider and builds a new one; the views then read again.
- **Jobs survive a rebuild** by their printer and job IDs: the Jobs tab looks each up again with `GetJobAsync`, which shows that member too.
- **The IPP address store** (`IppNetworkOptions.AddressStorePath`, [ADR 0038](0038-remembered-addresses.md)) is a file in the same folder, so remembered addresses work as in an application.

**D10. Previews.**
- **PDF:** pages rendered through `IPdfRasterizer`, Latiprimere's own, registered on every platform by `AddLatiprimerePdfium`, in bands into an Avalonia `WriteableBitmap`, at a resolution for the screen. A password-protected PDF asks for its password (`PdfOpenOptions.Password`).
- **JPEG and PNG:** Avalonia's own decoder, placed on the chosen paper size inside its printable area, as fit, fill or actual size (`ScalingMode`).
- **Text:** shown in a monospaced font on the paper. Latiprimere's layout of text is internal, so the preview is close to the printout, not the same; the plan's "preview without a UI framework" would make it exact, and the demo uses it when it exists.
- **Raw:** no preview; the data is shown as text with control codes escaped.

**D11. Tests.** View-model tests with xunit.v3, against the fakes of `tests/Latiprimere.Testing`: the options form built from capabilities, the coverage of exceptions, settings round trips, a rebuild keeping jobs. No UI automation unless a view has logic a view model can't hold. The demo is also started on each platform by hand before each release, as part of the manual tests.

**D12. Diagnostics.**
- **Logs:** an `ILoggerProvider` of the demo's own fills a list, filterable by level and category.
- **Traces and metrics:** an `ActivityListener` and a `MeterListener` on `LatiprimereTelemetry.Name` ([ADR 0065](0065-tracing-and-metrics.md)) show spans as they end, with their tags, and each instrument's latest values. No OpenTelemetry dependency.
- **Health:** `AddLatiprimerePrinter` for the chosen printer, run through `HealthCheckService` on request, with its result's data.
- Nothing in diagnostics shows a password, as Latiprimere's own telemetry never records one.

### The layout

One window. On the left, the printers; on the right, tabs for the chosen printer; along the top, Jobs, Settings and Diagnostics, each a page of its own.

```
┌───────────────────────────────────────────────────────────────────────────┐
│ Latiprimere Demo            [Printers] [Jobs (2)] [Settings] [Diagnostics] │
├──────────────────────┬────────────────────────────────────────────────────┤
│ ⟳ Refresh  + Add…    │ HP ENVY 5640   ● Idle · accepting jobs             │
│ ⚠ Windows skipped ▸  │ [Overview] [Status] [Capabilities] [Print]         │
│ CUPS                 │ ┌────────────────────────────────────────────────┐ │
│  ★ PDF        ● Idle │ │                                                │ │
│    Office HP  ● Busy │ │            (the chosen tab)                    │ │
│ Network (IPP)        │ │                                                │ │
│    HP ENVY    ● Idle │ └────────────────────────────────────────────────┘ │
├──────────────────────┴────────────────────────────────────────────────────┤
│ 3 printers · 1 print system skipped                    Last read 18:42:07 │
└───────────────────────────────────────────────────────────────────────────┘
```

- **Printers:** the catalog's listing, grouped by print system (`PrinterInfo.PrintSystemName`, [ADR 0069](0069-print-system-name-on-printer-info.md)), the default starred, each with its state. A banner for each print system skipped, with its reason. Refresh; Add a network printer by URI (added to the IPP settings, then applied as D9) and mDNS discovery on or off, both from DA-5.
- **Overview:** the printer's info and details: make and model, location, description, firmware, icons, its web page and supplies page as links, and a button for each way it can identify itself, with a message where it shows one.
- **Status:** followed live while the tab is open: state, message, reasons with their severity, whether it takes jobs, and supplies as level bars in their colours, receptacles marked as filling.
- **Capabilities:** every list, with defaults marked. Paper sizes with a drawing of each one's printable area and whether it prints borderless; custom and roll size ranges; vendor options with their kinds, choices and limits; the options the print system applies. On Windows, the queue name and the Print Capabilities and default Print Ticket as XML.
- **Print:** the content on the left, the options in the middle, the preview on the right; Print and Print test page. Whether jobs are validated first is an IPP setting (`ValidateJobs`), not a button.
- **Jobs:** the session's jobs, and the last 20 from earlier runs (DA-4), each with its state, a timeline of its statuses, pages done, reasons and message, and Cancel; and a lookup by printer and job ID.
- **Settings:** each print system on or off, with its options. Apply rebuilds, as D9.
- **Diagnostics:** logs, spans, metrics and health, as D12.

### The print form

- **Content:** a PDF (and its password), JPEG, PNG, text (from a file in a chosen encoding, or typed), or raw data (a file, or a built-in ZPL label or ESC/POS receipt). A format the printer doesn't list in `DocumentFormats` is marked, not refused, as Latiprimere converts most.
- **Options built from the capabilities:** each list offers only what the printer reports, with its default first as "Printer default". An option the print system doesn't apply (`AppliedOptions`) is disabled, with the reason. Copies limited by `MaxCopies`; page ranges typed as `1-3, 7`; a custom paper size checked against the ranges; borderless only where the paper size's printable area allows it; finishings as a list of checkboxes.
- **Vendor options** as editors made from each option's kind: a list for choices (several where it allows), a number within its limits, or text.
- **Print to file:** a path for `OutputFile`, where the print system writes one.
- **Errors explained, not only shown:** see "Errors" below.

### Errors

Each of Latiprimere's exceptions has its own response, so the demo shows how an application should handle it:

| Exception | The demo |
|---|---|
| `PrintCertificateException` | Shows the certificate's fingerprint and the printer's URI, and offers to trust it: added to `PrinterCertificateFingerprints` (or `IppPrinterCertificateFingerprints` on Windows), saved, and applied |
| `PrintAuthenticationException` | Asks for a user name and password, kept as D5, and tries again |
| `PrinterNotFoundException` | Says the printer has gone, and refreshes the list |
| `PrintSystemUnavailableException` | Says which print system isn't available, as the skipped banner does |
| `NotSupportedException` from `SubmitAsync` | Names the setting the printer can't apply |
| `PrintException` | Its message, and its native error code where there is one |

### What it covers

Every public type, by where the demo uses it:

| Area | Members | Where |
|---|---|---|
| Catalog | `IPrinterCatalog.GetPrinterListingAsync`, `GetPrinterAsync`, `GetDefaultPrinterAsync`; `PrinterListing`, `SkippedPrintSystem`, `PrinterInfo` (with `PrintSystemName`, ADR 0069) | Printers |
| Details | `GetDetailsAsync`, `PrinterDetails`, `PrinterFirmware`, `IdentifyAsync`, `IdentifyAction` | Overview |
| Status | `GetStatusAsync`, `WatchStatusAsync` (both, with the poll interval from Settings), `PrinterStatus`, `PrinterState`, `PrinterSupply` | Status, Printers |
| Capabilities | `GetCapabilitiesAsync`, `PrinterCapabilities` (every property), `FindPrintableArea`, `GetPrintableAreaAsync`, `PrintableArea`, `PageMargins`, `MediaSize` (named sizes, `FromPwgName`, `Custom`), `MediaSizeRange.Contains`, `MediaType`, `InputTray`, `OutputBin`, `VendorOption`, `VendorOptionChoice`, `VendorOptionKind`, `AppliedOptions`, `PrintOptionKinds` | Capabilities, Print |
| Content | `PrintContent.FromPdf` (both), `FromJpeg`, `FromPng`, `FromText` (both), `FromRaw`; `DocumentFormat` | Print |
| Options | `PrintOptions` (every property), `ColorMode`, `DuplexMode`, `PageOrientation`, `PrintQuality`, `ScalingMode`, `Finishing`, `PageRange` | Print |
| Jobs | `SubmitAsync`, `PrintTestPageAsync`, `GetJobAsync`, `IPrintJob` (`GetStatusAsync`, `WatchStatusAsync`, `CancelAsync`, `GetFeature<T>()`), `PrintJobExtensions`, `PrintJobStatus`, `PrintJobState` | Print, Jobs |
| Platform features | `GetFeature<T>()`, `IWindowsPrinter` (`QueueName`, `GetPrintCapabilitiesAsync`, `GetDefaultPrintTicketAsync`) | Capabilities |
| Errors | `PrintException` and its four subclasses | Everywhere, as "Errors" |
| CUPS | `CupsOptions` (every property), `CupsEncryption` | Settings |
| IPP | `IppNetworkOptions` (every property), `IppRasterFormat` | Settings, Printers |
| Windows | `WindowsOptions` (every property) | Settings |
| Rendering | `PdfiumOptions`, `IPdfRasterizer`, `IRasterDocument`, `PdfOpenOptions`, `RasterRenderOptions`, `RasterBand`, `RasterPixelFormat`, `PageSize` | Settings, Print's preview |
| Telemetry | `LatiprimereTelemetry.Name`, `AddLatiprimerePrinter` | Diagnostics |

Not covered:
- **`IPrinterCatalog.GetPrintersAsync`:** the listing gives the same printers and the print systems skipped too, so the demo doesn't call it separately (owner, 2026-12-02).
- **The factories' `Create` methods:** the demo registers its print systems through dependency injection, as applications do; the Examples sample shows the factories.
- **A server certificate callback** (`ServerCertificateValidationCallback`): it is code, not a setting. Trusting a fingerprint (above) shows the same thing.
- **A printer's whole queue of jobs,** which the library doesn't have yet (the plan's `GetJobsAsync`). The Jobs tab gains it when it does.

### Work packages

Each starts only once the owner has reviewed it; each ends with the demo building on all three platforms in CI.

| | Work | Done when |
|---|---|---|
| DA-1 | The skeleton: projects, host, settings, the shell window, the resource strings, CI | It starts on Windows, Linux and macOS, with empty pages |
| DA-2 | Printers, Overview, Status and Capabilities | Every catalog, details, status and capabilities member shows |
| DA-3 | Print: content, the options form, vendor options, preview, test page | A PDF, image, text and raw job prints on the virtual printers and the HP |
| DA-4 | Jobs | Jobs followed live, cancelled, and looked up after a rebuild |
| DA-5 | Settings, trusting a certificate, credentials | Every option of every print system can be set, and IPPS with a self-signed certificate works from the prompt |
| DA-6 | Diagnostics | Logs, spans, metrics and health show for a job |
| DA-7 | Publishing, Native AOT, docs | Zipped builds for all six targets from CI; the README; this ADR, plan.md and progress.md updated; a changelog line |

### Settled on review

Owner, 2026-12-01: "Accept all open points as recommended".

1. **The layout and the print form** as above.
2. **The coverage table** as above, nothing left out or moved.
3. **The name:** "Latiprimere Demo", project `Latiprimere.Demo`.
4. **The builds:** CI artifacts only, until the question about redistributing third-party components on the owner's private list is answered. Attaching them to releases then needs an amendment here.
5. **The work packages** in the order above, each reviewed by the owner before it starts.

### DA-2 in detail

Reviewed 2026-12-02 (owner: "Use recommendations", on the five questions below). Done when every catalog, details, status and capabilities member in the coverage table shows, tried by hand on the Windows queues at hand and the HP.

**Decided on review:**
1. **Grouping by print system** through a new `PrinterInfo.PrintSystemName`, built first in the library ([ADR 0069](0069-print-system-name-on-printer-info.md)). Not a flat list, and never by reading the IDs, which their documentation calls opaque.
2. **Printer icons are fetched,** the 128-pixel one, guarded: `http` and `https` only, at most 1 MB, 5 seconds, the system's certificate trust; anything else gives a generic icon. `PrinterDetails` asks that an icon be trusted no more than the printer.
3. **Only the selected printer is followed live.** The others keep the state the listing gave, until Refresh.
4. **Adding a network printer and discovery on or off come in DA-5,** with the other IPP settings.
5. **`GetPrintersAsync` isn't called separately** (see "Not covered").

**The list.** Read with `GetPrinterListingAsync` when the page first opens, on Refresh, and when the settings rebuild the print systems. It shows "Looking for printers…", the printers grouped by print system, "No printers found", "No print system is available" for `PrintSystemUnavailableException` (every print system turned off included), or a failure with its message; and a banner for each print system skipped, with its exception's message. Each row: the default's star, the name, a state dot, make and model and location. The printer chosen is the last one chosen (a new setting, `LastPrinterId`), else the catalog's default (`GetDefaultPrinterAsync`), else the first; it is looked up with `GetPrinterAsync`, and `PrinterNotFoundException` says the printer has gone and reads the list again. The selected row's state follows the Status tab's watch.

**The printer.** A header with its name, state and whether it takes jobs; tabs for Overview, Status, Capabilities, and Print (DA-3). Each tab reads when first opened and on Refresh, with a cancellation token of its own, as pages have, so leaving a tab or changing printer stops its work.

**Overview.** The name, ID (with Copy), description, location, make and model, default, and print system. From `GetDetailsAsync`: the web page and supplies page as links opened in the browser (`http` and `https` only), the firmware as a table, the icon (decision 2), and Identify: the printer's identify actions as chips, a message checked against the 127-byte UTF-8 limit as it's typed, and a button, disabled when the printer lists no actions, that calls `IdentifyAsync`. Empty details are explained, such as a Windows queue's, which come only through its IPP printer.

**Status.** Followed with `WatchStatusAsync` at the default interval (5 seconds; a setting from DA-5) while the tab is open: the state, the message, whether it takes jobs (yes, no or unknown) and when it was read. Reasons with a severity from their suffix (`-error`, `-warning`, `-report`, else information) and plain words for the common ones, from the strings; others as their keyword. Supplies as level bars in their colours, striped for several, grey for none; "Unknown" without a level; a receptacle shown as how full it is, drawn apart from ink and toner. The last 20 statuses received, with their time and what changed.

**Capabilities.** Read once with `GetCapabilitiesAsync`, in sections that fold, each list that isn't reported saying so: document formats; paper sizes, with each size's dimensions, margins, borderless and the default, and a drawing of the chosen size's printable area (`FindPrintableArea`); custom and roll ranges; "Check a size", which reads a PWG name (`FromPwgName`) or a width and height (`Custom`), and gives the ranges that contain it (`Contains`) and its printable area (`GetPrintableAreaAsync`, the only source on Windows); media types, trays, bins; orientations, duplex, colour and quality, with defaults; copies and page ranges; finishings; vendor options with their key, name, kind, choices or limits, default and whether they take several; every `PrintOptionKinds` flag, ticked where `AppliedOptions` has it. On Windows, through `GetFeature<IWindowsPrinter>()`: the queue name, and the Print Capabilities and default Print Ticket on request, as XML to read and copy.

**Shared, for the later packages:** display names for enum values in the strings, falling back to the value itself for the enums that may grow; an error presenter giving each of Latiprimere's exceptions its title and explanation as "Errors" above, with a certificate's fingerprint shown (the actions to trust it and to give credentials come in DA-5); links opened through Avalonia's launcher, `http` and `https` only.

**Tests.** View models against a fake catalog and printer whose statuses the test scripts: every state of the list, skipped print systems, the remembered and the default choice, a printer gone, status changes and the watch stopping when the tab closes, reason severities, supply levels, empty capabilities, "Check a size", the identify message's limit, and printers with and without the Windows feature. The headless window test shows the Printers page with fake printers.

### DA-3 in detail

Reviewed 2026-12-02 (owner: "Use recommendations", on the five questions below). Done when a PDF, a JPEG, a PNG, text and raw data each print from the demo, and a test page: on Windows to Microsoft Print to PDF, as a file, and the HP's queue, each sheet on the HP only when the owner says; the virtual CUPS printers wait for Linux. Every member in the coverage table's Content and Options rows is used, and the Rendering row through the preview.

**Decided on review:**
1. **The print services hand out the `IPdfRasterizer`** from Latiprimere's own container, or none when PDFium is turned off, so the preview uses the rasteriser applications get; without it, a PDF's preview says it needs PDFium.
2. **The last job stays on the Print tab,** followed live with Cancel, and goes into a list of the session's jobs (`ISessionJobs`) that the Jobs page (DA-4) shows.
3. **A list the printer doesn't report offers every value Latiprimere knows,** marked "not listed by the printer": the enums' values, and the common paper sizes, `MediaSize.A4`, `Letter` and the rest. A printer that lists values is offered only those.
4. **Files can be dropped** on the Content column, as well as picked.
5. **Two raw samples are built in,** as resources: a small ZPL label, and an ESC/POS receipt that cuts the paper.

**The layout.** Three columns, Content, Options and Preview; under them Print, Print test page, and the last job.

**Content.** A PDF, with a password if it has one (`FromPdf`, both); a JPEG or PNG (`FromJpeg`, `FromPng`); text from a file in UTF-8, UTF-16, Windows-1252 or ISO-8859-1 (`FromText(stream, encoding)`), or typed (`FromText(string)`); raw data from a file or a built-in sample (`FromRaw`). The format comes from the file's extension, and can be changed. A format the printer's `DocumentFormats` don't list is marked, not refused, as Latiprimere converts most; raw data goes as it is, with a warning that a printer that doesn't speak its language prints nonsense. The file is opened when Print is pressed and disposed once `SubmitAsync` returns, as `PrintContent` asks; one changed or gone since it was chosen is explained.

**Options.** Every control starts at the printer's default, so nothing is set, as the catalog compares with `PrintOptions.Default`, until it is changed. Job name (the file's name by default); copies, 1 to `MaxCopies`; collate, enabled with more than one copy; page ranges typed as `1-3, 7`, parsed into `PageRange`s and checked as typed, disabled for raw; paper size from the listed sizes, or Custom, checked against `CustomMediaSizes`; media type, tray and bin; duplex, orientation, colour and quality; scaling, for images only; finishings as checkboxes; borderless, enabled only for a size whose printable area allows it (`PrintableAreas`, else `GetPrintableAreaAsync`); vendor options, edited by kind (a list, several where allowed; a number within its limits; text); print to file, a path from a save dialog. A setting the print system doesn't apply (`AppliedOptions`) is disabled, with why.

**Preview.** The chosen paper in the chosen orientation, with its printable area. A PDF's pages rendered by `IPdfRasterizer` in bands at the preview's size, page by page, pages outside the ranges dimmed; monochrome in grey (`Gray8`), black and white only without smoothing (`RasterRenderOptions`); a password-protected PDF opened with its password (`PdfOpenOptions`). Images decoded by Avalonia and placed as the scaling says. Text in a monospaced font at 10 points within half-inch margins. Both are close to the printout, not the same, as Latiprimere's layout is internal, and the preview says so; raw data is shown as text with its control characters escaped.

**Printing.** Print calls `SubmitAsync`; Print test page calls `PrintTestPageAsync` with the same options. Failures are explained by the error presenter, a `NotSupportedException` naming the setting, an `ArgumentException` its field. The last job shows its ID, its status followed with `IPrintJob.WatchStatusAsync` until it ends, pages done and reasons, and Cancel (`CancelAsync`).

**Tests.** The options built from the controls, untouched ones left at their defaults, and settings the print system doesn't apply disabled; page ranges parsed and wrong ones refused; a custom size against the ranges; borderless only where allowed; each vendor option kind's value; each content kind's factory and encoding, and the file opened and disposed around the submission; the test page with the same options; failures explained; the last job followed and cancelled; PDF pages rendered through a fake rasteriser with the band size, pixel format and options expected; the headless window showing the Print tab.

### DA-4 in detail

Reviewed 2026-12-02 (owner: "Use recommendations except for third - call GetFeature for show", on the four questions below). Done when jobs are followed live, cancelled, looked up by their IDs, and found again after the print systems are rebuilt and after the demo restarts, with every member of the coverage table's Jobs row used, tried by hand on the test queues at hand.

**Decided on review:**
1. **Every unfinished job is followed while the Jobs page is open,** so the list stays current; a finished job isn't followed.
2. **The last 20 jobs are remembered between runs:** their printer and job IDs, what was printed and when, never the documents, in the settings; at start-up they are listed as from an earlier run and looked up again with `GetJobAsync`, which is what that member is for. This widens D9's "the session's jobs".
3. **`IPrintJob.GetFeature<T>()` is called for show:** no print system offers a job feature yet, so the job chosen shows what `GetFeature<IPrintJob>()` gives, the job itself, and says that platform features for jobs would appear there. It stays in the coverage table.
4. **The Print tab keeps its last job,** as DA-3 built it; this page has them all.

**The layout.** Along the top, "Find a job": a printer from the catalog's listing, a job ID, and Find. On the left, the jobs, newest first, each with what was printed, the printer, when, its state and pages printed, and "Clear finished" above them. On the right, the job chosen.

**The list.** Jobs printed from the Print tab (from `ISessionJobs`), jobs found with Find, marked as looked up, and jobs from earlier runs, marked so. Each row follows its job's status; a finished job (printed, cancelled or failed) stays until "Clear finished", which also forgets it between runs.

**The job chosen.** Its ID, printer by name and ID, state, the print system's message, its reasons as keywords, pages printed and when it was read: the message is Latiprimere's own explanation of the most telling reason ([ADR 0043](0043-job-state-reasons.md)), so the demo doesn't word the keywords itself, and a Windows job, which gives no reasons, says so. Every status received, newest first, with what changed. Cancel (`CancelAsync`), saying what came of it: a job the print system no longer knows has most likely finished, in the documentation's words. Read again (`GetStatusAsync`). And `GetFeature<IPrintJob>()`, as decided.

**Following.** With `PrintJobExtensions.WatchStatusAsync`, at its default interval of 500 ms, while the page is open; the Print tab's last job uses the `IPrintJob` member with an interval, so both are used.

**Find a job.** `GetPrinterAsync` for the printer chosen, then `GetJobAsync` with the ID. `null` says the print system no longer knows the job: it has most likely finished, and whether it printed can't be told; a Windows queue forgets a job as soon as it has printed, unless it keeps printed documents, as "Latiprimere Retained" does. A printer gone, or a print system failing, is explained by the error presenter.

**After a rebuild, and at start-up.** Each job keeps its printer ID (`IPrintJob.PrinterId`, which `SessionJob` gains) and job ID. When the settings rebuild the print systems, every job's `IPrintJob` belongs to the old ones, so each is shown as "Reconnecting…" and looked up again: `GetPrinterAsync`, then `GetJobAsync`. A job no longer known is shown so, and isn't followed.

**Tests.** Jobs added from the session list followed, finished ones not, and leaving the page stopping all of it; rows and the history following statuses; "Clear finished" removing only finished jobs and forgetting them; Cancel, including one refused, and Read again; Find with a job found, one not known, a printer gone, and no ID; every job found again after a rebuild, or shown as no longer known; jobs saved, at most 20, and looked up at start-up; `GetFeature` shown; the headless window showing the Jobs page.

### What building found

**DA-1, the skeleton** (owner: "Build DA-1", 2026-12-01). Built on `feature/demo-app-skeleton`:
- **Avalonia 12.2.1** targets `net10.0`, and compiled bindings and `x:Static` reach the demo's internal view models and its generated, internal strings class, so nothing in the demo is public but the app and its views.
- **The headless test package doesn't run under xUnit v3 4.x:** `Avalonia.Headless.XUnit` 12.2.1 is built for xUnit v3's 3.x releases, and its `[AvaloniaFact]` fails to find its tests with a missing method. The window test uses `Avalonia.Headless`'s `HeadlessUnitTestSession` directly instead, from an ordinary `[Fact]`, through an assembly fixture. Disposing the session hangs the test run, waiting for its dispatcher's thread, so it is left to end with the process, as `Avalonia.Headless.XUnit` does with its own.
- **`init` properties lose their defaults in source-generated JSON:** a settings file missing a property read it as `false`, not the `true` it starts with, which would have turned a print system off. The settings records have setters instead, and a test reads a file with a property missing.
- **A catalog with no print system throws `PrintSystemUnavailableException`** when listing, not an empty list, as documented. The Printers page (DA-2) shows it as "no print system", for a user who turned them all off.
- **macOS's folder for application data** is what .NET calls `LocalApplicationData`, `~/Library/Application Support`; its `ApplicationData` there is `~/.config`, which Mac apps don't use. Not yet run on a Mac: that waits for the time at the Mac the sign-off needs.

**DA-2, Printers, Overview, Status and Capabilities** (owner: "Build DA-2", 2026-12-02). Built on `feature/demo-app-overview-status-capabilities`, after [ADR 0069](0069-print-system-name-on-printer-info.md) on the same branch:
- **The window's tabs choose their first page as soon as they have pages,** before the demo has read its settings and built its print systems, so the Printers page opened early and showed "The print systems haven't been built yet" above a list that then loaded. The main window now opens a page only once it has started. Found by running it; a test now chooses a page before starting.
- **A Windows queue's capabilities list no printable areas,** as `GetPrintableAreaAsync`'s documentation says, so every margin read "Not reported". The Capabilities tab now asks `GetPrintableAreaAsync` for the size chosen when the capabilities don't say, once for each size, and fills in its row: Microsoft Print to PDF answers no margins, and the HP ENVY's queue 3.3, 3.3, 16 and 3.3 mm on A4.
- **The margins didn't fit beside the drawing,** so they are given as `top / right / bottom / left mm` under a heading that says so, and the drawing is below the table.
- **Pages and tabs share one base,** `ActivatableViewModel`: a token for while each is open, its work started when it opens, and anything that work doesn't handle shown as its error rather than lost.
- **The settings in use are shared** through `ICurrentSettings`, which the main window reads at start-up and the Printers page saves the printer chosen to; a save that fails is logged, and the settings stay in use.
- **Tried by hand** on this machine's Windows queues, the HP's among them, through UI Automation and window captures: the list grouped under Windows, the default starred, a paused queue stopped with its reason, the Overview's info, and both tabs above. Not tried: a printer with icons, supplies or identify actions, which needs the HP over IPP, so DA-5's adding of network printers, or a CUPS queue on Linux or the Mac.

**DA-3, the Print tab** (owner: "Build DA-3", 2026-12-02). Built on `feature/da-three-print-tab`:
- **Two columns, not three:** with the printer list beside it, three fixed columns left the preview about 120 pixels wide. Content and Options now share one scrolling column on the left, and the preview takes the rest; the window starts at 1280 by 820, not 1100 by 720.
- **Printed by hand on this machine,** through UI Automation and Win32 messages to the file dialogs: the built-in ZPL label to the "Latiprimere Raw" test queue, whose file then held the sample's bytes unchanged; typed text to Microsoft Print to PDF, a 190 KB PDF; the ESC/POS receipt to the paused test queue, then cancelled from the tab, which left the queue empty. A three-page PDF chosen through the open dialog previewed through PDFium, page by page. No sheet went to the HP.
- **Text to a "Generic / Text Only" queue is refused before anything is sent,** as on Windows Latiprimere lays text out as a PDF, which that driver can't print; the tab says so in Latiprimere's own words. The demo needed no change: it is the library behaving as documented.
- **Microsoft Print to PDF asks where to save** when no file is chosen to print to, with Windows' own dialog, as virtual printers do in an application with a window; `OutputFile` avoids it.
- **Windows changes its default printer to the one printed to last** when "Let Windows manage my default printer" is on, so printing from the demo moves the default star in the list. That is Windows, not the demo.
- **Printing a file mustn't let go of it before the job is submitted:** the first draft returned `SubmitAsync`'s task without awaiting it, so the file would have been disposed while it was read. Caught in review before any test ran.
- **A printable area the printer doesn't give stays unknown,** rather than read as no margins, and is asked for once for each paper chosen.
- **Raw data shows no paper** behind its text in the preview, and the last job's panel wraps, so Cancel stays in view beside a long message.
- **DA-2's Status tab said it had a status before filling it in,** so for a moment it could read "Unknown" beside "read at"; a test running it on another thread found it. It now says so last.
- **Not tried by hand:** a JPEG or PNG printed, borderless, finishings and vendor options on a printer that takes them, and the HP, which waits for the owner's word; the preview's image placement and every option are covered by the tests.

**DA-4, the Jobs page** (owner: "Build DA-4", 2026-12-02). Built on `feature/DA-4-jobs-page`:
- **`IPrintJob` already carries its printer's ID,** so `SessionJob` didn't need to gain it, as the design said; it gains the printer's print system's name instead, so a job printed here can say that Windows gives no reasons before it is ever looked up.
- **Settings holding a list no longer compare equal after a round trip,** as a record compares a list by reference: the settings tests compare the settings by their contents, and a test saves and reads back the jobs to remember.
- **`GetFeature<IPrintJob>()` gives the catalog's own wrapper,** `CatalogPrintJob`, not the print system's job: the job an application holds is the catalog's, which is what asking for `IPrintJob` gives. The page names the type it gets.
- **A status read again can be the same as the one before,** which the watch never gives, so the history says "no change" for it rather than that something it doesn't show changed.
- **Tried by hand** on this machine's test queues, through UI Automation: a job put on "Latiprimere Paused" from outside the demo found by its ID, followed, and cancelled from the page, which the queue showed empty; a printed job kept by "Latiprimere Retained" found as printed, with no pages counted, as that queue reports none; an ID no queue knows explained in `GetJobAsync`'s words; after a restart, both listed as from an earlier run and looked up again, the cancelled one as no longer known; "Clear finished" then emptied the list and the saved jobs. No sheet went to the HP.
- **Not tried by hand:** a job with reasons, which needs CUPS or a network printer, and a rebuild, which waits for DA-5's Settings page; the tests cover both.
