# 0084: Office and label settings, and job accounting

- Status: Accepted
- Date: 2026-12-23

## Context

[plan.md](../plan.md)'s items 14 and 15: settings that offices and label printers ask for, typed so they work the same on every print system, and what a job used. Owner, 2026-12-23: "Write the ADR", for items 14 and 15 together, after a review of what is left to build in the core. Then, to its six questions: "Accept and start".

What exists today:
- **Vendor options only.** The settings are reached only as vendor options: `ipp:job-password`, `ipp:job-account-id`, `ipp:job-accounting-user-id`, `ipp:job-sheets`, `ipp:print-content-optimize`, `ipp:imposition-template`, `ipp:print-darkness` and `ipp:print-speed` ([ADR 0026](0026-vendor-options-in-detail.md), [ADR 0032](0032-vendor-options-in-capabilities.md)). `media-tracking` can't be reached at all: it is a member of `media-col`, and a vendor option can't send a collection.
- **The PIN already has protection.** `ipp:job-password` goes only over an encrypted connection, unless `IppNetworkOptions.AllowJobPasswordOverPlainIpp`, `CupsOptions.AllowJobPasswordOverPlainIpp` or `WindowsOptions.IppAllowJobPasswordOverPlainIpp` allow it. A Windows queue ignores `ipp:` keys, so a job with one that can't go to the queue's IPP printer is refused with `PrintException`, rather than printing at once for anyone to collect (`WindowsPrinter.SubmitAsync`).
- **SharpIppNext 5.0.3** models the office attributes on `JobTemplateAttributes`, with their `-supported` and `-default` printer attributes: `JobPassword` and `JobPasswordEncryption`, `JobAccountId`, `JobAccountingUserId`, `JobSheets`, `PrintContentOptimize` and `ImpositionTemplate`. It also models the job counts on `JobDescriptionAttributes`: `JobImpressionsCompleted`, `JobMediaSheetsCompleted`, `JobPagesCompleted`, and their `-col` forms, which split the count by colour. It models none of the label attributes: `print-darkness`, `print-speed`, `media-tracking` and their `-supported` attributes.
- **Windows** applies neither finishings nor output bins, and leaves them out of `AppliedOptions`, so the catalog refuses them ([ADR 0056](0056-typed-options-before-1-0.md)). The DEVMODE has no field for any of these settings. A driver reaches them, where it has them at all, only through its Print Capabilities, as `windows:feature:` vendor options.
- **Pages on a sheet.** `SheetDocument` places pages on sheets for raster, the Windows GDI path and the preview ([ADR 0083](0083-resolution-and-pages-per-sheet.md)), so a booklet's layout can be written once.
- **Job counts.**
  - `PrintJobStatus.PagesCompleted` is the only count. On IPP it is read from `job-impressions-completed`, the sides printed; on Windows from the spooler's `PagesPrinted`.
  - A job a printer no longer lists is reported with no counts (`IppJobStatusMapper.ToNoLongerListedStatus`), so a printer that forgets finished jobs at once loses what they used.
- **`PrintOptions` is a record,** so its generated `ToString` prints every property. A PIN as a typed property would be printed in clear text. `PdfOpenOptions` already writes its password as `(set)` through its own `PrintMembers`.

## Decision

### Public API

**`PrintOptions`** gains, each `null` or off by default, so nothing is sent and the printer applies its own default:

- **`ReleasePin`:** `string?`. The job waits at the printer until this PIN is entered there (`job-password`, PWG 5100.11). It must be 1 to 255 characters, or `ArgumentException`, and no longer than the printer's `MaxReleasePinLength`.
  - It is written as `(set)` by `ToString`, through a `PrintMembers` of its own, as `PdfOpenOptions` writes its password.
  - It never appears in a log, trace or exception message.
- **`AccountId`:** `string?`, an account or department the job is charged to (`job-account-id`).
- **`AccountingUserId`:** `string?`, the person the job is charged to, when not the user submitting it (`job-accounting-user-id`). Both are 1 to 255 characters, or `ArgumentException`.
- **`BannerPages`:** a new enum, `BannerPages`, with `PrinterDefault` (the default), `None`, `Start`, `End` and `Both`: a sheet naming the job before it, after it, or both (`job-sheets`).
- **`OptimizeFor`:** a new enum, `ContentOptimization`, with `PrinterDefault` (the default), `Auto`, `Text`, `Graphics`, `TextAndGraphics` and `Photo`. It tells the printer what the pages hold, so it renders them to suit (`print-content-optimize`).
- **`Booklet`:** `bool`. The pages are printed two to a side of a sheet, two-sided, in the order that makes a booklet when the sheets are folded (`imposition-template` = `signature`).
- **For label printers:**
  - **`Darkness`:** `int?`, from −100 to 100, lighter or darker than the printer is set to, 0 as set (`print-darkness`).
  - **`PrintSpeed`:** `double?`, in millimetres per second (`print-speed`).
  - **`MediaTracking`:** a new enum, `MediaTracking`, with `Continuous`, `Gap`, `Mark` and `Web`: how the printer finds where each label starts (`media-col`'s `media-tracking`).

**`PrinterCapabilities`** gains:
- `MaxReleasePinLength`: `int?`, from `job-password-supported`; `null` where the printer takes no PIN;
- `SupportsAccountId` and `SupportsAccountingUserId`, from their `-supported` booleans;
- `BannerPages`: the values the printer lists, from `job-sheets-supported`;
- `ContentOptimizations`: from `print-content-optimize-supported`;
- `SupportsBooklet`: `true` where the printer makes booklets itself (`signature` in `imposition-template-supported`), or where Latiprimere can lay one out for every format the printer takes, as with `MaxPagesPerSheet`, and the printer prints two-sided on the short edge (see "What the audit found");
- `DarknessLevels`: `int?`, from `print-darkness-supported`, the number of steps the printer has;
- `PrintSpeeds`: `PrintSpeedRange?`, a new record of the slowest and fastest speeds in millimetres per second, from `print-speed-supported`;
- `MediaTrackings`: from `media-tracking-supported`.

**`PrintOptionKinds`** gains `ReleasePin = 1 << 21`, `AccountId = 1 << 22`, `AccountingUserId = 1 << 23`, `BannerPages = 1 << 24`, `OptimizeFor = 1 << 25`, `Booklet = 1 << 26` and `LabelSettings = 1 << 27` (darkness, speed and tracking). The two IDs have a flag each, as every other setting does (see What building found).
- They stay out of `IPrinter.AppliedOptions`' default, as `Hold` and `Resolution` did, so a printer written without them refuses a job that sets them.
- The IPP and CUPS printers include them all. Windows includes them as set out below. AppSocket includes none, as it sends only raw data.

**`PrintJobStatus`** gains, each `null` where the print system doesn't report it:
- `ImpressionsCompleted`: sides printed (`job-impressions-completed`);
- `SheetsCompleted`: sheets of paper used (`job-media-sheets-completed`);
- `ColorImpressionsCompleted` and `MonochromeImpressionsCompleted`: the sides printed in colour and in black alone, from `job-impressions-completed-col`. Its colour members are summed into the first, and `monochrome` with its two-sided form into the second; blank sides are in neither.

`PagesCompleted` keeps what it reads today, so nothing changes for those who use it (D5).

### Checks before anything is sent

- **On IPP and CUPS,** a setting the printer doesn't list is refused with `NotSupportedException` before the job is sent, naming the setting. This is how `Hold` is checked today, so an office never finds an unreleased job printed, or a job charged to no account.
- **A printer that lists nothing about a setting** is treated as not taking it.
- **The vendor key still works alone.** `ipp:job-password`, `ipp:job-sheets` and the rest, given with their typed option, are refused with `ArgumentException`, as for quality. A vendor key given alone works as before, for a printer that takes the attribute without listing it.
- **Combinations refused with `ArgumentException`:**
  - `Booklet` with `PagesPerSheet` above 1;
  - `Booklet` with `Duplex` other than `PrinterDefault` or `ShortEdge`;
  - `Booklet` with raw data, whose pages can't be seen.

### The PIN

- **The existing rule applies:** it goes only over an encrypted connection, unless the `AllowJobPasswordOverPlainIpp` options allow it, as for `ipp:job-password` today. Otherwise it is refused with `PrintException`.
- **It is sent as it is,** with `job-password-encryption` = `none` (D2). Hashing it, as PWG 5100.11 allows, would protect little: a PIN of a few digits is found from its hash at once.
- **The length is checked** against `MaxReleasePinLength`.

### Booklets

- **Who lays it out** (D3), as for pages per sheet (ADR 0083's D4):
  - **The printer,** for a PDF sent as it is to a printer that lists `signature`: `imposition-template` = `signature` and `sides` = `two-sided-short-edge` are sent.
  - **Latiprimere,** otherwise, with `SheetDocument`: raster, the Windows GDI path and the preview. A PDF to such a printer is rendered through `IPdfRasterizer`, where one is configured and the printer takes a raster format.
  - **Refused** with `NotSupportedException` where neither can be done, before anything is sent.
- **The layout:**
  - **Padding:** the pages, after page ranges, are padded with blank pages to a multiple of four.
  - **Placing:** two pages go side by side on each side of a sheet turned to landscape, each shrunk to its half as for pages per sheet. A sheet's front carries the last unplaced page and the first, and its back the second and the second-to-last, so the folded sheets read in order.
  - **Sides:** the job is two-sided on the short edge.
  - **Copies** count whole booklets, collated.
- **Other layouts stay vendor options:** binding on the right (`presentation-direction-number-up`), and folding and stapling, which are finishings the caller adds (`fold-half`, `booklet-maker`).

### Label printers

- **Not in SharpIppNext.** `print-darkness` and `print-speed` are sent as job attributes SharpIppNext doesn't model, as vendor options already are. `media-tracking` is added to the job's `media-col`, which then always goes, as a tray or a type takes it today.
- **The spike first** (OL-1) checks three things:
  - that SharpIppNext 5.0.3 can carry a member of `media-col` it doesn't model, or a `media-col` Latiprimere writes;
  - the attributes' ranges and units against PWG 5100.13, `print-speed`'s unit above all;
  - what LPrint and CUPS's label drivers list.
- **If `media-col` can't carry it,** `MediaTracking` is left out of this ADR, and the rest goes ahead.
- **The ZPL and ESC/POS builders** ([ADR 0072](0072-zpl-and-esc-pos-builders.md)) are unchanged. Their commands go as raw data, which these options don't touch.

### Windows (D1)

- **A queue doesn't apply them itself.** The DEVMODE has no field for any of them, so a queue applies them only when the job goes to the queue's IPP printer (`WindowsOptions.PrintPdfOverIpp`, [ADR 0027](0027-direct-ipp-for-windows-queues.md)), which then checks them as above.
- **A job that can't go there is refused:**
  - with a PIN, with `PrintException`, as the PIN vendor key is today;
  - with the other settings, with `NotSupportedException`, naming them.
  - So `AppliedOptions` includes them all, and the refusal comes from `WindowsPrinter` once it knows the route, as it does for `Hold` on a queue that prints directly.
- **Booklets** are laid out by Latiprimere in the GDI path on every queue, as pages per sheet are, with `dmDuplex` set to short-edge.
- **A driver's own keywords for these settings** stay `windows:feature:` vendor options, as finishings and output bins do.
- **Job counts:** `ImpressionsCompleted` is the spooler's `PagesPrinted`. Latiprimere draws one page per side of paper in the GDI path, so a page there is a side. Sheets and colour aren't reported.

### Job counts on IPP and CUPS

- **Requested** in Get-Job-Attributes and Get-Jobs, beside `job-impressions-completed`.
- **A job no longer listed keeps its counts.** It is reported with the counts read once it had finished, not none, so what a job used isn't lost when the printer forgets it. Counts read while it still printed aren't kept, as they would undercount it (see "What the audit found").
- **Watching a job:** `StatusPolling` and `WindowsStatusWatch` report a change in any count, as they do for `PagesCompleted`.
- **Which printers report them** is checked as it's built (OL-5): ippeveprinter and CUPS in the harness, and the HP in the sign-off. Many report only what CUPS or the printer counts itself, and the guide says which counts to expect from each print system.

### Everywhere else

- **The CLI** gains:
  - `--account`, `--accounting-user`, `--banner-pages`, `--optimize-for`, `--booklet`, `--darkness`, `--print-speed` and `--media-tracking`;
  - a PIN from the `LATIPRIMERE_RELEASE_PIN` environment variable, never as an argument, which would be kept in the shell's history and seen in the list of processes.
- **The demo's Print tab** offers each setting the printer lists, and its Jobs tab shows the new counts.
- **The samples and the guide** show both.
- **The vendor options guide's example** optimises for text today (ADR 0083). It moves to a setting that stays untyped, and the end-to-end scenario's check moves with it.
- **The vendor listing** leaves out the attributes now typed, as it leaves out `print-quality`.
- **`Latiprimere.Preview`** shows booklets as laid out. Banner pages are the printer's, so they aren't shown.

### Work packages

Each shown before the next:

1. **OL-1, the spike:** SharpIppNext and `media-col`, the label attributes' ranges and units, and a PIN and an account through a Windows queue's IPP route to ippeveprinter.
2. **OL-2:** the API and the office settings (PIN, accounting, banner pages, optimise for) on IPP, CUPS and Windows.
3. **OL-3:** booklets: the layout, who lays it out, the preview.
4. **OL-4:** the label settings.
5. **OL-5:** job counts.
6. **OL-6:** the CLI, the demo, the samples, the guides and the harness scenarios.

## Decisions taken with the owner

All six as recommended (owner, 2026-12-23: "Accept and start"):

- **D1, Windows:** the office settings apply on a Windows queue only through its IPP printer, and a job that can't go there is refused. Booklets are laid out by Latiprimere on every queue.
- **D2, the PIN:** sent as it is, over encrypted connections or where allowed, as today, with no hashing.
- **D3, booklets:** Latiprimere lays them out where the printer doesn't, so they work on every print system, as pages per sheet do.
- **D4, label printers:** in this ADR, after OL-1's spike, with `MediaTracking` dropped if `media-col` can't carry it.
- **D5, `PagesCompleted`:** kept as it is, with `ImpressionsCompleted` beside it.
- **D6, the names:** `ReleasePin`, `AccountId`, `AccountingUserId`, `BannerPages`, `OptimizeFor` with `ContentOptimization`, `Booklet`, `Darkness`, `PrintSpeed`, `MediaTracking`, and the counts as above.

## Consequences

- **Additive:** new members, three enums, a range record and six flags; nothing existing changes, so package validation needs no suppressions.
- **A PIN in a typed property** is easier to leak than one in a vendor option. `PrintMembers`, the tests and the review of every log message and exception are what keep it in.
- **Accounting IDs can be personal data.** Latiprimere sends them only to the printer chosen and logs only that they were set, as for the job name and user name.
- **Tests:**
  - **Abstractions:** the defaults; the bounds of each value; `ToString` with a PIN; the combinations refused; the new capabilities' defaults; `AppliedOptions`' default without the new flags.
  - **IPP and CUPS:** each attribute, sent only when set; refused when not listed; the vendor keys refused with their typed options; the PIN over plain IPP refused and allowed, with `job-password-encryption` = `none`; CUPS's `job-sheets`.
  - **Booklets:** the order for 4, 8 and 5 pages, padded; page ranges before the layout; copies as whole booklets; who lays it out, for a PDF to a printer that lists `signature`, one that doesn't, and one with no rasteriser; the preview pixel for pixel against the raster, as for pages per sheet.
  - **Label settings:** each attribute, and `media-tracking` inside `media-col` with a size and a tray.
  - **Job counts:** each count read; colour and monochrome summed from `-col`; counts kept for a job no longer listed; a change in a count seen by a watch.
  - **Windows:** each setting through the IPP route, refused without it; the PIN refused with `PrintException`; a booklet in the GDI path with `dmDuplex` short-edge; `ImpressionsCompleted` from `PagesPrinted`.
  - **The harness:** `windows.output.booklet` prints an eight-page PDF as a booklet to Microsoft Print to PDF and gets four pages. The CUPS scenarios add banner pages and an account to CUPS-PDF.
- **The sign-off** gains a PIN job released at the HP, if it takes one, a booklet, and the counts the HP reports, over IPP and through its Windows queue.

## What the spike found (2026-12-23)

OL-1, owner: "Accept and start". It used a throwaway program outside the repository, built on SharpIppNext 5.0.3, with the request it wrote decoded by a separate parser. It also read the IANA IPP registry, PWG 5100.7-2019, and the source of PAPPL and LPrint's ZPL driver. Docker wasn't running and WSL has no `ippeveprinter`, so nothing went to a printer. The Windows route was read in the code, not tried.

**`media-col` can carry `media-tracking`,** so `MediaTracking` stays (D4):
- SharpIppNext writes `media-col` into its raw request as a flat list, `begCollection`, then `memberAttrName` and value pairs, then `endCollection`. A `memberAttrName` of `media-tracking` and its keyword, put before the outer `endCollection`, are encoded as RFC 8010 says, beside `media-size` and `media-source`.
- `print-darkness` and `print-speed` go as ordinary job attributes added to the raw request, as vendor options already do.

**The label attributes:**
- **`print-speed` is in hundredths of a millimetre per second.** LPrint's ZPL driver divides it by 2540 for inches per second, and gives its range as `2540` to `12 * 2540`.
  - `PrintOptions.PrintSpeed` stays in millimetres per second, sent multiplied by 100 and rounded; it must be at least 0.01, or `ArgumentOutOfRangeException`.
  - `print-speed-supported` is `1setOf (integer | rangeOfInteger)` in the registry, not one range. So `PrinterCapabilities.PrintSpeeds` is a list of `PrintSpeedRange`, where a single speed is a range from itself to itself, in place of one `PrintSpeedRange?`.
- **`print-darkness`** is `integer(-100:100)`, as decided: LPrint adds it to `printer-darkness-configured` and clamps the result to 0 to 100.
  - `print-darkness-supported` is `integer(1:100)`, the number of steps across the whole range. PAPPL lists twice its driver's steps, as the range runs both ways: 60 for a printer with 30. `DarknessLevels` passes it on as the printer gives it.
- **`media-tracking`'s values** are `continuous`, `gap`, `mark` and `web` in PAPPL, so the enum stands. The registry's list of them wasn't read word for word.
- **PAPPL lists all three** `-supported` attributes where its driver has them, so "a printer that lists nothing is treated as not taking it" doesn't refuse an LPrint printer.
- **Not checked:** CUPS's own PPD label drivers, which take options of their own rather than these attributes. OL-4 tries them in the virtual printers' container.

**The office settings:**
- **Banner pages:** `job-sheets` has `job-start-sheet`, `job-end-sheet`, and the both-ends banner under two spellings: `job-both-sheets` (PWG 5100.7, the one SharpIppNext knows) and `job-both-sheet` (PWG 5100.3).
  - `Both` sends whichever the printer lists, `job-both-sheets` first.
  - A printer that lists `standard` but not `job-start-sheet` gets `standard` for `Start`, RFC 8011's banner before a job.
  - CUPS takes its own banner names, two of them, for the start and the end: `Start` is `standard,none`, `End` is `none,standard` and `Both` is `standard,standard`.
- **Booklets:** `imposition-template` has `booklet` as well as `signature`, and the registry marks a `signature` row as deprecated. So a printer that lists either makes booklets, and Latiprimere sends whichever it lists, `booklet` first.
- **The PIN:**
  - `job-password-supported` is `integer(0:255)`, its greatest length, 0 for none, as decided.
  - **`job-password-repertoire-configured`** (IPP WG, 2016) says which characters the printer's PIN takes, such as `iana_us-ascii_digits`. A PIN with other characters is refused with `ArgumentException` before anything is sent, so a job never waits for a PIN no one can type at the printer. SharpIppNext doesn't model it, so it is read from the raw response.
- **What the pages hold:** `print-content-optimize` takes `auto`, `graphic`, `photo`, `text` and `text-and-graphic`, as SharpIppNext models them. They match `ContentOptimization`'s members.

**Job counts:**
- **The colour split's members** are SharpIppNext's `JobCounter`: `blank`, `full-color`, `highlight-color` and `monochrome`, each with a `-two-sided` form. IANA credits them to a Xerox registration of 2015-05-05. PWG 5100.7-2019 doesn't define them.
- **Not settled from the text:** whether a `-two-sided` count is part of its one-sided one or apart from it. Summing both, as decided, would count those sides twice if they are part of it.
- **So the counts decide:**
  - if the one-sided members sum to `job-impressions-completed`, only they are summed;
  - if they match only with the two-sided ones added, all are summed;
  - if neither matches, `ColorImpressionsCompleted` and `MonochromeImpressionsCompleted` are left `null` rather than guessed.
  - Printers that report the split are checked in OL-5.

**Windows:**
- **The queue's IPP route hands a job back to the queue** whenever its IPP printer can't do what's asked (`WindowsIppMatch.FindUnsupported`) or refuses it with `NotSupportedException`. It also hands back a job that needs the spooler, such as one printed to a file.
- **So D1's refusal can't sit inside the route.** It goes after it, where `WindowsPrinter.SubmitAsync` already refuses the `ipp:job-password` key. That one check covers every way a job ends up at the queue.
- `FindUnsupported` gains the office settings, so the log says which one the IPP printer lacked.
- **A booklet** is treated as unsupported there unless the IPP printer makes booklets itself, so the queue's GDI path lays it out.
- **Not tried:** a PIN and an account through a real queue's IPP route, which needs a Windows queue on an IPP port. OL-2 tries it with the virtual printers' `ippeveprinter`.

## What building found (OL-2, 2026-12-23)

OL-2, owner: "Start OL-2". It built the API and the office settings on IPP, CUPS and Windows, with fakes; nothing went to a printer, as Docker still wasn't running.

**The API:**
- **The two IDs have a flag each,** `AccountId` and `AccountingUserId`, in place of one `Accounting`. A test requires one flag for each setting of `PrintOptions`, of the same name, so one flag for two would have broken it. The later flags move up by one.
- **`PrintOptions.MaximumJobTextLength`** is 255, the most IPP's `name(MAX)` takes. It counts bytes of UTF-8, not characters, as the printer does: 128 `é` are refused.
- **`ToString`** lists every setting in order, writing the PIN as `(set)`, and a test checks that every public property is in it, so a setting added later can't be left out.

**IPP:**
- **SharpIppNext puts the PIN in the wrong group.** Its typed `JobPassword` and `JobPasswordEncryption` are written in the job group, but PWG 5100.11 makes them operation attributes. So the PIN goes as raw operation attributes, as the `ipp:job-password` key does, and the rest go as raw job attributes. Validate-Job carries them too, so the check matches the job.
- **What the printer lists is read once in a few minutes,** in its own request, as the hold check does, and only for a job that sets one of them. The capabilities' answer carries the same attributes.
- **Refusals have a type of their own,** `OfficeSettingNotSupportedException`, a `NotSupportedException` to callers.
- **A real printer spells two values otherwise.** The HP Envy 5640's capture lists `graphics` and `text-and-graphics` where PWG 5100.7 has `graphic` and `text-and-graphic`. `Graphics` and `TextAndGraphics` send whichever the printer lists, PWG's first.
- **The PIN over plain IPP** is refused as the vendor key is, naming `PrintOptions.ReleasePin`. A PIN given both ways is refused with `ArgumentException`, as any typed setting given again as a vendor key is.
- **The vendor listing** leaves out `job-password`, `job-password-encryption`, `job-account-id`, `job-accounting-user-id`, `job-sheets` and `print-content-optimize`.

**CUPS:**
- **The captures confirm its banners are names:** CUPS-PDF, a raw queue and an IPP Everywhere queue all list `none`, `standard`, `classified` and the rest as `nameWithoutLanguage`. So they are sent as names.
- **`None` is `none,none`,** stating both banners. The reason first given here, that one value alone would leave the end banner to the queue's default, was wrong: see A-08 below.
- **`IppPrintContext.IsCups`** tells the IPP printer it is a CUPS queue, set by both of CUPS's factories.

**Windows:**
- **The IPP printer's refusal reaches the caller.** Rather than `FindUnsupported` learning the settings, `OfficeSettingNotSupportedException` is left out of the route's catch, as `VendorHoldNotSupportedException` is. A setting the IPP printer won't take is refused with its own message, naming its address. A job that can't reach it is refused after the route, as planned.
- **Capabilities** take the IPP printer's values where the queue has one. Without one, the IDs are `false` rather than unknown, as the queue can't apply them, and the rest are empty.
- **Not tried:** a PIN and an account through a real queue's IPP route. That still needs the virtual printers' container.

**For OL-6:** the vendor options example asks for `ipp:print-content-optimize` from the vendor listing, which no longer lists it. It now prints an empty line everywhere, not only on Windows. Its end-to-end check still passes, as it checks only the line's label.

## What building found (OL-3, 2026-12-23)

OL-3, owner: "Start OL-3". It built booklets on IPP, CUPS and Windows and in the preview, with fakes, and checked the preview against the raster printout with PDFium.

**The layout:**
- **Written once, beside pages per sheet.** `SheetDocument` takes a blank page as `-1` in its list of pages, so a booklet is its pages in booklet order, padded, on a `SheetLayout` of two columns read in landscape: turned a quarter on portrait paper, upright on landscape paper.
- **The order:** for each sheet, its front holds the last page not yet placed at the reader's left and the first at the right, and its back the second and the second to last. Five pages are `blank, 1, 2, blank, blank, 3, 4, 5`.
- **A side is the paper as it is fed,** so it isn't turned again: the raster encoder and the preview leave its orientation as the printer's default.
- **The preview matches the printout** pixel for pixel, for a three-page PDF and for text, as for pages per sheet.

**Who lays it out:**
- **The printer,** where it lists `booklet` or `signature` and takes the PDF as it is. SharpIppNext models `imposition-template` with both, so it goes in the typed request.
- **Latiprimere,** as raster, where it renders for the printer. Then `imposition-template` isn't sent, as `number-up` isn't.
- **CUPS:** a queue's formats aren't known, so Latiprimere doesn't render for it, and a queue that doesn't list `imposition-template` refuses a booklet. The CUPS captures list none. cups-filters may make booklets with an option of its own; that is for the container to show (see below).
- **Windows:** the queue's IPP route takes a booklet only when its printer makes them and takes the PDF; otherwise the GDI path lays it out, on every queue, with `dmDuplex` short-edge (`DMDUP_HORIZONTAL`) and the paper's own shape.

**The settings:**
- **`BookletRules`** checks a booklet alike on IPP, Windows and in the preview. It also gives a booklet's options `Duplex = ShortEdge` and `Collate = true`, so the sides and copies are right on every path without each knowing about booklets.
- **Raw data is `NotSupportedException`,** not `ArgumentException` as the Decision listed: the content can't be a booklet, as with pages per sheet, rather than the options contradicting each other.
- **`Collate = false` is refused too,** with `ArgumentException`, as copies are whole booklets.
- **`ipp:imposition-template` with `Booklet`** is refused as set twice, even when Latiprimere lays the booklet out and sends none.

**Not tried:** a booklet on a printer, through CUPS, or through a Windows queue to a real driver. The harness scenario `windows.output.booklet` is OL-6's.

## What building found (OL-4, 2026-12-23)

OL-4, owner: "Start OL-4". It built the label settings on IPP, CUPS and Windows, with fakes. A `media-col` with the tracking inside it was encoded and read back with SharpIppNext's own protocol, as a printer would read it.

**The API, against the Decision:**
- **Three flags,** `Darkness = 1 << 27`, `PrintSpeed = 1 << 28` and `MediaTracking = 1 << 29`, not one `LabelSettings`: each setting has a flag of its name, as a test requires, and as OL-2 split accounting.
- **`MediaTracking` has `PrinterDefault`,** as 0 and the default, and `PrintOptions.MediaTracking` is the enum, not a nullable one, as `BannerPages` and `OptimizeFor` are.
- **`PrintSpeed` runs from `MinimumPrintSpeed`, 0.01, to `MaximumPrintSpeed`, 10,000 millimetres per second.** The upper bound keeps the hundredths inside an IPP integer; NaN and infinity are refused too. `MinimumDarkness` and `MaximumDarkness` are -100 and 100.
- **`PrintSpeedRange`** has `MinMillimetersPerSecond`, `MaxMillimetersPerSecond` and `Contains`, as `MediaSizeRange` does. `Contains` allows half a hundredth either side, as a speed is sent rounded to hundredths.

**On IPP and CUPS:**
- **`IppLabelSettings`** reads the three `-supported` attributes from their encoded form, as SharpIppNext models none. It goes inside `IppOfficeSettings`, so a job's check, refusal and attributes come from the one read OL-2 added, kept a few minutes.
- **`media-tracking` is a member of `media-col`.** `IppVendorAttributes` gains `MediaColMembers`, which the adapter puts before the end of the job's `media-col`, after any collection inside it such as `media-size`, or in a `media-col` of its own if the job sends none. A job that sets the tracking always sends `media-col`, as a tray or a type does.
- **Capabilities** read the label attributes from the job template answer the vendor options are read from, which now names them, so no request is added. `print-darkness`, `print-speed` and `media-tracking` are no longer vendor options.
- **A vendor key with its setting** is refused as set twice, for `ipp:print-darkness` and `ipp:print-speed`. `media-tracking` has no vendor key of its own: `ipp:media-col` is refused already whenever the job sends `media-col`.

**On Windows:** a job routed to the queue's IPP printer is checked and sent by `IppPrinter`, as for accounts, and the queue refuses the settings without one. Its capabilities read the label attributes from the IPP printer with one more cached request, as the route's query is of typed attributes; a printer that can't be asked then lists none.

**Not tried:** LPrint or a label printer, and CUPS's own PPD label drivers, which take options of their own and would refuse these as not listed. Both need the virtual printers' container.

## What building found (OL-5, 2026-12-23)

OL-5, owner: "Start OL-5". It built the job counts on IPP, CUPS and Windows, with fakes. A Get-Job-Attributes answer with `job-impressions-completed-col` was encoded with SharpIppNext's protocol and read back through the adapter.

**On IPP and CUPS:**
- **SharpIppNext models every count,** `JobMediaSheetsCompleted` and `JobImpressionsCompletedCol` as a `JobCounter` among them, and reads them from the raw answer the adapter already takes. So nothing is read by hand.
- **The colour split, refined:** a split with no `-two-sided` member has nothing to tell apart, so its one-sided members are used even where they don't sum to the total, as a printer may leave out blank sides. Where there are two-sided members, the reading that sums to the total, blank sides included, is used. With neither, or no total, the split is `null`, as decided. A split of blank sides alone gives none.
- **A forgotten job keeps its counts:** `IppPrintJob` remembers the status it last read, and the no-longer-listed and printer-gone statuses take its counts.

**On Windows,** beyond the Decision:
- `ImpressionsCompleted` is `PagesPrinted`, as decided.
- **A job that leaves the queue keeps its counts too.** The spooler removes a job once it prints, so without this its counts would almost never be seen. `WindowsPrintJob` remembers them as `IppPrintJob` does.

**Not tried:** which printers report the counts. No capture in the repository has `job-media-sheets-completed` or the split; ippeveprinter and CUPS need the virtual printers' container, and the HP is for the sign-off. The guide's table of which counts each print system gives waits on that, in OL-6.

## What building found (OL-6, 2026-12-23)

OL-6, owner: "Start OL-6". It brought the settings and counts to the CLI, the demo, the Examples, the guides and the harness.

**A bug from OL-2 and OL-3, found by the CLI's scenario:**
- **`GetCapabilitiesAsync` on IPP never asked for the office settings or booklets.** `MaxReleasePinLength`, `SupportsAccountId`, `SupportsAccountingUserId`, `BannerPages` and `ContentOptimizations` are read from the capability request's answer, but their attributes, and `imposition-template-supported`, were only in the job-control request. A real printer answers only what is asked, so it reported none of them, and `SupportsBooklet` came only from whether Latiprimere could lay a booklet out.
- **The unit tests missed it** because their fake client answers every attribute whatever is asked. The scripted printer in the harness answers as a printer does, and the CLI's `caps` showed the settings as not reported.
- **Fixed** by asking for them in `IppRequestedAttributes.CapabilityAttributes`, with a test that each attribute these capabilities are read from is asked for. Checks before a job is sent were right throughout, as they use the job-control request.

**An end-to-end scenario OL-2 broke:** `ipp.vendor-options.listed-and-sent` read `ipp:print-content-optimize` from the vendor options, which OL-2 took out. The end-to-end scenarios run only on request, so the full suite didn't show it. It, the vendor options example and its guide now use `ipp:print-rendering-intent`, which the HP lists with `perceptual` and has no typed option.

**Where it differs from the plan:**
- **The Examples can't reach the scripted printer,** as they find printers only by discovery and the print systems, so their scenario for the charged job and the booklet runs against the CUPS container.
- **No eight-page booklet:** `windows.output.booklet` prints the three-page test document, padded to four. Microsoft Print to PDF writes each side as an A4 page in portrait, the paper's own shape, with the two pages turned side by side on it, as for pages per sheet. The front, which holds the blank page, has about half the back's ink, which shows the order.
- **The CLI's `caps` column** is six characters wider, as several labels, old ones among them, ran into their values.

**Not tried:** the CUPS scenarios (`cups.output.banner-and-account` and `samples.examples.charged-and-booklet`), which need the virtual printers' container, so Docker, and every setting on a real printer. Which counts printers report is still untried, so the guide's table says where each count is read from, not which printers give it.

**Tried later against the container** (2026-12-23, with ADR 0085's CO-6): `samples.examples.charged-and-booklet` passed. `cups.output.banner-and-account` failed: CUPS added the start banner and counted four impressions, but CUPS runs the banner through the backend apart from the document, and CUPS-PDF wrote only the banner into the job's file, one page. The scenario now checks the four impressions CUPS reports, read through `PrintJobStatus.ImpressionsCompleted`, and that CUPS-PDF's file is the banner page; it passes. CUPS-PDF lists all four banner choices, and reports nothing on accounts, so the job is sent no account.

## What the audit found (2026-12-23)

The adversarial review of the uncommitted work found that a booklet was offered to, and sent to, printers that print one side only (A-01). `SupportsBooklet` was `true` wherever Latiprimere could render raster, and for every Windows queue. A booklet printed on a one-sided printer comes out with each side on a sheet of its own, which can't be folded, and uses twice the paper.

- **The rule:** Latiprimere lays a booklet out only for a printer that prints two-sided on the short edge. A printer that makes booklets itself is trusted with its own sides.
- **IPP:** `SupportsBooklet` also needs `two-sided-short-edge` in `sides-supported`. A booklet Latiprimere would lay out for a printer that doesn't list it is refused with `NotSupportedException` before anything is rendered. `sides-supported` is read with the sheet attributes.
- **Windows:** `SupportsBooklet` follows the driver's `DC_DUPLEX`, or the queue's IPP printer making booklets. A booklet for a queue that can't print two-sided is refused with `NotSupportedException` before the driver is given it. The exception is a booklet written to `OutputFile`, such as Microsoft Print to PDF's, which holds the sides to print two-sided later. Latiprimere can't tell a virtual queue from a real one, so the file is the test.
- **On this machine:** Microsoft Print to PDF, the XPS Document Writer and a Zebra ZD421 label printer all report one-sided printing, and all three said "Booklets: yes" before the fix.

It also found that a forgotten job kept the counts of whichever read came last (A-02). On Windows that is usually a read made while the job was still printing, as the spooler removes a job as soon as it has printed. A six-page job read at two pages then reported `Completed` with two pages used, which would undercharge it.

- **The rule:** a job the printer or spooler no longer lists keeps its counts only when the last read was itself final (`Completed`, `Canceled` or `Aborted`). Otherwise it reports none, as what it used isn't known.
- **What that costs:** on Windows the final counts are often unknown, as the spooler keeps a printed job only briefly, or until it is removed when "Keep printed documents" is off. A count that might be wrong is worse than none for charging. A count read after the last page printed (`PagesPrinted == TotalPages`) was considered and not used, as how the spooler counts copies the driver prints hasn't been tried.
- **The OL-5 tests had it backwards:** both tested a read made mid-print and expected its counts kept. They now expect none, beside new tests for a final read, which keeps them.

The colour split broke its own documented rule (A-03). `ColorImpressionsCompleted` was to be `null` where the split doesn't add up to `ImpressionsCompleted`, but the total was checked only when the printer gave two-sided counts. A colour count of 3 and a black count of 4 were reported beside a total of 10, and negative counts passed through.

- **The rule:** the split is given where its counts, blank sides included, add up to the total. Without two-sided counts and with no total, there is only one reading, and it is given. A negative count gives no split.
- **The OL-5 test had it backwards again:** its first case expected 3 and 4 against a total of 10. It now expects none, beside cases that add up, have no total, or have a negative count.

`ReleasePin`, `AccountId` and `AccountingUserId` took control characters (A-04). A PIN with a NUL or a tab, which no panel can type, would keep its job waiting for good, and a line break or escape sequence in an account would reach the printer's logs and web pages. Each is now refused with `ArgumentException` when it is set, whatever the printer lists, naming the setting and never repeating its text. Printable text in any script is kept.

`BannerPages`, `OptimizeFor` and `MediaTracking` took values their enums don't define, such as `(MediaTracking)99` (A-05). An undefined `MediaTracking` made the job send an empty `media-col`, in place of the simpler `media` keyword, and the other two were refused by the printer as not supported, naming a value the caller never meant. Each now refuses an undefined value with `ArgumentOutOfRangeException` when it is set. The older enum options now do the same; see below.

`PrintSpeedRange.Contains` and the job's check disagreed at the ends of a range (A-06). `Contains` allowed half a hundredth either side, while the job rounded the speed to the hundredths it sends and checked those, so 200.005 mm/s passed `Contains` on a printer listing up to 20000 hundredths, then was refused as 20001. `Contains` now rounds the speed and the range's ends to hundredths, halves away from zero, as the speed is sent, and the job's check uses `Contains` on the ranges `PrintSpeeds` lists. A test checks every thousandth around the ends of two ranges, and the two always agree.

A printer that listed its speeds from 0, such as `print-speed-supported` 0 to 20000, had the range dropped, so every speed was refused as not supported and `PrintSpeeds` was empty (A-07). It is now kept, from one hundredth, the slowest speed Latiprimere can send. A range with no speed above zero is still dropped. No captured printer lists one from 0, so this guards against what the standard allows rather than a printer seen.

The reason recorded for sending CUPS `none,none` was wrong (A-08). CUPS's scheduler doesn't fill in the end banner when given one `job-sheets` value: `add_job` takes the queue's `job-sheets-default` only when the attribute is missing and keeps a single value as sent, and `cupsdTimeoutJob` adds an end banner only for a second value. So `none` alone already means no banners. Sending both is still right, and stays, as it states each banner; only the code comment and the OL-2 finding above are corrected. This is read from CUPS's source, not tried against a running `cupsd`.

On Windows the capabilities said yes to settings that some of a queue's jobs couldn't use (S-01, confirmed by a probe). `SupportsAccountId` and the rest come from the queue's IPP printer, but a job goes to it only when nothing else keeps it off. Raw data, `OutputFile`, an `InputTray` or a `windows:` option need the queue, and so does a `Hold`, `Priority`, `Booklet`, pages per sheet or `ColorMode.Auto` the printer can't do, or a raster job it can't take. Such a job with an account was refused naming only the account, and the message said to turn on `PrintPdfOverIpp` and make sure the printer could be reached, when both were already true.

- **The refusal now says why:** for an account, banner, "optimise for", label setting or PIN, it names the setting or data that kept the job off the IPP printer, or gives the printer's raster refusal. Where there is no IPP printer, the old advice stays.
- **The capabilities keep saying yes,** as the setting works for most jobs, and their remarks and the guides say on Windows it holds only for jobs that go to the IPP printer. Sending such a job to the IPP printer anyway was rejected: it would silently drop the hold or the tray.
- **No lookup for jobs the queue prints:** what kept the job off is worked out only as it is refused, so a job printed to a file doesn't wait for the IPP printer to be found.

Two status reads of a job at once could lose its final counts (S-02, confirmed by probes on IPP and Windows). Each read stored its status as the one a forgotten job's counts come from, and the one answered last won. A watch's read asked while the job printed, but answered after the application's read of it finished, replaced the finished read, so the job, once forgotten, reported no counts.

- **Not by timestamp:** keeping the read with the later `Timestamp`, as the audit first suggested, would not work. A timestamp is taken when the answer is read, so the stale read answered last has the later one.
- **A finished read is kept against a running one,** by a compare-exchange: a job doesn't go back from finished except by a restart.
- **A restart starts a new run:** each read is kept only if no restart came while it was asked, and a restart keeps no read. So neither a read answered after the restart nor the run before's counts are taken for the new run's. Before, a job restarted and forgotten before it was read again reported the first run's counts as final.

A CUPS queue reached as a plain IPP printer refused `End` and `Both` banners (S-03, confirmed with the CUPS-PDF capture served by the fake printer). Only CUPS's own factories said a queue was CUPS's, so one reached at `ipp://host:631/printers/x`, or by a Windows queue's IPP route, was treated as an IPP printer: it was looked for PWG's `job-end-sheet` and `job-both-sheet`, which CUPS doesn't list. `None` and `Start` worked, as one keyword each.

- **Known by `printer-type`:** CUPS lists its own `printer-type`, and the three CUPS captures have it while `ippeveprinter`'s doesn't. Banner names listed as names, first suggested, would not tell them apart: `ippeveprinter` lists its banners as names too.
- **Read raw:** SharpIppNext's typed printer attributes can't carry `printer-type`, so it is asked for with the raw office settings checked before a job, and with the raw vendor options the capabilities already read. A Windows queue's capabilities now come from its IPP printer's raw office answer, the one its jobs are checked against, which it already read for the label settings; so no request is added.
- **For banners only:** the rest of `IppPrintContext.IsCups` is unchanged.

The older enum options now refuse undefined values too, so `PrintOptions` treats them all alike. `Quality`, `Duplex`, `Orientation`, `ColorMode` and `Scaling` throw `ArgumentOutOfRangeException` for a value their enum doesn't define, as they are set, and `Finishings` for a list holding one. Before, the IPP mapper sent nothing for such a value, so the job printed with the printer's default; an undefined finishing was refused only as the job was sent. This breaks code that set one, which is accepted while Latiprimere is in preview. The options types that already refused them, `CupsOptions.Encryption`, `WindowsOptions.PdfRendering` and the ZPL and ESC/POS builders, are unchanged. Types Latiprimere fills in itself, such as `PrinterCapabilities` and `PrintJobStatus`, aren't checked: callers read them, and a print system may report a value a later enum would name.
