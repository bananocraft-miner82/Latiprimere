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
- **Since built** ([ADR 0074](0074-preview-without-a-ui-framework.md)): the preview of a PDF, an image or text is `Latiprimere.Preview`'s, laid out by the code that prints it, so it is the printout, not close to it. Every page is shown upright on its paper, with the printer's margins turned with it, and drawn in 32-bit whatever the job's colour. The demo's own layout of text and placing of images are gone. An image or text now needs PDFium too, as both are laid out as a PDF; without it, the preview says so.
- **And since** ([ADR 0096](0096-print-dialog-for-avalonia.md), D12): the preview is `PrintPreviewView`, from `Latiprimere.Dialogs.Avalonia`, and **Print with the dialog…** opens that package's print dialog.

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
| Jobs | `SubmitAsync`, `PrintTestPageAsync`, `GetJobAsync`, `GetJobsAsync`, `PrintJobQuery`, `PrintJobInfo`, `IPrintJob` (`GetStatusAsync`, `WatchStatusAsync`, `CancelAsync`, `HoldAsync`, `ReleaseAsync`, `RestartAsync`, `SetPriorityAsync`, `GetFeature<T>()`; [ADR 0077](0077-holding-releasing-and-restarting-jobs.md)), `PrintJobExtensions`, `PrintJobStatus`, `PrintJobState` | Print, Jobs |
| Platform features | `GetFeature<T>()`, `IWindowsPrinter` (`QueueName`, `GetPrintCapabilitiesAsync`, `GetDefaultPrintTicketAsync`) | Capabilities |
| Errors | `PrintException` and its four subclasses | Everywhere, as "Errors" |
| CUPS | `CupsOptions` (every property, its certificate callback included, DA-5), `CupsEncryption` | Settings |
| IPP | `IppNetworkOptions` (every property), `IppRasterFormat` | Settings, Printers |
| Windows | `WindowsOptions` (every property) | Settings |
| AppSocket | `AppSocketOptions` (every property), `AppSocketPrinterSettings` ([ADR 0073](0073-appsocket-print-system.md)) | Settings |
| Rendering | `PdfiumOptions`, `IPdfRasterizer`, `IRasterDocument`, `PdfOpenOptions`, `RasterRenderOptions`, `RasterBand`, `RasterPixelFormat`, `PageSize` | Settings, Print's preview |
| Preview | `PrintPreview` ([ADR 0074](0074-preview-without-a-ui-framework.md)), shown by `PrintPreviewView` | Print's preview |
| Print dialog | `PrintDialog` (`PrintAsync`, `JobName`, `PrinterId`), `PrintPreviewView`, `PrintSource.Create` ([ADR 0096](0096-print-dialog-for-avalonia.md)) | Print |
| Telemetry | `LatiprimereTelemetry.Name`, `AddLatiprimerePrinter` | Diagnostics |

Not covered:
- **`IPrinterCatalog.GetPrintersAsync`:** the listing gives the same printers and the print systems skipped too, so the demo doesn't call it separately (owner, 2026-12-02).
- **The factories' `Create` methods:** the demo registers its print systems through dependency injection, as applications do; the Examples sample shows the factories.
- **The IPP and Windows certificate callbacks** (`IppNetworkOptions.ServerCertificateValidationCallback`, `WindowsOptions.IppServerCertificateValidationCallback`): they are code, not settings, and trusting a fingerprint (above) shows the same thing. CUPS has no list of fingerprints, so the demo trusts a CUPS server's certificate through its own callback (DA-5, decision 1).
- **The rest of `Latiprimere.Preview`:** the demo makes its `PrintPreview` from the rasteriser its print services hand out, which is turned off with PDFium, so it doesn't register `AddLatiprimerePreview`; and `PrintPreviewView` draws the pages, so it doesn't use `PreviewDocument`, `RenderPage` or `PreviewImage`'s PNG. The CLI's `preview` command and the Examples sample show them.
- **A printer's whole queue of jobs,** which the library didn't have when this was decided. Since built ([ADR 0070](0070-a-printers-queue-of-jobs.md)), the Jobs page lists it, and the Jobs row above includes it.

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

**Capabilities.** Read once with `GetCapabilitiesAsync`, in sections that fold, each list that isn't reported saying so: document formats; paper sizes, with each size's dimensions, margins, borderless and the default, and a drawing of the chosen size's printable area (`FindPrintableArea`); custom and roll ranges; "Check a size", which reads a PWG name (`FromPwgName`) or a width and height (`Custom`), and gives the ranges that contain it (`Contains`) and its printable area (`GetPrintableAreaAsync`, the only source on Windows); media types, trays, bins; orientations, duplex, colour and quality, with defaults; copies and page ranges; whether jobs can be held, ordered by priority and printed again ([ADR 0077](0077-holding-releasing-and-restarting-jobs.md)); finishings; vendor options with their key, name, kind, choices or limits, default and whether they take several; every `PrintOptionKinds` flag, ticked where `AppliedOptions` has it. On Windows, through `GetFeature<IWindowsPrinter>()`: the queue name, and the Print Capabilities and default Print Ticket on request, as XML to read and copy.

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

**Options.** Every control starts at the printer's default, so nothing is set, as the catalog compares with `PrintOptions.Default`, until it is changed. Job name (the file's name by default); copies, 1 to `MaxCopies`; collate, enabled with more than one copy; page ranges typed as `1-3, 7`, parsed into `PageRange`s and checked as typed, disabled for raw; paper size from the listed sizes, or Custom, checked against `CustomMediaSizes`; media type, tray and bin; duplex, orientation, colour and quality; scaling, for images only; finishings as checkboxes; borderless, enabled only for a size whose printable area allows it (`PrintableAreas`, else `GetPrintableAreaAsync`); hold until released on the Jobs page, and a priority from 1 to 100, each disabled where the printer says it can't ([ADR 0077](0077-holding-releasing-and-restarting-jobs.md)); vendor options, edited by kind (a list, several where allowed; a number within its limits; text); print to file, a path from a save dialog. A setting the print system doesn't apply (`AppliedOptions`) is disabled, with why.

**Preview.** The chosen paper in the chosen orientation, with its printable area. A PDF's pages rendered by `IPdfRasterizer` in bands at the preview's size, page by page, pages outside the ranges dimmed; monochrome in grey (`Gray8`), black and white only without smoothing (`RasterRenderOptions`); a password-protected PDF opened with its password (`PdfOpenOptions`). Images decoded by Avalonia and placed as the scaling says. Text in a monospaced font at 10 points within half-inch margins. Both are close to the printout, not the same, as Latiprimere's layout is internal, and the preview says so; raw data is shown as text with its control characters escaped.

**Printing.** Print calls `SubmitAsync`; Print test page calls `PrintTestPageAsync` with the same options. Failures are explained by the error presenter, a `NotSupportedException` naming the setting, an `ArgumentException` its field. The last job shows its ID, its status followed with `IPrintJob.WatchStatusAsync` until it ends, pages done and reasons, and Cancel (`CancelAsync`).

**Tests.** The options built from the controls, untouched ones left at their defaults, and settings the print system doesn't apply disabled; page ranges parsed and wrong ones refused; a custom size against the ranges; borderless only where allowed; hold and priority sent, and not where the printer says it can't; each vendor option kind's value; each content kind's factory and encoding, and the file opened and disposed around the submission; the test page with the same options; failures explained; the last job followed and cancelled; PDF pages rendered through a fake rasteriser with the band size, pixel format and options expected; the headless window showing the Print tab.

### DA-4 in detail

Reviewed 2026-12-02 (owner: "Use recommendations except for third - call GetFeature for show", on the four questions below). Done when jobs are followed live, cancelled, looked up by their IDs, and found again after the print systems are rebuilt and after the demo restarts, with every member of the coverage table's Jobs row used, tried by hand on the test queues at hand.

**Decided on review:**
1. **Every unfinished job is followed while the Jobs page is open,** so the list stays current; a finished job isn't followed.
2. **The last 20 jobs are remembered between runs:** their printer and job IDs, what was printed and when, never the documents, in the settings; at start-up they are listed as from an earlier run and looked up again with `GetJobAsync`, which is what that member is for. This widens D9's "the session's jobs".
3. **`IPrintJob.GetFeature<T>()` is called for show:** no print system offers a job feature yet, so the job chosen shows what `GetFeature<IPrintJob>()` gives, the job itself, and says that platform features for jobs would appear there. It stays in the coverage table.
4. **The Print tab keeps its last job,** as DA-3 built it; this page has them all.

**The layout.** Along the top, "Find a job": a printer from the catalog's listing, a job ID, and Find. On the left, the jobs, newest first, each with what was printed, the printer, when, its state and pages printed, and "Clear finished" above them. On the right, the job chosen.

**The list.** Jobs printed from the Print tab (from `ISessionJobs`), jobs found with Find, marked as looked up, and jobs from earlier runs, marked so. Each row follows its job's status; a finished job (printed, cancelled or failed) stays until "Clear finished", which also forgets it between runs.

**The job chosen.** Its ID, printer by name and ID, state, the print system's message, its reasons as keywords, pages printed and when it was read: the message is Latiprimere's own explanation of the most telling reason ([ADR 0043](0043-job-state-reasons.md)), so the demo doesn't word the keywords itself, and a Windows job, which gives no reasons, says so. Every status received, newest first, with what changed. Cancel (`CancelAsync`), saying what came of it: a job the print system no longer knows has most likely finished, in the documentation's words. Read again (`GetStatusAsync`). Hold, Release and Restart, and a priority from 1 to 100 with Set priority (`HoldAsync`, `ReleaseAsync`, `RestartAsync`, `SetPriorityAsync`), each saying what came of it and reading the status again; a restarted job is followed again ([ADR 0077](0077-holding-releasing-and-restarting-jobs.md)). And `GetFeature<IPrintJob>()`, as decided.

**Following.** With `PrintJobExtensions.WatchStatusAsync`, at its default interval of 500 ms, while the page is open; the Print tab's last job uses the `IPrintJob` member with an interval, so both are used.

**Find a job.** `GetPrinterAsync` for the printer chosen, then `GetJobAsync` with the ID. `null` says the print system no longer knows the job: it has most likely finished, and whether it printed can't be told; a Windows queue forgets a job as soon as it has printed, unless it keeps printed documents, as "Latiprimere Retained" does. A printer gone, or a print system failing, is explained by the error presenter.

**After a rebuild, and at start-up.** Each job keeps its printer ID (`IPrintJob.PrinterId`, which `SessionJob` gains) and job ID. When the settings rebuild the print systems, every job's `IPrintJob` belongs to the old ones, so each is shown as "Reconnecting…" and looked up again: `GetPrinterAsync`, then `GetJobAsync`. A job no longer known is shown so, and isn't followed.

**Tests.** Jobs added from the session list followed, finished ones not, and leaving the page stopping all of it; rows and the history following statuses; "Clear finished" removing only finished jobs and forgetting them; Cancel, including one refused, and Read again; Find with a job found, one not known, a printer gone, and no ID; every job found again after a rebuild, or shown as no longer known; jobs saved, at most 20, and looked up at start-up; `GetFeature` shown; the headless window showing the Jobs page.

### DA-5 in detail

Reviewed 2026-12-02 (owner: "Use recommendations", on the five questions below). Done when every option of every print system can be set from the Settings page, saved and applied; a network printer can be added by its URI; and from the prompts, a printer's self-signed certificate can be trusted over IPPS and a password given. Tried by hand on this machine with the virtual printers in Docker (CUPS reached as a server, as it can be from Windows), and with the HP over IPPS, reading only: no sheet goes to the HP without the owner's word.

**Decided on review:**
1. **A CUPS server's self-signed certificate is trusted through the demo's own callback.** `CupsOptions` has no list of fingerprints, only `ServerCertificateValidationCallback`, and a refused CUPS certificate comes back as a plain `PrintException`, without a fingerprint. So the demo sets its own callback, which trusts a certificate whose SHA-256 fingerprint is saved in the CUPS settings, and otherwise records the one it refused, so the prompt can show it and offer to trust it, as for IPP. `CupsOptions.ServerCertificateValidationCallback` moves from "Not covered" into the coverage table; the IPP and Windows callbacks stay out, as their fingerprint lists do the same.
2. **A password from the prompt sets its print system's credentials.** `PrintAuthenticationException` doesn't say which printer refused, and a printer's ID is opaque, so the demo can't read a URI from it. The sign-in prompt sets the credentials of the print system the printer belongs to (`PrinterInfo.PrintSystemName`): the CUPS server's (`CupsOptions.Credentials`), every IPPS printer's (`IppNetworkOptions.Credentials`), or those of Windows' PDF over IPP (`WindowsOptions.IppCredentials`). One printer's own (`PrinterCredentials`, `IppPrinterCredentials`) are set on the Settings page, by URI.
3. **Trusting or signing in rebuilds the print systems, and nothing is sent again by itself.** The options are read when the print systems are built (D9), so the rebuild makes the pages read again, as any rebuild does; a job that failed isn't submitted again: the user presses Print again.
4. **"Add a printer…" is on the Printers page,** as the layout shows: it asks for a URI, adds it to the IPP settings, saves, applies, and chooses the printer. The Settings page lists the URIs added, to remove them, and has discovery on or off with the other IPP settings.
5. **One Apply and Revert for the whole page:** a section for each print system and one for the demo, Apply disabled until something changes; a value the library refuses is shown beside its field, and nothing is saved until every value is accepted.

**The settings.** The saved file gains a section of options for each print system, beside the four switches it has. It stays at version 1, as every addition reads as its default from an older file. Saved: every option below, user names, URIs and fingerprints. Never saved (D5): passwords, which a service of the demo's own holds in memory for the session and hands to the print systems when they are built. A user name without a password this session says so beside it.

**The page.** On the left, the sections: the print systems, CUPS, Windows, network printers (IPP), PDFium, and the demo. On the right, the section chosen:
- **The print systems:** each on or off, with a line on what it is for, and which are skipped on this machine and why, from the last listing.
- **CUPS** (`CupsOptions`, every property): the server (blank for `CUPS_SERVER` or the local scheduler, as documented); the user name sent as `requesting-user-name`; the user name and password to sign in with; encryption (`CupsEncryption`: automatic, always or never); sending a PDF's password over plain IPP; the connection timeout; the certificates trusted (decision 1).
- **Windows** (`WindowsOptions`, every property): any printer name allowed, for print servers not yet connected; printing PDFs over IPP, with each queue's IPP URI by queue name; for that, the certificates trusted, at any address and by printer URI, the user name and password for every printer and by printer URI, sending a PDF's password over plain IPP, and the raster formats in order; the highest render resolution.
- **Network printers** (`IppNetworkOptions`, every property): discovery on or off and how long to listen; the printers added by URI; any printer URI allowed as an ID; the connection, upload stall and busy retry timeouts; the user name sent with jobs; Validate-Job first (`ValidateJobs`); the raster formats in order (`IppRasterFormat`); the highest render resolution; the certificates trusted, at any address and by printer URI; IPPS only (`RequireEncryption`); plain IPP after IPPS; a PDF's password over plain IPP; remembered addresses without a UUID; the user name and password for every printer and by printer URI. The address store (`AddressStorePath`) is the demo's own file in its settings folder, as D9 says: shown with its path, not a setting.
- **PDFium** (`PdfiumOptions`, every property): the largest PDF opened, the memory all open PDFs may hold together, and the longest a band may take to render.
- **The demo:** how often the Status tab reads a printer that can't say when its status changes, as `WatchStatusAsync`'s poll interval.

Each field starts at the library's default and says so, and each section has "Restore defaults". Values are checked by setting them on the library's own options objects, so the limits aren't written twice: a timeout out of range, a URI that isn't an absolute `ipp`, `ipps`, `http` or `https` one, or a fingerprint that isn't 32 bytes of hexadecimal is refused, with the library's message. Apply saves the settings and rebuilds the print systems (`IPrintServices.ApplyAsync`); the Printers page then reads its list again and the Jobs page looks its jobs up again, as they already do.

**Trusting a certificate.** Wherever a page meets `PrintCertificateException`, the error says so and offers "Trust this certificate…". That opens a prompt with the printer's address (`PrinterUri`) and the certificate's fingerprint (`CertificateFingerprint`), to compare with the printer's own web page or control panel, and three choices: "Trust at this address" (`PrinterCertificateFingerprints`, or on Windows `IppPrinterCertificateFingerprints`), the default; "Trust at any address" (`TrustedCertificateFingerprints`, `IppTrustedCertificateFingerprints`), for printers of one model that share a certificate; or Cancel. The fingerprint is saved and applied. Without a fingerprint or an address, the prompt explains why it can't offer to trust the certificate. For CUPS, see decision 1.

**Signing in.** Wherever a page meets `PrintAuthenticationException`, the error offers "Sign in…". That opens a prompt for a user name and password, which says which credentials they set (decision 2), that the password is kept until the demo closes and never saved, and that over IPP it is sent only over IPPS, as the library does. The user name is saved; the credentials are applied (decision 3).

**The prompts** are panels over the main window, not windows of their own, so the headless tests can answer them. The error presenter gains the two actions, and the pages that show errors offer them without knowing what they do.

**Tests.** Every option saved, read back, and reaching its options object in the print systems built; a password never written to the settings file; a refused value shown and nothing saved; Revert and Restore defaults; adding a printer by URI, and a wrong URI refused; trusting a certificate at an address and at any address, for IPP and for Windows, and for CUPS through the callback; signing in for each print system; a rebuild after each; the headless window showing the Settings page and each prompt.

### DA-6 in detail

Reviewed 2026-12-03 (owner: "Use recommendations", on the five questions below). Done when logs, spans, metrics and health show for jobs printed to Microsoft Print to PDF, the "Latiprimere Raw" test queue, and ippeveprinter in Docker, which shows what only IPP adds: the format a document was sent in, busy retries and IPP's own logs. No sheet goes to the HP; its health check, which only reads its status, may be run.

**What the library gives** ([ADR 0065](0065-tracing-and-metrics.md)):
- **Spans** for five operations: listing printers (`latiprimere.catalog.list`), finding one (`latiprimere.catalog.get_printer`), reading capabilities or a printable area (`latiprimere.printer.get_capabilities`), submitting a job or test page (`latiprimere.job.submit`) and cancelling one (`latiprimere.job.cancel`). Reading a status, details, identifying and `GetJobAsync` have none, so the Status tab's and the Jobs page's watches show only in the logs. The page says which operations are traced.
- **Four instruments:** `latiprimere.job.submit.duration`, whose count is the jobs submitted and, with `error.type`, those that failed; `latiprimere.job.finished`, counted when the application reads a final status, as the Jobs page does; `latiprimere.catalog.print_system.skipped`; and `latiprimere.ipp.busy_retries`.
- **40 log messages,** 12 at Debug, 14 at Information and 14 at Warning. The demo's host is built empty, with no log provider, so until now they went nowhere; and the default lowest level, Information, would drop the Debug ones.
- **`AddLatiprimerePrinter`** registers a check for one printer ID, fixed when the services are built, while the demo's chosen printer changes as it runs.

**Decided on review:**
1. **Collected from start-up, always,** the last 1,000 log entries and 500 spans, the oldest dropped and counted, so the start-up logs saying which print systems are available or skipped are there, and a job printed before the page opens shows on it. The instruments are listened to from start-up too.
2. **Debug and up for categories starting `Latiprimere`,** the library's and the demo's own, and Warning and up for the rest, such as .NET's hosting. The page filters by the lowest level and by category, and starts by showing everything collected.
3. **The health check runs for a printer picked on the page,** starting at the one chosen on the Printers page. Each Check builds a throwaway container: the current catalog, the demo's logging, and `AddHealthChecks().AddLatiprimerePrinter(id, timeout: 10 s)`, run through `HealthCheckService`, as DA-5's check runs the configure code on throwaway service collections. The catalog stays the print services' own and isn't disposed with the container.
4. **Metrics as a table:** a row for each instrument and set of tags, counters as their totals, the submit duration as its count, latest, average and longest. Clear resets it.
5. **A text filter on each tab,** matching any value, so a job's or printer's ID narrows the list. No link from the Jobs page.

**The page.** Four tabs: Logs, Traces, Metrics and Health. Each tab has its filter, Clear (but Health), Copy for the entry chosen and "Copy all shown", as text to paste into an issue. Dropped entries are counted above the list.

**Logs.** An `ILoggerProvider` of the demo's own, registered in the demo's host, which the print services' container already logs through. Each entry: time, level, category, message, and an exception's type and message where there is one. Newest first.

**Traces.** An `ActivityListener` on `LatiprimereTelemetry.Name`, recording every span, shown as each ends: newest first, with its name, duration, status, print system and printer. The span chosen shows every tag, such as the job's ID and the document's format, the format it was sent in over IPP, a caller's cancellation, and its events: an exception by its type, a print system skipped, a busy retry and its delay.

**Metrics.** A `MeterListener` on the instruments of `LatiprimereTelemetry.Name`, as decision 4, each with its unit and the library's description.

**Health.** The printer picker from the last listing, and Check. The result: healthy, degraded or unhealthy, its description, how long it took, and its data: state, message, reasons, whether it takes jobs, and supplies; an exception's type and message where the printer couldn't be found or read.

**Threads.** Spans, measurements and log entries arrive on whatever thread made them; they are put in the lists on the UI thread, a batch at a time, so a burst of polling doesn't flood the dispatcher.

**Never shown:** a password. Latiprimere never records one, and the demo's own logs don't either; a test signs in and looks for the password in all that was collected.

**Tests.** Log entries collected from start-up, capped with the dropped counted, and filtered by level, category and text; spans with their tags and events, a failure, a caller's cancellation and a print system skipped, emitted in the tests through an `ActivitySource` and `Meter` named as the library's, with its span, instrument and tag names; metric totals and the submit duration's figures, and Clear; the health check healthy, degraded and unhealthy with the printer's data, against fake printers; no password in anything collected; the headless window showing the page.

### DA-7 in detail

Reviewed 2026-12-03 (owner: "Use recommendations", on the six questions below). Done when CI builds the demo for all six targets as workflow artifacts, each started by itself on its own runner, and the README, the changelog, this ADR, plan.md and progress.md say so.

**Found before the review:**
- **Native AOT holds up on `win-x64`:** published with no trimming or AOT warning in 1 minute 41 seconds, a 44 MB executable beside Skia, HarfBuzz, ANGLE (`av_libglesv2.dll`) and PDFium, about 71 MB in all without the PDBs and XML documentation the publish also writes. Started natively, it listed the printers and read a queue's capabilities, the settings and a health check, degraded for the paused test queue.
- **PDFium, Skia and HarfBuzz have native libraries for all six targets.**
- **Publishing needs `--framework net10.0`,** as the demo's one target framework is set in `TargetFrameworks`, over the repository's two.
- **Native AOT builds for the operating system it runs on only,** so each operating system builds its own targets; another architecture is possible on macOS with Xcode, and on Windows and Linux needs more setup.
- **`actions/upload-artifact` drops file permissions,** so an executable put in an artifact as it is loses its executable bit on Linux and macOS.
- **The repository is public,** so GitHub's arm64 runners, `ubuntu-24.04-arm` and `windows-11-arm`, are free.
- **The question about ready-built copies on the owner's private list is still open:** their licence, the notices, and whether they are a product of their own under the Cyber Resilience Act. ANGLE (BSD-3-Clause) was added to it. So the builds stay CI artifacts, as "Settled on review" has it.

**Decided on review:**
1. **Native AOT for all six targets,** each publish failing on any trimming or AOT warning, as `tools/aot-check/check-aot.sh` does for the CLI. A target that can't be built that way falls back to a trimmed, self-contained build, and the reason is written here.
2. **A workflow of its own, `demo.yml`,** run on each push to `main` and by hand, with each target built on its own runner: `windows-latest` (`win-x64`), `windows-11-arm` (`win-arm64`), `ubuntu-latest` (`linux-x64`), `ubuntu-24.04-arm` (`linux-arm64`), and `macos-latest` for both `osx-arm64` and `osx-x64`. The artifacts are kept 7 days, as the packages are. In pull requests, each of `build.yml`'s three jobs also publishes the demo for its own runner with Native AOT and starts it (decision 5), so a change that breaks the demo natively is seen before it is merged; about two minutes more each.
3. **A download for each platform as it is used there:**
   - **Windows:** a zip of the executable and its native libraries.
   - **Linux:** a `.tar.gz`, which keeps the executable bit, rather than D7's zip.
   - **macOS:** `Latiprimere Demo.app`, a bundle with its `Info.plist` and an icon made from the demo's own, signed ad hoc and zipped with `ditto`, not notarised. An arm64 Mac runs no code without a signature; an ad hoc one has no identity behind it, so D7's "no signing" holds. Gatekeeper still stops it on first opening, which the README explains.
4. **Each download carries its licences:** Latiprimere's `LICENSE`, a `THIRD-PARTY-NOTICES.txt` with the licence of each component bundled (the .NET runtime, Avalonia, SkiaSharp, HarfBuzzSharp, ANGLE on Windows, PDFium, CommunityToolkit.Mvvm and Microsoft.Extensions), and a short `README.txt`. That is the draft the private question is answered against; attaching builds to releases still waits for its answer.
5. **A start-up check:** a switch, `--startup-check`, that starts the demo with its settings in a temporary folder, opens each page in turn, waits for each to finish opening, and exits with 0, or with 1 and the error on standard error if anything throws or a page fails to open. CI runs it on each target's own runner, under `xvfb-run` on Linux, and `osx-x64` under Rosetta where the runner has it, saying so where it doesn't.
6. **Docs:** the demo's README says where the builds are (an Actions run's artifacts, which need a GitHub sign-in), how to start each one (SmartScreen's "More info" on Windows, "Open Anyway" on macOS, the libraries Linux needs) and how to publish one locally; CONTRIBUTING says how to publish locally too; a line in the root README and one in the changelog. No page on the website until the builds are attached to releases, as one now would send readers to a sign-in.

**Publishing.** Set in the demo's project, so a local `dotnet publish -f net10.0 -r <rid>` gives what CI does: Native AOT, and no PDBs or XML documentation in the output. Each download is named `Latiprimere.Demo-<version>-<rid>`, with the version the status bar shows. The workflow sets `AVALONIA_TELEMETRY_OPTOUT`, as `build.yml` does, and pins each action by its commit, as the other workflows do.

**The notices.** `THIRD-PARTY-NOTICES.txt` is kept in the demo's folder, each component with its full licence text, and CI checks that every native library in each publish's output is named in it, so a library Avalonia or PDFium adds later can't ship unnamed.

**The start-up check.** Not a test of what the pages show, which the tests cover, but of what only the native build can get wrong: a native library that doesn't load on a target, or code the trimmer removed that something still reaches. A print system that isn't there, such as CUPS on a Windows runner, is skipped as it would be for a user, and isn't a failure.

**Tests.** The start-up check's sequence in the headless window: every page opened and the exit code 0, and 1 when a page fails to open.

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

**DA-5, Settings, trusting a certificate, signing in** (owner: "Build DA-5", 2026-12-02). Built on `feature/DA-5-settings-page`:
- **The sections are stacked on one scrolling page,** not chosen from a list on the left as the layout above has it: with one Apply for the whole page (decision 5), refusals in several sections are seen together, each beside its field.
- **The library's options objects aren't services:** each `AddLatiprimere…(configure)` builds its own options and checks them. So the demo's check (`SettingsChanges.Check`) runs the same configure code the print systems are built with, on throwaway service collections, and the tests call it on fresh options objects. Nothing is saved until all four print systems and the demo's own settings pass.
- **The page first skipped the library's check when its own reading had refused something,** so a second refusal showed only after the first was fixed; both checks now run, and every refusal is shown at once.
- **What the library's rules mean on the page:** an empty field for a timeout that may have no limit reads as `Timeout.InfiniteTimeSpan`; a busy retry of zero sends each job once; and IPPS only (`RequireEncryption`) refuses a plain `ipp://` printer added by URI, beside that URI.
- **The fingerprint was given twice** when a certificate was refused: the library's message already names it, and the demo added it again. It is now added only when the message doesn't give it.
- **The Settings page couldn't say which print systems were skipped after Apply:** it showed the last listing, which a rebuild clears, and only the Printers page lists printers, when it opens. The page now lists printers once after applying, so turning on CUPS's encryption shows CUPS skipped, with "Trust this certificate…", on the page where it was turned on.
- **Tried by hand** against the virtual printers in Docker, through UI Automation and window captures:
  - **CUPS with encryption always:** CUPS was skipped with "Trust this certificate…". The prompt showed the fingerprint the container's own certificate has (read with `openssl` inside it), and once it was trusted the queues were listed over TLS.
  - **The Secure queue:** printing the ZPL label gave "The printer wants a user name and password" with "Sign in…". After signing in as `latiprimere` from the prompt, only the user name was in the settings file, and the label reached the queue's output byte for byte.
  - **Adding ippeveprinter:** added by `ipp://localhost:8631/ipp/print` with "Add a printer…", it was saved, listed and chosen. The list names it by its host, "localhost", while its Overview reads "Virtual IPP Printer".
  - **Refusals:** an empty URI was refused inside the prompt. A poll interval out of range was refused beside its field, with Apply and Revert enabled. A URI removed on the Settings page was saved once applied.
- **The HP over IPPS, reading only:**
  - The HP speaks IPPS on port 443; its port 631 is plain IPP only. `ipps://192.168.178.222/ipp/print`, which means port 631, waited out the connection timeout, since the port answers but never starts TLS.
  - At `ipps://192.168.178.222:443/ipp/print`, its self-signed certificate (CN=HPA495A2, TLS 1.2) was refused. The fingerprint was the one read from the HP separately, and the HP was trusted at that address.
  - Its Overview, firmware and Capabilities were then read over IPPS. No sheet went to the HP.
- **DA-4's test of following jobs until the page closes failed once in nine runs:** it checked that the entries had let go of their jobs as soon as the fake's watch ended, a moment before they do. It now waits for that.
- **Not tried by hand:** Windows' PDF over IPP with its fingerprints and credentials, a printer's own credentials by URI, a rebuild while the Jobs page follows a job, and the IPP and Windows sign-in prompts against a printer that asks for a password; the tests cover each.

**DA-6, the Diagnostics page** (owner: "Build DA-6", 2026-12-03). Built on `feature/da-6-diagnostics`:
- **The placeholder page is gone:** Diagnostics was the last page using it, so `PlaceholderPageView` and its "not built yet" string were removed.
- **Metrics are a list, not a grid:** each row gives the instrument's name and unit, its description, its tags and its figures on lines of their own, as a table's columns left the tags too narrow to read. A row can be chosen and copied like a log entry or a span.
- **Health has no filter,** as the page above gives every tab one: it shows one result, for the printer picked. Copy copies that result.
- **A result stayed when another printer was picked,** so the tab showed the last printer's result under the new one's name, until Check was pressed. Found by hand when the picker followed the Printers page to another printer; the result is now cleared when another printer is picked, and a check that ends after the pick isn't shown. A test picks a second printer.
- **The Health tab's listing is traced too:** reading its printers lists them, so a `latiprimere.catalog.list` span shows each time the print systems are rebuilt, beside the Printers page's own.
- **An instrument shows once the library has created it:** `latiprimere.catalog.print_system.skipped` is listed from start-up with "Nothing measured yet", as on Windows no print system was skipped; `latiprimere.ipp.busy_retries` belongs to the IPP print system's telemetry and wasn't listed, as ippeveprinter never answered busy.
- **Spans carry what earlier packages added:** a Windows job's submit shows DA-4's `latiprimere.windows.route`, `driver` for each queue printed to here.
- **A submit to Microsoft Print to PDF lasts while its save dialog is open:** 11.8 s by hand, as the driver asks where to save before the job is in the queue.
- **The chosen tab isn't kept between visits,** as on the Printers page: each page's view is made again when it is opened, and opens at its first tab.
- **Tried by hand** on this machine and the virtual printers in Docker, through window captures:
  - **"Latiprimere Raw":** the ZPL label as job 35. Its submit span's tags gave the print system, printer, format `raw`, route and the job's ID; the submit duration and `latiprimere.job.finished` (Total 1) were measured; the health check said healthy, idle and taking jobs.
  - **ippeveprinter:** typed text as job 1. IPP's Debug log said the text was laid out and sent as a PDF, and the submit span gave `latiprimere.document.format` `text` and `latiprimere.document.format_sent` `application/pdf`. Its health check gave its state message and both toners' levels.
  - **Microsoft Print to PDF:** typed text as job 36, saved through Windows' dialog; its submit span as above.
  - **A failure:** typed text to "Latiprimere Paused", refused as DA-3 found, gave a failed span with `error.type` `System.NotSupportedException` and its exception event. No log entry was written for it, as the library throws it to the caller.
  - **The page itself:** the start-up logs, the text filter narrowing the logs to the IPP printer's entry, Clear emptying the spans, and the tab's intro and counts.
  - No sheet went to the HP, and its health check wasn't run.
- **Not tried by hand:** a cancellation, which the paused queue's refusal of text kept from being printed, a busy retry, a caller's cancellation, a print system skipped and the Copy buttons; the tests cover each.

**DA-7, publishing, Native AOT, docs** (owner: "Build DA-7", 2026-12-03). Built on `feature/da-7-publishing-native-aot-docs`:
- **Native AOT is set in the demo's project,** so its build analyses the code for trimming and AOT as it compiles, and a plain `dotnet publish -f net10.0 -r <rid>` gives what CI packs. The whole solution still builds with no warnings, and the tests run as before.
- **A publish carried about 260 MB it doesn't need:** the projects' PDBs and XML documentation, the native PDBs of Skia and HarfBuzz (about 105 MB), and the executable's own 168 MB of symbols. `CopyOutputSymbolsToPublishDirectory` and a target that drops `.pdb`, `.xml` and `.dbg` files leave a `win-x64` build of the executable, four native libraries and three text files: 68 MB, and a 27.8 MB zip.
- **The start-up check couldn't clear the selected page:** with the window shown, its tabs choose the first page again as soon as none is selected, so the Printers page opened a second time. The check closes the last page instead.
- **The Diagnostics page never finishes opening,** as it reads what was collected until it closes, so the check waits its 15 seconds for it; the whole check takes about 20 seconds natively. The tests give each page a second.
- **The script's time limit held its output open:** the watchdog's `sleep` kept the pipe the script's output went to, so a run that passed in 30 seconds ended after five minutes. The watchdog's output now goes nowhere. macOS has no `timeout` command, so the limit is kept by hand.
- **Signing the macOS bundle doesn't sign the libraries loose in it,** so each `.dylib` is signed ad hoc first, then the bundle.
- **Windows zips are made with Windows' own `tar.exe`,** which every Windows machine has; Git Bash has no `zip`.
- **GitHub zips each artifact again,** so a download is a zip holding the build's archive, which keeps the macOS bundle's signature and the Linux executable bit. The README says so.
- **The notices:** SkiaSharp and HarfBuzzSharp share one notices file, and so do the .NET runtime, Microsoft.Extensions and System.Diagnostics.EventLog; each is appended once, as shipped, after the list of components and the MIT licence. Two found for the private question about ready-built copies:
  - **The Inter typeface,** which `Avalonia.Fonts.Inter` embeds, is under the SIL Open Font License 1.1, though the package says MIT. The notices name it and link to its licence.
  - **The PDFium packages carry no licence file,** so the notices link to the pdfium-binaries release that holds PDFium's and its libraries' licences.
- **The notices check works:** taking `pdfium.dll` out of the notices failed the script, naming it.
- **`demo.yml` also runs on a pull request that changes how the demo is published,** this one included, so all six targets are tried before it is merged, not only after.
- **Checked here,** on Windows: the `win-x64` build published, packed and started by the script with its start-up check, every page opening; and earlier, by hand, its printers, capabilities, settings and a health check. The tests: 328 in the demo's tests, 4 more than DA-6, passing three runs in a row in Debug and Release.
- **Not tried here:** `win-arm64`, both Linux builds and both macOS builds, which only CI can build, as this machine has no .NET SDK image for Docker and there is no Mac: the bundle's icon, signature and first opening, the libraries Linux needs, and ShellCheck on the script. The first run of `demo.yml`, on this branch's pull request, is their first try.
