# Changelog

What changed in each release of Latiprimere, newest first. All the packages share one version number, so each entry covers all of them. The website shows this file at https://latiprimere.com/changelog/.

Each release is a heading in the form `## <version> - <yyyy-mm-dd>`, with `###` sections such as Added, Changed, Fixed, Removed and Known limitations. Work not yet released goes under `## Unreleased`, which the website doesn't show.

## Unreleased

### Added

- **Third-party notices in every package:** `THIRD-PARTY-NOTICES.txt` names each package Latiprimere depends on, with its licence and copyright: the Microsoft.Extensions packages, SharpIppNext, Tmds.MDns, and PDFium. PDFium's packages carry no licence text, so the file gives the texts PDFium's release ships with: PDFium's own, and those of the libraries built into it, such as FreeType, libjpeg-turbo, libpng and zlib. The demo app's notices now include the same texts.
- **Traces and metrics, for OpenTelemetry:** every package emits under one name, `LatiprimereTelemetry.Name` (`Latiprimere`), through `System.Diagnostics`. Spans for listing printers, finding one, reading capabilities, submitting a job and cancelling one, with the print system, printer, job, format and kind of failure, and the busy retries, the format sent and the Windows route as attributes and events. Metrics: `latiprimere.job.submit.duration`, `latiprimere.job.finished`, `latiprimere.catalog.print_system.skipped` and `latiprimere.ipp.busy_retries`. A document, a job's name, passwords and credentials are never recorded, and nothing is emitted until something listens. A new guide, [Tracing, metrics and health checks](https://latiprimere.com/docs/guides/tracing-metrics-and-health-checks/), lists them all ([ADR 0065](docs/decisions/0065-tracing-and-metrics.md)).
- **A new package, `Latiprimere.HealthChecks`:** `AddHealthChecks().AddLatiprimerePrinter(printerId)` reports a printer healthy when it is idle or printing and takes jobs, degraded when it answers but is stopped, refuses jobs or doesn't say its state, and unhealthy when it can't be found or read.
- **Common paper sizes built in:** `MediaSize.A3`, `A4`, `A5`, `A6`, `Letter`, `Legal`, `Tabloid`, `Executive`, `EnvelopeDL`, `EnvelopeC5`, `Envelope10`, `Photo4x6` and `Photo5x7`, so choosing paper needs no capabilities read. Printers are given a size by its PWG name, so a built-in size is chosen whatever the driver calls it ([ADR 0064](docs/decisions/0064-common-paper-sizes-and-skipped-print-systems.md)).
- **`MediaSize.FromPwgName(name)`** reads any size from its PWG self-describing name, such as `jis_b5_182x257mm` or `custom_102x152mm_102x152mm`, and returns `null` for a name that isn't one size.
- **`IPrinterCatalog.GetPrinterListingAsync()`** returns the printers with the print systems it skipped, as `PrinterListing` and `SkippedPrintSystem`, each with the print system's name and the `PrintException` that says why, so an application can show why printers are missing. Unlike `GetPrintersAsync`, it doesn't throw when every print system fails. It has a default implementation, which calls `GetPrintersAsync`, so catalogs of your own keep compiling.
- **The CLI sample's `list`** says which print systems were skipped, and why.
- **A printer's supplies in its status:** `PrinterStatus.Supplies` lists its toner, ink and waste tanks as `PrinterSupply`, each with its name, its type as an IPP keyword such as `toner` or `ink-cartridge`, its level in percent, whether it is a receptacle that fills as the printer works, and its colours. Network printers give them from `printer-supply`, or CUPS's `marker-*` attributes, in the same request as the rest of the status; CUPS queues from `marker-*`; Windows queues from their printer over IPP, with `PrintPdfOverIpp` on, or from their driver through bidirectional communication, which WSD queues answer, at most once a minute ([ADR 0066](docs/decisions/0066-supplies-and-alerts.md)).
- **Following a printer reports a change in its supplies,** such as a level falling, as well as in its state.
- **The health check puts a printer's supplies in its data,** under `supplies`, without changing its result.
- **The CLI sample's `status`** shows a printer's state, reasons and supplies, and the Examples sample's `supplies` reports them as the guide shows.
- **Reverse orientations:** `PageOrientation.ReverseLandscape`, the page turned a quarter clockwise, and `PageOrientation.ReversePortrait`, upside down. Network printers and CUPS are sent `orientation-requested` 5 and 6. Where Latiprimere lays the pages out, for images, text, PDFs rendered as raster and everything on the Windows spooler, it turns them itself, so every printer and driver can; Windows printers list them beside portrait and landscape.
- **`ColorMode.Auto`:** each page in colour or grey as its content needs. Sent as IPP's `auto` where the printer lists it; PDFs rendered as raster are rendered in colour for the printer to decide; on Windows, Latiprimere checks each page for colour and sets the driver to colour or monochrome for it.
- **`ColorMode.BiLevel`:** black and white only, with no grey, for labels, receipts and barcodes. Sent as IPP's `bi-level`, or `process-bi-level`, or `monochrome` to a printer that lists neither; where Latiprimere renders the pages, they are rendered without smoothing and each pixel made black or white at half grey, not dithered. Windows printers list it wherever they list monochrome.
- **The CLI sample's `print`** takes `--color auto` and `--color bw`, and `--orientation portrait|landscape|reverse-landscape|reverse-portrait`.
- **Which print system a printer belongs to:** `PrinterInfo.PrintSystemName`, such as `CUPS`, `Windows` or `IPP`, set by the catalog on every printer it gives, in listings and on the printers it looks up, so printers can be grouped by where they come from without reading their IDs. It is the name a skipped print system has in `SkippedPrintSystem.PrintSystemName`, so the printers it leaves out can be told. `null` for a printer that didn't come from the catalog.
- **The CLI sample's `list`** names each printer's print system.
- **A demo app, `samples/Latiprimere.Demo`:** every feature of Latiprimere in one desktop app, on Windows, Linux and macOS, built with Avalonia. Its pages find and list printers with their details, status and capabilities, print documents, images, text and raw data with every option and a preview, follow and cancel jobs, set every option of every print system, and show Latiprimere's logs, traces, metrics and health checks. Ready-built copies for Windows, Linux and macOS, on x64 and arm64, published with Native AOT, are kept for a few days as artifacts of each build of `main`; they aren't attached to releases ([ADR 0068](docs/decisions/0068-demo-app.md)).
- **A printer's queue of jobs:** `IPrinter.GetJobsAsync(query)` lists the jobs a printer holds, whoever printed them, as `PrintJobInfo`: each job's ID, name, owner, when it was submitted and its status, the jobs waiting or printing first, in print order. `PrintJobQuery` adds the finished jobs the print system remembers (`IncludeFinished`), newest first, keeps only the user's own (`OnlyOwnJobs`) and sets how many (`Limit`, 100 by default, up to 1,000). CUPS and network printers answer it through IPP's Get-Jobs and Windows through the spooler, with the jobs sent to a queue's printer over IPP too when `PrintPdfOverIpp` is on. Where CUPS keeps other users' job names and owners private, they are `null`. It has a default implementation that throws `NotSupportedException`, so `IPrinter` classes of your own keep compiling. The catalog traces it as `latiprimere.printer.get_jobs` ([ADR 0070](docs/decisions/0070-a-printers-queue-of-jobs.md)).
- **The CLI sample's `jobs <printer-id> [--all] [--mine]`** lists a printer's queue, and the demo's Jobs page lists it under Find a job, each job openable to follow or cancel.
- **Vector drawing on Windows:** `WindowsOptions.PdfRendering = WindowsPdfRendering.Vector` has PDFs, images and text drawn through the driver as text, shapes and images rather than as pictures of the pages. Jobs are drawn faster and with about a quarter of the memory, and pages of shapes, labels and line art make much smaller jobs. Text is drawn as outlines, so a PDF saved through Microsoft Print to PDF still has no text to select, and text-heavy jobs are larger; how a page looks is up to the driver. A page can't be stopped part way, so it's for PDFs from sources you trust. `Raster` stays the default, and is better for label printers. It needs a rasteriser whose documents implement the new `IPdfPageDrawer`, as `Latiprimere.Rendering.Pdfium`'s do; with another, pages are drawn as pictures and a warning is logged ([ADR 0071](docs/decisions/0071-vector-pdf-printing-on-windows.md)).
- **The demo's Settings page** has the Windows drawing option.
- **A new package, `Latiprimere.Documents.Commands`, for labels and receipts:** `ZplLabel` builds a label in ZPL for Zebra printers, with text in the printer's fonts, wrapped text blocks, boxes, lines, circles, Code 128, Code 39, EAN-13, EAN-8, UPC-A and Interleaved 2 of 5 barcodes, QR codes, Data Matrix, PDF417 and images; `EscPosReceipt` builds a receipt in ESC/POS, with bold, underlined, inverse and enlarged text, two fonts, alignment, columns, the same linear barcodes, QR codes, PDF417, images, feeding, cutting and the cash drawer. Each ends as `ToPrintContent()`, raw data in a seekable stream, or `ToArray()`. Positions are in dots, with `Dots(millimetres)` to convert. Mistakes are refused when the method is called, with an `ArgumentException`: barcode data a symbology can't encode or with a wrong check digit, data too long for a QR code, a character the encoding or code page lacks, a control character, a field off the label, and columns wider than the line. ZPL's `^` and `~` in text are escaped, text goes as UTF-8 by default, and receipts are encoded in the code page chosen, such as 858 for `€`. `MonochromeImage` makes black and white images from PNGs, grey pixels or packed rows, scaled, thresholded or dithered, following a PNG's EXIF orientation. Not yet tried on a Zebra or receipt printer: the output follows Zebra's and Epson's manuals ([ADR 0072](docs/decisions/0072-zpl-and-esc-pos-builders.md)).
- **The labels and receipts guide** shows the builders first, and keeps the hand-written ZPL and ESC/POS under "Without the builders". The Examples sample prints a built label, a built receipt and a receipt with a logo, and the demo's raw samples are built with the package.
- **A new package, `Latiprimere.AppSocket`, for printers on port 9100:** `AddLatiprimereAppSocket(options => options.Printers.Add(new AppSocketPrinterSettings { Address = new Uri("socket://192.168.1.30") }))` sends raw data, such as ZPL or ESC/POS, straight to label, receipt and office printers over a TCP connection, with no driver and no Windows or CUPS queue set up. Printers are listed by address, with an ID such as `socket://192.168.1.30:9100`; an ID with any other address finds no printer unless `AllowAnyPrinterAddress` is on. One job at a time goes to each printer; a printer that refuses the connection, as one busy with another computer's job does, is tried again for `BusyRetryDuration`, two minutes by default, and only before any data is sent, so a job is never printed twice. A job is `Completed` once sent, as the printer says nothing about it, and the last 100 finished are kept in memory for `GetJobsAsync`. `GetStatusAsync` connects and closes again, waiting its turn behind jobs, to say `Idle`, `Unknown` if the printer refuses the connection, as one busy with another computer does, or throw if it can't be reached; `CheckConnectionForStatus = false` gives `Unknown` without connecting. Content other than raw data is refused with `NotSupportedException`, and `PrintOptions` other than `JobName` have no effect. A new guide, [Printers on port 9100](https://latiprimere.com/docs/guides/printers-on-port-9100/), covers when to use it rather than a queue ([ADR 0073](docs/decisions/0073-appsocket-print-system.md)).
- **The CLI sample** lists printers on port 9100 named in `LATIPRIMERE_SOCKET_PRINTERS`, comma-separated `socket://` addresses, and prints raw data to them; the Examples sample's `socket-label` sends a label to one, and the demo's Settings page adds them by address, with every AppSocket option.
- **A new package, `Latiprimere.Preview`, for print previews without a UI framework:** `PrintPreview.OpenAsync(content, printer, options, cancellationToken)` lays a PDF, an image or text out as Latiprimere would print it, with the code that prints it, on the job's paper or the printer's default, in the printer's margins, and gives a `PreviewDocument`. Each page is shown upright on its paper, in colour, grey or black and white as the job prints, with `IsPrinted` saying which pages the page ranges include and `GetPrinterMargins` where the printer can't print. `RenderPage(pageIndex, width)` gives a whole page as a `PreviewImage`, up to 64 MiB of pixels, which `WritePng` and `ToPng()` save as PNG; as an `IRasterDocument`, it also renders any part of a page a band at a time, for a desktop control's bitmap. A second overload takes `PrinterCapabilities`, or none, to preview before a printer is chosen. Where Latiprimere renders a job for a network printer, the preview at the printer's resolution is the raster it receives, pixel for pixel. It needs a PDF renderer, `Latiprimere.Rendering.Pdfium`, even for images and text; raw data isn't previewed. `AddLatiprimerePreview()` registers it, and opening a preview is traced as `latiprimere.preview.open`. A new guide, [Previewing a print](https://latiprimere.com/docs/guides/previewing-a-print/), shows a web endpoint returning PNGs and a desktop control drawing bands ([ADR 0074](docs/decisions/0074-preview-without-a-ui-framework.md)).
- **The CLI sample's `preview <printer-id> <file> <folder>`** writes each page a job would print as a PNG, with `print`'s options; the Examples sample previews a PDF, text and a web endpoint as the guide shows; and the demo's Print tab previews with the package, so a PDF, an image or text is shown as it prints rather than close to it. The demo's preview of an image or text now needs PDFium, as a PDF's did.
- **Holding, releasing, restarting and reordering jobs:** `PrintOptions.Hold` submits a job held until `IPrintJob.ReleaseAsync` is called, and `PrintOptions.Priority`, from 1 to 100, sets where it stands in the queue. A job submitted, or found again with `GetJobAsync`, can be held with `HoldAsync` (on CUPS and network printers, until it starts printing), released, printed again from the start with `RestartAsync`, and given a new priority with `SetPriorityAsync`; each returns `false` when the job's state doesn't allow it. `PrinterCapabilities.SupportsHoldingJobs`, `SupportsJobPriority` and `SupportsRestartingJobs` say beforehand what a printer can do (a network printer orders jobs only when it has more than one priority level), and `PrintJobInfo.Priority` gives each listed job's priority. CUPS and network printers use IPP's Hold-Job, Release-Job, Restart-Job and Set-Job-Attributes, with `job-hold-until=indefinite` and `job-priority`, and a printer that can't release a held job is refused it rather than printing it at once; Windows pauses the job before its first byte is written, and sets its priority, on the spooler's 1 to 99. On Windows, `Hold` with `OutputFile`, or on a queue set to print directly to the printer, is refused, as the spooler would keep submitting waiting until the job was released. Port 9100 printers can do none of it. The new `IPrintJob` members have default implementations that throw `NotSupportedException`, and `IPrinter.AppliedOptions`'s default doesn't list the new `PrintOptionKinds.Hold` and `Priority`, so classes of your own keep compiling. The catalog traces them as `latiprimere.job.hold`, `latiprimere.job.release`, `latiprimere.job.restart` and `latiprimere.job.set_priority` ([ADR 0077](docs/decisions/0077-holding-releasing-and-restarting-jobs.md)).
- **The CLI sample's `hold`, `release`, `restart` and `priority`** act on a job, exiting with 3 when its state left nothing to change, `print` takes `--hold` and `--priority`, and `jobs` shows each job's priority. The Examples sample's `held` prints a job held, then releases it, and the demo holds, releases, restarts and reorders jobs on its Jobs page and sets both options on its Print tab.
- **A guide and sample for printing later, on a schedule:** [Printing later, on a schedule](https://latiprimere.com/docs/guides/scheduled-printing/) and `samples/Latiprimere.ScheduledPrinting` print a PDF at a given time from a background service, either sending it when it's due or sending it held and releasing it then, with Hangfire scheduling the work and Serilog writing the log, as examples only. Latiprimere itself doesn't depend on either.

### Changed

- **`ipp:job-priority` is no longer listed among a network printer's or CUPS queue's vendor options,** as `PrintOptions.Priority` covers it, and it's refused as a vendor option alongside `Priority`. `ipp:job-hold-until` stays listed, for its times of day, and is refused alongside `Hold`; like `Hold`, it's refused before anything is sent where the printer doesn't list its value, or where it's `indefinite` and the printer can't release the job, and a Windows queue sending a PDF over IPP refuses such a job rather than printing it at once itself ([ADR 0077](docs/decisions/0077-holding-releasing-and-restarting-jobs.md)).
- **The samples are under the MIT No Attribution licence:** the examples, the CLI sample, the demo app and their tests, in `samples/`, and the code in the website's guides, can be copied into any application without conditions ([samples/LICENSE](samples/LICENSE)). Latiprimere's packages stay under Latiprimere's licence, and the demo's logo isn't covered. The demo's ready-built copies carry the demo's licence as `LICENSE-DEMO.txt`.
- **A printer whose default colour mode is IPP's `auto`, as the HP ENVY 5640's is, reports `ColorMode.Auto` as `DefaultColorMode`,** where it reported `null`, and lists `Auto` in `ColorModes`. One whose default is `bi-level` reports `BiLevel` where it reported `Monochrome`, and lists `BiLevel` as well as `Monochrome`. `auto-monochrome` is now read as `Monochrome`.
- **A monochrome, bi-level or auto job to a network printer or CUPS queue sends the colour keyword the printer lists:** monochrome goes as `process-monochrome`, `auto-monochrome` or `bi-level` to a printer that lists one of those and not `monochrome`. The printer's list is read once for each printer object, with a raster job's attributes when there are some, and a printer that can't be asked is sent the plain keyword, as before.
- **A JPEG to a printer that takes JPEG, in a reverse orientation the printer doesn't list,** is laid out as a PDF and turned, rather than sent as it is.
- **A Windows queue whose network printer doesn't list a reverse orientation, black and white, or auto asked for** prints the job through its driver, which Latiprimere turns, thresholds and checks page by page, rather than sending it to the printer.

- **A network printer's or CUPS queue's status is read as raw attributes,** to include its supplies, so it asks for six more attributes. Nothing else about it changes.
- **The catalog's printers throw argument exceptions when called,** rather than in the task they return: `SubmitAsync` and `PrintTestPageAsync` for a `null` content or options, and `GetPrinterAsync` for a blank ID. Code that awaits at once sees no difference; code that keeps the task to await later sees the exception at the call, as .NET's own methods do.
- **Image files over 512 MiB are refused** with `PrintException`, as PDFs are by default, and an image whose header declares more pixels than can be printed is refused once its first 64 KiB are read, rather than after reading all of it. Before, a JPEG or PNG Latiprimere places on a page was read whole first, up to 2 GB, or without limit from a stream that can't say its length ([ADR 0063](docs/decisions/0063-audit-follow-ups.md)).
- **Sizes printers list by the names of built-in sizes have the built-in display names:** "#10 envelope" rather than "Number 10", "DL envelope" rather than "DL", "Tabloid" rather than "Ledger", and "4 × 6 in" rather than "Index 4x6". Names and dimensions are unchanged.

### Fixed

- **Text that makes more than 10,000 pages is refused with `PrintException`,** wherever Latiprimere lays it out, rather than filling memory: a form feed is one byte and starts a page, so a few megabytes of them made gigabytes of PDF ([ADR 0076](docs/decisions/0076-second-audit-fixes.md)).
- **Two applications sharing an address file no longer undo each other's writes.** A write merges with the file, under a lock file beside it, so a printer reached over IPPS stays marked as such, and printers only the other application remembers are kept.
- **`OnlyOwnJobs` left other users' jobs in** when a network printer or CUPS accepted `my-jobs` and ignored it. Jobs naming another user are now left out whatever the printer does.
- **A printer announcing a paper size with digits of another script, such as `٢١٠`, had capabilities that couldn't be read.** Paper size names take ASCII digits only; such a name is now not a size.
- **`EscPosReceipt.Columns` let a line break in a text through,** printing what followed on a line of its own, out of line with the columns. A column's text with a line break or any other control character is now refused with `ArgumentException`.
- **A printer lookup's span could record a user name and password** given in the printer ID, before the ID was refused. They are now left out.
- **PDF417 data was checked against the most the symbol holds at the lowest error correction,** so data that passed could print nothing at a higher level or with few columns. It is now checked against what the symbol holds at its level and columns: 1,101 bytes at the ZPL default, 1,106 at the ESC/POS default, 496 at level 8.
- **A port 9100 printer the application held could be forgotten** once more than 256 other addresses were looked up, and a second made for the same address, so two jobs could connect to it at once. A held printer is now found again as itself.
- **A network printer could hold a Print-Job for hours** by answering a byte at a time, each within `UploadStallTimeout`. The whole answer must now come within 100 seconds of the document being sent, or `UploadStallTimeout` if longer.
- **A Windows job that finished printing could be reported `Canceled`,** when its status was read in the moment the spooler removed it from the queue, which it marks as printed and being deleted. A printed job is now `Completed` whatever else is set; a job deleted before it printed is still `Canceled`.
- **Looking up a network printer by its `ipp:dnssd:` name on a computer whose network can't take mDNS throws `PrintException`,** naming the printer, with the network's error inside, rather than a `SocketException` ([ADR 0063](docs/decisions/0063-audit-follow-ups.md)).
- **The certificates refused at network printers are remembered for at most 64 hosts,** so printers announced on the network can't make that memory grow without end.

## 11.0.13-preview - 2026-11-30

### Added

- **Where a printer can print, and borderless printing:** `IPrinter.GetPrintableAreaAsync(size)` gives a paper size's margins as `PageMargins`, and whether it can be printed to the edge, as `PrintableArea`. CUPS queues and network printers also list every size's in `PrinterCapabilities.PrintableAreas`, found with `FindPrintableArea(size)`; Windows asks the driver for one size at a time, and keeps each paper's margins a few minutes; over IPP, `GetPrintableAreaAsync` reads only the margins and paper sizes, in one request, kept the same time. Margins that leave no room on the paper, such as two sides wider than it, are ignored and logged. `PrintOptions.Borderless` prints to the edge, and a size the printer says can't be is refused with `NotSupportedException` before anything is sent. It is an `IPrinter` member with a default implementation, which reads the capabilities, so printers of your own keep compiling. A printer of your own now reports `Borderless` among its `AppliedOptions` by default, as it does every other setting; override `AppliedOptions` if it can't print to the edge, and forward `GetPrintableAreaAsync` if it wraps another printer ([ADR 0061](docs/decisions/0061-printable-area-and-borderless-printing.md), [ADR 0062](docs/decisions/0062-api-review-printable-area.md)).
- **The CLI sample's `caps`** shows each paper size's margins.
- **Raster resolutions that differ across and down,** such as 600 by 1200 dpi, for PWG raster. A printer that lists only those was refused; a square resolution within 600 dpi is still preferred where the printer lists one. Apple raster and PCLm give one resolution for both ways, so they still use square ones only.
- **Type prefixes for vendor option values:** `integer:`, `enum:`, `boolean:`, `keyword:`, `name:`, `text:` and `octetString:`, for a value that would otherwise be read as another type, as in `ipp:job-password` = `octetString:1234`.
- **`IppNetworkOptions.AllowDocumentPasswordOverPlainIpp`, `CupsOptions.AllowDocumentPasswordOverPlainIpp` and `WindowsOptions.IppAllowDocumentPasswordOverPlainIpp`,** to send a password-protected PDF's password to a printer over a connection that isn't encrypted; see below.
- **A limit on the memory PDFs open at once hold together:** `PdfiumOptions.MaxOpenDocumentBytes`, off by default. A PDF that would take the total past it is refused at once with `PrintException`, before PDFium reads it, so a web application can ask the client to try again ([ADR 0060](docs/decisions/0060-announced-names-and-pdf-memory.md)).

### Changed

- **Images, text and test pages Latiprimere lays out keep the printer's margins clear,** where the printer gives them and they are larger than the layout's own: 5 mm for images fitted to the paper, half an inch for text. A borderless image fitted to the paper fills all of it. The test page also says the margins the printer reports for its paper ([ADR 0061](docs/decisions/0061-printable-area-and-borderless-printing.md)).
- **Reading capabilities over IPP takes one request more,** for the margins, whose answer may hold more values than others, as a printer's list of paper sizes for each tray and kind of paper can, though no more bytes. A printer that refuses it, or whose answer can't be read, has its general margins used, or none, and its capabilities are still read ([ADR 0061](docs/decisions/0061-printable-area-and-borderless-printing.md)).
- **On Windows, a driver's `psk:PageBorderless` is no longer a vendor option,** as `PrintOptions.Borderless` sets it; setting both is refused with `ArgumentException`, as for the other typed options.
- **A PDF's password is no longer sent in clear text.** It went as `document-password` to any printer that takes one, over plain IPP too. Now it goes only over IPPS, an encrypted connection to CUPS, or CUPS's local socket; otherwise the PDF is rendered here with its password and sent as raster, where the printer takes raster, or refused with `NotSupportedException` naming the option that allows it.
- **A printer URI with a user name or password in it, as in `ipp://ann:secret@host/`, is refused** with `ArgumentException` when the print system is created, and an `ipp:` printer ID with one is treated as unknown. Such credentials were never sent, and showed in printer IDs, messages and logs; give them in `PrinterCredentials` instead.
- **`MediaSize` checks its sides:** each must be more than 0 and at most 100 metres, or setting it throws `ArgumentOutOfRangeException`, as `MediaSize.Custom` did for 0 and below. A paper a printer or driver reports outside that is left out of its capabilities.
- **Following a job survives a printer dropping off for a moment:** `WatchStatusAsync` on a CUPS or network job tries a failed read again at the next interval, and fails only after five in a row, or at once when a password or certificate is refused. It used to fail on the first.
- **Vendor option values that are digits with a leading zero,** such as `0012`, are sent as a name, keeping the zeros, rather than as the integer 12.
- **Text Latiprimere lays out takes a vertical tab as a line break, and leaves out a Ctrl-Z at the very end,** as DOS-era files have, rather than refusing the text.
- **PDFs over 512 MiB are refused by default,** rather than over 2 GB. Set `PdfiumOptions.MaxDocumentBytes` to print larger ones, up to 2,147,483,647 bytes. The refusal now names the setting ([ADR 0060](docs/decisions/0060-announced-names-and-pdf-memory.md)).

### Fixed

- **A printer that sends an answer's headers and then stops no longer holds `SubmitAsync` forever.** The upload's stall timeout (`IppNetworkOptions.UploadStallTimeout`) now also limits each read of the answer.
- **Cancelling while an answer is read gives `OperationCanceledException`,** not a `PrintException` saying the answer couldn't be read; the response timeout running out then says it timed out.
- **An interlaced PNG is checked for all its image data before its pixels are put together,** so a damaged or hostile file of a few bytes no longer takes up to 870 MB first. An opaque 8-bit PNG sent into the PDF as it is is checked the same way, so damaged image data is refused here rather than at the printer.
- **Page ranges that select no page of an image or text laid out here are refused** with `ArgumentException`, as for a PDF, rather than sent with the one-page or few-page PDF, which printed nothing.
- **A print system that fails with a network, file or system error, rather than a `PrintException`, no longer fails listing every printer,** or finding the default; and a failed mDNS search lists the configured network printers rather than failing. Other exceptions, which are bugs, still pass through.
- **`ipp:compression` is refused as set by Latiprimere for a gzipped raster job,** rather than sent as a second, contradicting `compression`.
- **A paper size's margins over IPP are the same however many sizes are asked about.** `GetPrintableAreaAsync` and the layout of images and text shared a database entry to a size within half a millimetre even when another listed size was nearer; the capabilities didn't.
- **Text sent to a busy printer is sent again,** as a PDF is, when its stream can seek.
- **A printer announced without addresses, at a host name outside `.local`, is skipped.** Ordinary DNS could resolve such a name to this computer's loopback address or a cloud metadata service, which announced addresses are kept from since 11.0.11-preview. Printers announced over mDNS are at `.local` names, which are still used, and checked every time they are looked up ([ADR 0060](docs/decisions/0060-announced-names-and-pdf-memory.md)).

## 11.0.12-preview - 2026-11-25

### Added

- **A test page, on every print system:** `IPrinter.PrintTestPageAsync(options)` prints a page Latiprimere draws, with the printer's name, address and capabilities, a line a quarter of an inch from each edge to show what the printer can't reach, rulers of 100 mm and 4 inches to show scaling, and colour and grey patches. It is a PDF, printed as any PDF is ([ADR 0059](docs/decisions/0059-identify-test-page-and-printer-details.md)).
- **Identifying a printer:** `IPrinter.IdentifyAsync(message)` asks a printer to flash, beep, show the message or speak, with IPP's Identify-Printer, so it can be told from others nearby. Network printers and CUPS queues; a Windows queue through its IPP printer, with `WindowsOptions.PrintPdfOverIpp` on. Others throw `NotSupportedException`.
- **A printer's details:** `IPrinter.GetDetailsAsync()` returns `PrinterDetails`: the printer's web page, its supplies page, its icons, its firmware as `PrinterFirmware`, and how it can be identified, as `IdentifyAction`s. Only `http` and `https` addresses are given. A Windows queue has them through its IPP printer, as for identifying.
- All three are `IPrinter` members with default implementations, so printers of your own keep compiling: they report no details, and throw `NotSupportedException` for the other two. A new guide, [Printer details, identifying a printer and test pages](https://latiprimere.com/docs/guides/printer-details-and-test-pages/), shows them.

### Fixed

- **A printer that misses the first mDNS query is asked again within the search:** each search sends a second query after 1 second, not 5, so a printer busy with a job is still found in the default two seconds of `DiscoveryDuration`. Listing printers, looking one up by `ipp:dnssd:` name, and finding a WSD queue's printer all get this ([ADR 0010](docs/decisions/0010-direct-ipp-adapter-design.md)).

## 11.0.11-preview - 2026-11-24

### Added

- **`IppNetworkOptions.RequireEncryption`** keeps every job to IPPS. A printer found on the network is reached only at its IPPS address, and one that announces none, or whose certificate isn't trusted, is refused with `PrintException` rather than reached over plain IPP. An `ipp://` URI is refused without connecting, and one in `PrinterUris` throws `ArgumentException` when the print system is created ([ADR 0058](docs/decisions/0058-hardening-after-security-review.md)).
- **Certificates pinned at one printer's address:** `IppNetworkOptions.PrinterCertificateFingerprints` and `WindowsOptions.IppPrinterCertificateFingerprints`, by printer URI. A certificate pinned there is refused at any other host, which matters when printers of one model share a certificate made at the factory ([ADR 0058](docs/decisions/0058-hardening-after-security-review.md)).
- **Limits on PDFs rendered with PDFium:** `PdfiumOptions.MaxDocumentBytes`, and `RenderTimeout`, by default 2 minutes per band, after which a page built to keep the renderer busy is abandoned with `PrintException`, so it can't hold up every other PDF in the process. Pass them to `new PdfiumRasterizer(options)` or `AddLatiprimerePdfium(options => ...)` ([ADR 0058](docs/decisions/0058-hardening-after-security-review.md)).

### Changed

- **A printer found on the network that has been reached over IPPS is never reached over plain IPP again** while a certificate is pinned or the validation callback is set, even if its IPPS address stops answering or its name is announced without one. A device on the network could otherwise force its jobs onto plain IPP. The address store remembers it, as `reachedOverIpps`, within format 1. A fall back to plain IPP is now logged as a warning. Set `IppNetworkOptions.AllowPlainIppAfterIpps` to fall back as before ([ADR 0058](docs/decisions/0058-hardening-after-security-review.md)).
- **A remembered address must report the UUID its printer announced:** a printer there that reports none is searched for instead of taken on trust. Set `IppNetworkOptions.AllowRememberedAddressWithoutUuid` for older printers that don't report one.
- **Printers announced at addresses no printer has are skipped:** loopback, unspecified, multicast and broadcast addresses, `localhost`, and the cloud metadata services at `169.254.169.254` and `fd00:ec2::254`. A `.local` name, which anyone on the network can answer for, is held to the same rules when connecting ([ADR 0058](docs/decisions/0058-hardening-after-security-review.md)).
- **Native libraries are found only where they belong:** Latiprimere.Windows loads its Windows libraries from System32 only, and Latiprimere.Rendering.Pdfium never searches the current directory or the PATH for PDFium.
- **The build and release workflows pin each GitHub Action to a commit,** rather than a tag its owner could move.

## 11.0.10-preview - 2026-11-24

### Added

- **Print password-protected PDFs** with `PrintContent.FromPdf(stream, password)`. Where Latiprimere renders the PDF, on the Windows spooler or as raster, it opens it with the password. A network printer that takes PDF is sent the password with the document when it lists `document-password-supported`, and otherwise the pages as raster. A CUPS queue that takes no passwords refuses the job with `NotSupportedException`. The password is never logged ([ADR 0054](docs/decisions/0054-rasteriser-options.md)).
- **Render in grey, and without smoothing:** `RasterBand.PixelFormat` chooses `RasterPixelFormat.Bgra32` or `Gray8`, a quarter of the memory, and `RasterRenderOptions` turns off the smoothing of text, lines and images, for printers that print only black dots. `PdfOpenOptions` gives a PDF's password to the rasteriser ([ADR 0054](docs/decisions/0054-rasteriser-options.md)).
- **`IPrinter.AppliedOptions`** says which `PrintOptions` settings a printer applies, as `PrintOptionKinds` flags. A printer from the catalog refuses a job that sets any other with `NotSupportedException`, before anything is sent, so a setting added in a later version is never dropped without a word by a print system that doesn't know it. Every print system applies every setting there is today ([ADR 0055](docs/decisions/0055-catalog-printers.md)).
- **More print options** ([ADR 0056](docs/decisions/0056-typed-options-before-1-0.md)):
  - `PrintOptions.PageRanges`, of `PageRange`s, to print some pages: only those are rendered on the Windows spooler and as raster, and IPP printers sent the PDF are asked for them with `page-ranges`;
  - `Collate`, `Quality` (`Draft`, `Normal`, `High`), `Finishings` (staples, holes and a fold), `OutputBin` and `MediaType`;
  - custom and roll paper: `MediaSize.Custom(width, height)`, inside a printer's `PrinterCapabilities.CustomMediaSizes`;
  - `PrinterCapabilities.CustomMediaSizes`, `MediaTypes`, `PrintQualities`, `DefaultPrintQuality`, `Finishings`, `OutputBins` and `SupportsPageRanges`.

  The Windows spooler applies all but finishings and output bins, which a Windows printer refuses rather than ignores.
- **`IPrinter.GetFeature<T>()` and `IPrintJob.GetFeature<T>()`** give what a print system's printer or job offers beyond the interface, such as `IWindowsPrinter` ([ADR 0055](docs/decisions/0055-catalog-printers.md)).
- **Documentation and samples:** the guides show printing some of a PDF's pages, following a printer, and PDF labels on a custom paper size. The CLI sample's `print` takes `--pages` and `--quality`, and opens a password-protected PDF with the password in `LATIPRIMERE_PDF_PASSWORD`; its `caps` lists custom sizes, media types, qualities, finishings, output bins and whether page ranges work.

### Changed

- **IPP printers no longer list `ipp:print-quality`, `ipp:output-bin`, `ipp:media-type` or `ipp:multiple-document-handling` among their vendor options,** as the typed `Quality`, `OutputBin`, `MediaType` and `Collate` set them on every print system. The keys still work on their own. `ipp:finishings` is still listed, as it holds far more than the `Finishing` names ([ADR 0057](docs/decisions/0057-api-review-phase-4.md)).
- **Breaking: the catalog's printers are its own,** around the print system's, so `printer is IWindowsPrinter` is now false. Use `printer.GetFeature<IWindowsPrinter>()` ([ADR 0055](docs/decisions/0055-catalog-printers.md)).

- **Grey and black jobs use a quarter of the memory:** IPP raster in grey or black, and monochrome jobs on the Windows spooler, are rendered in 8-bit grey instead of 32-bit colour. Grey comes from PDFium, whose weighting of colours differs from before by a few levels at most ([ADR 0054](docs/decisions/0054-rasteriser-options.md)).
- **Breaking, for classes implementing the rasteriser:** `IPdfRasterizer.Open` takes `PdfOpenOptions? options = null`, and `IRasterDocument.RenderBand` takes `RasterRenderOptions? options = null`. Code calling them compiles as before. The static `RasterBand.BytesPerPixel` is now an instance property, from the band's pixel format; `RasterBand.GetBytesPerPixel(format)` gives it for any format ([ADR 0054](docs/decisions/0054-rasteriser-options.md)).

### Fixed

- **Printers found over mDNS that announce no IPv4 address can be reached.** Latiprimere used only the first part of their announced host name, such as `office-laser` rather than `office-laser.local`, which rarely resolves and which printers that guard against DNS rebinding refuse: ippeveprinter answers 400 Bad Request. The full name is used now, and an announced IPv6 address that isn't link-local before it.

## 11.0.9-preview - 2026-11-21

### Added

- **A software bill of materials in every package,** in CycloneDX format at `sbom/<package>.cdx.json`, listing what the package is built from ([ADR 0051](docs/decisions/0051-security-policy-sbom-and-cra.md)).
- **A security policy:** [SECURITY.md](SECURITY.md) says how to report a vulnerability privately, through GitHub or to security@latiprimere.com, how quickly reports are answered, and which versions get security updates ([ADR 0051](docs/decisions/0051-security-policy-sbom-and-cra.md)).

### Changed

- **Remembered network printers are limited:** at most 256 printers are kept in `IppNetworkOptions.AddressStorePath`, and one not seen for 90 days is forgotten, so made-up mDNS announcements can't fill the file or stay trusted forever. A forgotten printer is found again by searching. Each entry now records when it was last seen; the file stays at format 1, so earlier versions still read it ([ADR 0038](docs/decisions/0038-remembered-addresses.md)).

### Fixed

- **A very wide PDF page can't get past the rendering size check:** Latiprimere.Rendering.Pdfium now works out the size of a band of pixels without overflowing.
- **A PDF document that wasn't disposed no longer holds up the finalizer thread** while another thread is using PDFium: it is closed at the next PDFium call instead.

## 11.0.8-preview - 2026-11-21

### Added

- **Follow a printer's state:** `IPrinter.GetStatusAsync` reads it, as a new `PrinterStatus` with its state, message, IPP reasons such as `media-empty-error` or `paused`, and whether it accepts jobs. `IPrinter.WatchStatusAsync`, or the `PrinterExtensions.WatchStatusAsync` extension, reports each change until cancelled; a state that can't be read, as when the printer is off, is reported as `Unknown` with why, and the watch goes on. On Windows the spooler's status flags are given as the IPP reasons that say the same ([ADR 0049](docs/decisions/0049-following-printers-and-jobs.md)).
- **Print plain text** with `PrintContent.FromText(string)`, or `FromText(stream, encoding)` for text in any encoding. CUPS lays it out itself. Elsewhere Latiprimere lays it out as a PDF: Courier at 10 points within half-inch margins, long lines wrapped at a space, tabs every 8 columns, and a form feed starting a new page. That shows the Windows-1252 characters, which cover Western European languages; text with any other is refused with `NotSupportedException` naming the character and where it is ([ADR 0048](docs/decisions/0048-printing-plain-text.md)).
- **Print JPEG and PNG images** with `PrintContent.FromJpeg` and `PrintContent.FromPng`, each on one page, on every print system. `PrintOptions.Scaling` sizes them: `Fit`, `Fill`, `None`, or by default shrunk only if larger than the paper. They are turned as their EXIF orientation says, printed landscape when wider than tall unless `Orientation` says otherwise, and a PNG's transparency prints as white. Images up to 300 million pixels, and 100,000 a side, can be printed. CUPS converts them itself; a network printer that takes JPEG gets a JPEG as it is; otherwise, and on Windows, the image is placed on a page as a PDF, which is printed as PDFs are ([ADR 0047](docs/decisions/0047-printing-images.md)).
- **`PrinterCapabilities.DocumentFormats`** lists the document formats a printer can be sent, whether it takes them itself or Latiprimere converts them.
- **PDFs to printers that take PCLm,** Mopria's raster format, for network printers that take neither PDF, PWG raster nor Apple raster. Pages are sent as image strips as tall as the printer prefers, compressed with Flate or run-length encoding, whichever it prefers ([ADR 0046](docs/decisions/0046-pclm-and-raster-format-order.md)).
- **Choose the raster formats PDFs are rendered into,** and their order, with `IppNetworkOptions.RasterFormats`, and `WindowsOptions.IppRasterFormats` for Windows queues printing over IPP: by default PWG raster, then Apple raster, then PCLm, so printers that take PWG or Apple raster get what they got before. An empty list turns rendering to raster off.
- **Windows queues printing PDFs over IPP can use IPPS with a printer's own certificate and a password:** `WindowsOptions.IppTrustedCertificateFingerprints`, `IppServerCertificateValidationCallback`, `IppCredentials` and `IppPrinterCredentials`, which work as their `IppNetworkOptions` counterparts do. Until a printer's certificate is trusted, its queue's jobs go through the driver as before, and the fingerprint to pin is now logged as a warning. Once trust is configured, a WSD queue's printer that announces an IPPS address is reached there first ([ADR 0042](docs/decisions/0042-ipps-for-windows-queues-and-uri-authentication.md)).
- **Documentation: anyone on the network can announce a printer.** The network printers guide says what discovery can and can't guard against, and how to make sure a confidential document reaches the real printer: its `ipps://` address with its certificate pinned.
- **A network printer that stops taking a job fails it, rather than holding it forever.** If a printer goes `IppNetworkOptions.UploadStallTimeout` (5 minutes by default) without taking any more of a job's document, or without answering once it has been sent it all, `SubmitAsync` throws a `PrintException` saying which. Previously only your own cancellation token ended the wait. A printer that keeps reading, however slowly, is never cut short, and the time spent rendering a PDF as raster isn't counted. `Timeout.InfiniteTimeSpan` restores the old behaviour. Windows queues printing over IPP get the default ([ADR 0041](docs/decisions/0041-upload-stall-timeout.md)).

- **Why a job is in its state:** `PrintJobStatus.StateReasons` gives the IPP `job-state-reasons` keywords that network printers and CUPS report, such as `job-canceled-at-device`, `aborted-by-system` or `printer-stopped`. When the printer gives no message of its own, `StateMessage` now takes CUPS's own message for the job, such as "Printer cannot print with supplied options.", or else explains the most telling reason, so a job CUPS cancels because its printer can't carry out an option no longer ends with no explanation. `WatchStatusAsync` reports a change of reasons as a change of status ([ADR 0043](docs/decisions/0043-job-state-reasons.md)).

### Changed

- **`WatchStatusAsync` is a member of `IPrintJob`,** with a default implementation that polls as the extension did, so existing code keeps working. On Windows, jobs and printers are now followed by the spooler's change notifications, so a change is reported as it happens, rather than at the next poll, and an idle watch sends no requests. CUPS and network printers are still polled: CUPS answers IPP notification requests at once with "ask again in a minute", so notifications wouldn't be quicker. Classes of your own that implement `IPrinter` or `IPrintJob` keep compiling; call the new members through the interface type ([ADR 0049](docs/decisions/0049-following-printers-and-jobs.md)).
- **`DocumentFormat`, `ColorMode`, `PageOrientation` and `VendorOptionKind` may gain values** in later versions, and their documentation says how to treat one you don't know. The other enums follow IPP's own states and modes, and won't ([ADR 0044](docs/decisions/0044-room-to-grow-after-1-0.md)).
- **A document format IPP printing doesn't know** throws `NotSupportedException` from `SubmitAsync`, as documented, rather than `ArgumentOutOfRangeException`. No format Latiprimere offers today reaches it.
- **What a printer says it asks for is read,** from `uri-authentication-supported`. A Windows queue whose IPP printer asks for a password it won't be sent, or for authentication other than a user name and password, has its PDF jobs printed through the driver, rather than failing with `PrintAuthenticationException` when the printer refuses them. When a network printer printed to directly refuses a job for want of a password, the message now gives its `ipps://` address if it lists one, or says it asks for authentication Latiprimere can't give.

## 11.0.7-preview - 2026-11-20

The public API as it will be for 1.0 ([ADR 0040](docs/decisions/0040-api-review-1-0.md)).

### Added

- **Find a job again after a restart** with `IPrinter.GetJobAsync(jobId)`: store the job's `PrinterId` and `Id`, look the printer up, and ask it for the job, to follow or cancel it as before. It returns `null` for a job the print system no longer knows, as printers and CUPS forget finished jobs after a while, and Windows as soon as they have printed. Classes of your own that implement `IPrinter`, such as test fakes, need to add it.
- **`PrintCertificateException`,** a `PrintException` thrown when a network printer's certificate isn't trusted, with the fingerprint to pin in `CertificateFingerprint` and the printer's address in `PrinterUri`, so an application can ask whether to trust the printer without reading the message. Existing `catch (PrintException)` blocks still catch it.
- **Logging without dependency injection:** `CupsPrintSystemFactory.Create(options, loggerFactory)`, `WindowsPrintSystemFactory.Create(pdfRasterizer, options, loggerFactory)` and `IppNetworkPrintSystemFactory.Create(pdfRasterizer, options, loggerFactory)` create print systems that log through the logger factory given.

### Changed

- **Breaking: public names use .NET's spelling and abbreviations,** as the rest of the API and .NET itself do. Each keeps its value; rename it where your code uses it, and recompile code built against an earlier version:
  - `MediaSize.WidthMillimetres` and `HeightMillimetres` are now `WidthMillimeters` and `HeightMillimeters`;
  - `PrintJobState.Cancelled` is now `PrintJobState.Canceled`;
  - `RasterRotation.Anticlockwise90` is now `RasterRotation.Counterclockwise90`;
  - `VendorOption.MinimumValue` and `MaximumValue` are now `MinValue` and `MaxValue`, as in `PrinterCapabilities.MaxCopies`.

  Messages and documentation stay in British English.
- **Jobs that Windows sends straight to a queue's IPP printer have IDs starting `ipp:`,** such as `ipp:42`, so `GetJobAsync` can tell them from the spooler's job IDs. Looking one up when that printer can't be reached, or a WSD queue's printer can't be found, throws `PrintException`, as the job may still be there.
- **PDFium 160,** from 158, in Latiprimere.Rendering.Pdfium. PDFium reads the PDFs you print, so its updates often include security fixes.
- **IPP requests aren't redirected.** A printer or CUPS server that answers with an HTTP redirect is refused with that status, rather than the request going on to an address you didn't configure. Credentials were never sent on after a redirect.

### Fixed

- **A secure connection's error names the right certificate.** Once a printer's certificate had been refused, a later TLS failure at the same address for another reason, after the certificate was trusted, still quoted the old certificate's fingerprint.

## 11.0.6-preview - 2026-11-19

### Added

- **Printers found on the network are remembered across restarts** with the new `IppNetworkOptions.AddressStorePath`. A printer that stops answering mDNS while asleep is still found by name at its last address, as long as it still reports the UUID it announced. The file is JSON; a missing or damaged one is logged, never an error.

- **Secure printers over IPPS:** direct IPP can now trust a printer's own certificate and send it a password.
  - **Pinning:** add the certificate's SHA-256 fingerprint to `IppNetworkOptions.TrustedCertificateFingerprints`, or decide in `ServerCertificateValidationCallback`. A refused certificate's `PrintException` gives the fingerprint to pin.
  - **Passwords:** `IppNetworkOptions.Credentials`, or `PrinterCredentials` for one printer, are sent over IPPS only, never in clear text. A printer that asks for one over plain IPP is refused with a `PrintAuthenticationException` saying to use its `ipps://` address.
  - **Who gets the shared password:** while `Credentials` is set, a certificate the system trusts is enough only for printers configured in `PrinterUris` or `PrinterCredentials`. A printer found on the network needs its certificate pinned or accepted by the callback, since anyone on the network can announce a printer at a host with a public certificate.
  - **IPPS preferred once trusted:** with trust configured, printers found on the network that announce IPPS are reached over it, falling back to plain IPP if their certificate isn't trusted or nothing answers there.

- **Windows WSD queues print PDFs over IPP without configuration,** when `WindowsOptions.PrintPdfOverIpp` is on. A queue Windows set up itself on a WSD port records its printer's UUID. The printer announcing that UUID over mDNS, and confirming it when asked, gets the queue's PDF jobs straight over IPP, so each job reports how it ended. Before, such queues needed their address in `IppPrinterUris`.
  - **Printers that don't take PDF:** routed queues send PDFs to such printers as PWG raster or Apple raster, rendered with the Windows print system's rasteriser at the printer's resolution, limited by `WindowsOptions.MaxRenderDpi`. Before, they stayed on their driver.
  - **Finding the printer:** the first PDF job to a WSD queue listens for up to two seconds. A printer not found isn't searched for again for five minutes, and its jobs go through the driver as before.
- **PDFs to network printers that can't take PDF,** such as most inkjets, are sent as PWG raster or Apple raster: whichever the printer takes, PWG raster first. This needs Latiprimere.Rendering.Pdfium: register it with `AddLatiprimerePdfium()`, or pass a `PdfiumRasterizer` to the new `IppNetworkPrintSystemFactory.Create(pdfRasterizer, options)`. Without it, such a job is refused with `NotSupportedException` saying so, as before.
  - **Settings:** pages are rendered at the printer's default resolution, which the new `IppNetworkOptions.MaxRenderDpi` can limit. They're in colour or grey as `ColorMode` and the printer allow, on `MediaSize` or the printer's default paper. They're turned to fit unless `Orientation` is set, and two-sided back sides are turned as the printer asks.
  - **The upload:** pages are rendered while they upload, and gzipped when the printer offers it.
  - **A busy printer** is sent the pages again, rendered afresh, even from a stream that can't seek.
- **`RasterBand.Rotation`:** a band can ask for its page turned in quarter turns, with the new `RasterRotation` enum. PDFium renders the page turned, without extra memory. The default is no turn, so existing rasterisers and callers are unaffected; one that can't turn pages should throw `NotSupportedException` for any other value.

- **Print Tickets on Windows** with the vendor option `windows:print-ticket`: a Print Ticket in XML, such as one that asks for stapling or a driver's own quality setting. The printer's driver merges it onto its defaults, or onto a `windows:devmode` given with it, for PDF jobs, and resolves any conflicts as it does for its own settings. Options you set in `PrintOptions`, such as `MediaSize`, win over the ticket's. As with `windows:devmode`, the number of copies always comes from `Copies`, and the orientation from `Orientation` or else the document's first page. A value that isn't XML, or isn't a Print Ticket, is refused with `ArgumentException`, as is a ticket the driver finds malformed. Raw jobs ignore it, as they ignore `windows:devmode`.
- **Vendor options in the capabilities:** `PrinterCapabilities.VendorOptions` lists everything else a printer offers, such as print quality, resolution, finishing, media types, pages per sheet and a driver's own settings. Each comes with its name, its values (or limits, for a number) and its default, and the key and values to set it through `PrintOptions.VendorOptions` as they are. Settings the typed options cover aren't listed.
  - **CUPS and network printers** list the job attributes they accept, as `ipp:` keys, such as `ipp:print-quality` with Draft (`3`), Normal (`4`) and High (`5`).
  - **Windows** lists the driver's Print Capabilities: features as `windows:feature:` keys, such as `windows:feature:psk:PageOutputQuality` = `psk:High`, and parameters as `windows:parameter:` keys. A PDF job checks each against the printer's Print Capabilities before anything prints, and refuses one the printer doesn't offer with `ArgumentException`, saying what it does offer. A key for something a typed option sets for the same job is refused as well.
- **`IWindowsPrinter`**, which every Windows printer implements, reads the driver's Print Capabilities (`GetPrintCapabilitiesAsync`, optionally for the choices a Print Ticket makes) and its defaults as a Print Ticket (`GetDefaultPrintTicketAsync`), both as XML.
- **`ipp:printer-resolution`** and other resolution attributes, whose names end in `-resolution`, take values such as `600dpi`, `600x1200dpi` or `118dpcm`.
- **Logging:** with logging registered in dependency injection, the CUPS, IPP and Windows print systems log what they carry on without, such as vendor options that couldn't be read, under the categories `Latiprimere.Ipp` and `Latiprimere.Windows`.

### Changed

- **Network printers check a job's settings before the document is sent.** A job asking for something the printer can't do, such as two-sided printing on a one-sided printer, is refused with Validate-Job before its document is uploaded, with the same `PrintException` and IPP status as before. It's one short request per job, sent only to printers that list Validate-Job, and a printer too busy to answer it gets the job anyway. `IppNetworkOptions.ValidateJobs = false` turns it off. Windows queues routed straight to their IPP printer check the same way.
- **`AddLatiprimereIpp`, `AddLatiprimereCups` and `AddLatiprimereWindows` check their options when called,** with the same `ArgumentException` as before, rather than when the catalog is first resolved. A bad fingerprint, credential, CUPS server or IPP printer URI is now reported where it was configured, instead of failing the whole catalog later.

### Fixed

- **A Windows queue routed over IPP whose printer stops answering is found again.** Once its printer had been found, a moved or switched-off printer made every later PDF job wait for the connection to time out before the driver printed it. Now the first such job forgets the printer, and the next one looks for it afresh, by its UUID for a WSD queue.
- **`cups:..` and `cups:.` find no printer.** No queue has those names, and `..` reached the CUPS server itself, which prints to its default destination.

- **A configured printer that also announces itself is listed once,** under its configured identifier, when its URI in `IppNetworkOptions.PrinterUris` leaves out IPP's port 631. Before, it was listed twice: by URI and by name.
- **PDFs printed as raster are never rendered above 2400 dpi,** nor as pages more than 100,000 pixels across or down, whatever the printer reports. A printer listing only higher resolutions, or a paper too large, is refused with `NotSupportedException` instead of rendering without end.

## 11.0.5-preview - 2026-11-17

### Changed

- **Monochrome PDF jobs print grey on Windows,** whatever the driver: with `PrintOptions.ColorMode` set to monochrome, a PDF job's pages are made grey before the printer's driver gets them, since some drivers, Microsoft Print to PDF among them, ignore the setting.
- **PDFs to printers with the Generic / Text Only driver are refused** on Windows with `NotSupportedException`, before anything is queued. That driver can't print the page images a PDF is printed as: the job ended in an error and stopped the printer's queue. Send it raw data, such as plain text, instead. A PDF that goes straight to the queue's IPP printer isn't affected.

### Fixed

- **Finding the Windows default printer no longer fails** with "The data area passed to a system call is too small" when the default changes while it is read. With "Let Windows manage my default printer" on, Windows makes the last printer used the default, so printing from another program at the same moment could cause it.

## 11.0.3-preview - 2026-11-16

### Added

- **Choose the paper size, colour mode and tray** with `PrintOptions.MediaSize`, `PrintOptions.ColorMode` and `PrintOptions.InputTray`. Pass values from the printer's capabilities. On Windows, a size or tray the printer's driver doesn't list is refused with `NotSupportedException`, rather than printed on the default paper. Raw jobs on Windows don't apply them, as with duplex: the data chooses its own paper.
- **Limit the resolution Windows renders PDFs at** with `WindowsOptions.MaxRenderDpi`, set through `AddLatiprimereWindows` or `WindowsPrintSystemFactory.Create`. A lower limit makes PDF jobs faster and lighter on memory, with softer small text. By default, pages are still rendered at the printer's own resolution.
- **Vendor options** with `PrintOptions.VendorOptions`, for settings the other options don't cover, such as print quality or stapling. Keys start with the print system that reads them:
  - `ipp:` sends an IPP attribute to CUPS and network printers, such as `ipp:print-quality` = `5`;
  - `cups:` sends a CUPS option to CUPS only;
  - `windows:devmode` gives the Windows spooler a DEVMODE saved from the printer's driver, in base64, for PDF jobs.

  These settings aren't portable between print systems. A key that repeats a typed option, such as `ipp:copies` with `Copies`, is refused.
- **PDFs straight to IPP printers behind Windows queues,** with `WindowsOptions.PrintPdfOverIpp` (off by default). A PDF job goes to the printer over IPP, as it is, when Latiprimere knows the queue's IPP address and the printer accepts PDF. That's faster and sharper than rendering pages through the driver, and the job reports how it really ended. The address is known when the queue was added by URL, or when you give it in `WindowsOptions.IppPrinterUris`. Such jobs bypass the Windows queue; every other job goes through it as before.

### Changed

- **`Latiprimere.Windows` now depends on `Latiprimere.Ipp`,** for sending PDFs straight to IPP printers.
- **Version numbers now follow .NET:** `<.NET major>.0.<build>`, starting at 11.0, the newest .NET the packages target. This release follows 0.1.0-preview. Releases stay previews, ending in `-preview`, until testing with real printers is done. Every package still supports .NET 10 and .NET 11.

## 0.1.0-preview - 2026-11-15

The first preview, for evaluation. The API may change before 1.0.

### Added

- **Six packages:** `Latiprimere`, `Latiprimere.Abstractions`, `Latiprimere.Cups`, `Latiprimere.Windows`, `Latiprimere.Rendering.Pdfium` and `Latiprimere.Ipp`, for .NET 10 and .NET 11. All are trimming and Native AOT compatible.
- **One printer catalog** across every print system you register: list printers, find one by ID, and get the default printer.
- **Printer capabilities:** paper sizes, duplex, colour, trays and copies.
- **Printing** PDF documents, or raw data in the printer's own language, such as ZPL or ESC/POS.
- **Following jobs** from pending to completed, and cancelling them.
- **CUPS** on Linux and macOS, or any CUPS print server, including servers that need a user name and password.
- **The Windows print spooler,** with PDFs rendered by PDFium.
- **Direct IPP** to network printers, found by mDNS or given by URI. Jobs a busy printer turns away are sent again.

### Known limitations

- macOS hasn't been checked on real hardware yet.
