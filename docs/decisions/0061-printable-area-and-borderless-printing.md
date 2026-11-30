# 0061: Printable area and borderless printing

- Status: Accepted (owner, 2026-11-29: "Accept ADR 0061", after agreeing the plan's four decisions: "margins per paper size", Windows margins read with the capabilities, borderless refused where the printer can't, and into 1.0). Amended the same day, after the Windows timing (owner: "One size when asked"): Windows reads one size's margins when asked, through `IPrinter.GetPrintableAreaAsync`, not every paper's with the capabilities. Amended again after the check on the HP (owner: "Own request, higher cap"): `media-col-database` is read in a request of its own, allowed more attributes. Amended a third time after the pull request's review (owner: "Yes, start"): sizes matched to half a millimetre, refused margins requests survived, margins checked against the paper, and margins kept a few minutes on Windows and for one size over IPP
- Date: 2026-11-29

## Context

[plan.md](../plan.md)'s tier 1, item 3: where on each paper size a printer can print, and whether it can print to the edge. Items 1 and 2 of the tier were built in P4-10 ([ADR 0056](0056-typed-options-before-1-0.md)). The Documents companion ([ADR 0053](0053-document-generation-companion.md)) needs this for its layouts, and so does any application that lays out its own pages.

What Latiprimere has today:

- **IPP and CUPS:** `IppCapabilitiesMapper` reads paper sizes from `media-supported` only. Margins are in `media-col-database`, one entry for each size the printer takes, with its margins and sometimes its tray and paper type, and in the four `media-*-margin-supported` attributes, which list margins for the printer as a whole. SharpIppNext 5.0.3 already models all five. CUPS printers go through `IppPrinter`, so they read the same attributes. CUPS takes a PPD queue's margins from its `ImageableArea`.
- **Sending borderless over IPP** is `media-col` with all four `media-*-margin` members set to 0. `IppJobTemplateMapper.ToMediaCol` already builds `media-col` for a tray, a paper type or a custom size.
- **Windows:** `GdiRasterPrinter` reads the unprintable offsets of the sheet it is printing, through `GetDeviceCaps`, to place each page (its internal `PrintableArea` struct). The capabilities don't report them. Print Schema has a `psk:PageBorderless` feature, which the Print Ticket merger from [ADR 0031](0031-windows-print-tickets.md) can set. Some drivers, HP's among them, offer borderless as a paper of its own, such as "10x15 cm (borderless)".
- **Latiprimere's own layouts use fixed margins:**
  - text: half an inch ([ADR 0048](0048-printing-plain-text.md));
  - images scaled to `Fit`: 5 mm ([ADR 0047](0047-printing-images.md));
  - the test page: three-quarters of an inch, with lines a quarter of an inch from each edge ([ADR 0059](0059-identify-test-page-and-printer-details.md));
  - PDFs rendered to raster: the whole paper, so a printer that can't print to the edge clips what is there ([ADR 0034](0034-raster-encoders.md)).
- **`MediaSize` stays only a size** (Phase 4's decision D16): margins and borderless sit beside it, so how two sizes compare never changes.

## Decision

### Public API (additive)

- **`PageMargins`:** a record, `TopMillimeters`, `BottomMillimeters`, `LeftMillimeters` and `RightMillimeters`, with the paper in portrait, as `MediaSize`'s dimensions are. `PageMargins.None` is all four at zero.
- **`PrintableArea`:** a record for one paper size:
  - `Size`: the `MediaSize`, as `PrinterCapabilities.MediaSizes` lists it;
  - `Margins`: what the printer keeps clear on that size when the job isn't borderless;
  - `CanPrintBorderless`: whether the printer can print that size to the edge.
- **`PrinterCapabilities.PrintableAreas`:** a list of them, one per listed size at most. Empty if the print system didn't say, as the other lists are, and on Windows, which reads one size at a time (below). A size the printer lists without margins has no entry.
- **`PrinterCapabilities.FindPrintableArea(MediaSize size)`:** the entry for a size, matched by `MediaSize.Name`, or `null`. Records compare `MediaSize`s by every property, display name included, so a lookup saves every caller from doing it.
- **`IPrinter.GetPrintableAreaAsync(MediaSize size, CancellationToken cancellationToken = default)`:** one size's printable area, or `null` if the printer doesn't say. Its default implementation reads the capabilities and calls `FindPrintableArea`, so other `IPrinter` classes keep compiling and answer from their capabilities ([ADR 0044](0044-room-to-grow-after-1-0.md)). IPP and CUPS answer from the margins request alone, kept five minutes (amended). Windows reads the size from the driver. The catalog's printer forwards it.
- **`PrintOptions.Borderless`:** `bool`, `false` by default. The job prints to the edge of the paper it prints on: `MediaSize` if set, or the printer's default.
- **`PrintOptionKinds.Borderless`** (`1 << 16`), in `IPrinter.AppliedOptions` for every adapter that applies it.
- **The internal `Latiprimere.Windows.Gdi.PrintableArea` is renamed `DeviceGeometry`,** so the two aren't confused.

Custom sizes and ranges (`MediaSizeRange`) have no entries. A printer may give margins for its custom ranges in `media-col-database`; they can be added to `MediaSizeRange` later if real printers need them.

### Borderless the printer can't do (decision 3)

- **Refused, with `NotSupportedException` naming the size,** as a size the printer doesn't list is today. Nothing is sent.
- **Refused only when the printer has said it can't:** its capabilities list the size's printable area with `CanPrintBorderless` false. When the printer hasn't said, the job is sent, and the printer decides, through Validate-Job ([ADR 0033](0033-validate-job.md)) where it takes it.
- **A print system that can't send it at all** leaves `Borderless` out of `AppliedOptions`, and the catalog's printer refuses it, as for other options ([ADR 0055](0055-catalog-printers.md)).
- **Raw data:** `Borderless` is treated as `MediaSize` is for raw data on each print system today.

### IPP and CUPS

- **Read in a request of its own** (amended): `media-col-database`, the four `media-*-margin-supported` attributes and `media-supported`, after the capabilities and vendor options, as some printers take one connection at a time.
  - **A larger answer:** that request alone goes through a SharpIppNext client allowed 100,000 attributes, twenty times its usual 5,000. Its limit on bytes, 10 MiB, is unchanged, and still bounds what is read. Every other request keeps ADR 0058's limits.
  - **Too large even so, unreadable, or refused** with an IPP client error: the four `media-*-margin-supported` attributes are asked for alone, with the usual limits, and a warning is logged. A printer that refuses that too is taken to give no margins, kept as an answer would be, and logged. A refusal for authentication isn't taken as one: the job would meet it too.
  - **The capabilities don't fail for them** (amended): margins that can't be read, for any reason, leave `PrintableAreas` empty and are logged, as vendor options are. A borderless job to a printer that can't be reached for them still fails.
  - **Kept for five minutes,** as the default paper is, for borderless jobs, documents laid out here and `GetPrintableAreaAsync`. Reading the capabilities always asks afresh.
- **From `media-col-database`:**
  - each entry is matched to a size in `media-supported` by its dimensions, to half a millimetre each way, as CUPS's `pwgMediaForSize` matches a size to its name (amended: it was a hundredth, which missed a PPD queue's A4, listed in whole points as 209.90 by 297.04 mm). An entry goes only to the listed sizes nearest it, so of two sizes close together each keeps its own. Entries for sizes that aren't listed, and entries with ranges for custom sizes, are skipped;
  - a size listed more than once, once per tray or paper type, gets one entry;
  - `Margins` is the **largest** margin on each side among its entries that aren't all zero, so content inside them prints whichever tray or paper type is used;
  - `CanPrintBorderless` is true when any of its entries has all four margins at zero.
- **Without `media-col-database`:** one set from `media-*-margin-supported` for every listed size. The largest value on each side is the margin, and `CanPrintBorderless` is true when all four lists include 0. The documentation says this is the printer's general answer, not one for each size.
- **Send:** `Borderless` puts the paper into `media-col`, as a tray or paper type does today, with all four `media-*-margin` members at 0. With no `MediaSize`, the default size from `media-default` goes with it, as `media-col` needs a size for the margins to mean anything.
- **CUPS:** CUPS is expected to list a PPD queue's borderless sizes as entries with zero margins, and to choose them when sent zero margins. The build checks both against the container's queues. If CUPS behaves otherwise, this ADR is amended before going on.

### Windows (decision 2, amended)

- **Read when asked:** `GetPrintableAreaAsync` opens one information context (`CreateICW`, new to `GdiNative`) for the size, from the driver's default DEVMODE with the paper and portrait set. The paper is chosen as a job's is: a paper the driver lists, by its PWG name, or a custom size within the driver's range, by its dimensions. A size it would refuse for a job gives `null`.
- **The margins:** `GetDeviceCaps` gives each side: the left and top from `PHYSICALOFFSETX` and `PHYSICALOFFSETY`, the right and bottom from `PHYSICALWIDTH` and `PHYSICALHEIGHT` less `HORZRES`, `VERTRES` and the offsets, converted with `LOGPIXELSX` and `LOGPIXELSY`.
- **The cost:** one context, at most about 190 ms in the timing below, and one Print Capabilities read, under 80 ms.
- **Not in the capabilities:** `PrintableAreas` stays empty on Windows, so reading capabilities costs what it does today. Its documentation points to `GetPrintableAreaAsync`.
- **A context that can't be opened** is logged, and gives `null`.
- **Kept for five minutes** (amended): each paper's margins, by the driver's paper or a custom size's dimensions, so a run of image or text jobs, `GetPrintableAreaAsync` and borderless checks open one context a paper between them. A job's capabilities are read once for both its default paper and its margins.
- **`CanPrintBorderless`** is true when the paper's margins are all zero, or when the driver's Print Capabilities list `psk:PageBorderless` with `psk:Borderless`.
- **Send:** `psk:PageBorderless` set to `psk:Borderless` in the merged Print Ticket, where the driver lists it. A paper whose margins are all zero needs nothing. Otherwise the job is refused as above.
- **A queue routed over IPP** ([ADR 0027](0027-direct-ipp-for-windows-queues.md)): `GetPrintableAreaAsync` answers for the driver, as the capabilities do. A job that goes over IPP is checked against, and sent as, its IPP printer's borderless.

### Latiprimere's own layouts

- **Text, and images placed on a page as a PDF,** keep, on each side, the larger of their own margin and the printer's for that size, where the printer gives it, as `GetPrintableAreaAsync` would.
- **Borderless images:** `Fill` covers the whole paper, as now, and the printer prints it to the edge. `Fit` fits the whole paper, with no 5 mm margin.
- **Borderless text** keeps its half-inch margins: text at the paper's edge isn't wanted.
- **Margins that leave no room** (amended): a printer's margins for a size are ignored, and logged, when any is negative or not a number, or two opposite ones add up to the paper's width or height or more. The size then has no printable area, on every print system. As a second guard, a layout never gives one margin more than 45% of the page, so a line always holds some characters.
- **The test page** keeps its lines a quarter of an inch from each edge, as they check what really prints, and now also shows the margins the printer reports for the paper, so the two can be compared.
- **PDFs rendered to raster, and the Windows PDF path,** are unchanged: pages are fitted to the whole paper, as ADR 0034 decided.

### Tests

- **Abstractions:** the records, the lookup by name, and the option and its kind.
- **IPP:** the scripted printer gains a `media-col-database`, with repeated sizes, borderless entries and sizes it doesn't list, and printers with only `media-*-margin-supported`, or neither. Its captured `media-col` checks what borderless jobs send. Refusals for sizes that can't print borderless.
- **CUPS:** the container's `ippeveprinter` and its PPD queues, in CI. Which of them list borderless sizes is checked first; one that does is configured if none do.
- **Windows:** one size's reading through the fake spooler, listed and custom sizes and refused ones, and Microsoft Print to PDF for real. Borderless checked through the merged Print Ticket.
- **Layouts:** text, images and the test page within the printer's margins, and borderless images to the edge.
- **Harness scenarios** for each print system, and `windows-queue-report` showing each paper's margins, where the time it takes doesn't matter.
- **The sign-off** gains a borderless photo, 10x15 cm, on the HP, over IPP and through its Windows queue, and the test page's reported margins against where its edge lines print.

## Consequences

- **Applications can lay out pages to what each printer prints,** and print photos to the edge where the printer can, the same way on every print system.
- **New public API,** in PublicAPI.Unshipped.txt: `PageMargins`, `PrintableArea`, `PrinterCapabilities.PrintableAreas` and `FindPrintableArea`, `IPrinter.GetPrintableAreaAsync`, `PrintOptions.Borderless` and `PrintOptionKinds.Borderless`.
- **In 1.0** (decision 4), with the other pull requests into `main` before the completed licence. The sign-off grows by the checks above.
- **Reading capabilities over IPP takes one request more,** for the margins, which may be large: the HP's `media-col-database` has 260 entries. One request in the code is allowed past SharpIppNext's limit on attributes, never past its limit on bytes. `SharpIppResponseLimitTests` keeps both tested.
- **Reading capabilities on Windows costs what it did.** One size's margins cost one information context when asked.
- **Two ways to ask:** on IPP and CUPS the list and the member agree; on Windows only the member answers. The documentation says to call the member when a layout needs one size.
- **Not done:**
  - margins for custom size ranges in the capabilities (Windows answers for one custom size when asked);
  - a driver's own borderless paper of the same size, which neither driver timed has;
  - margins for each tray or paper type, rather than the largest of them;
  - fitting PDFs rendered to raster within the printer's margins, which ADR 0034 left for later and still does.

## Outcome of the Windows timing (2026-11-29)

The first step of the build, as decision 2 required. Each paper was read from the driver's default DEVMODE with the paper and portrait set, three runs each, on the owner's Windows 11 machine:

| Queue | Papers | One information context a paper | One context, `ResetDC` a paper | Print Capabilities a paper, with a ticket for it |
|---|---|---|---|---|
| Microsoft Print to PDF | 54 | 8.0 s (about 150 ms each) | 7.3 s | 2.0 s |
| HP ENVY 5540, Microsoft's PCL3 class driver | 22 | 0.8 s | 0.6 s | 0.5 s |
| Canon TS7500i, Canon's driver | 30 | 1.2 s | 2.0 s | 2.0 s |

- **The limit of a second is passed** on Microsoft Print to PDF by every way of reading, and on the Canon by all but the first. So, as the decision said, the build stops here, and the owner chooses between reading with the capabilities anyway and the alternative: a member that reads one size when asked.
- **The cost is the driver's,** not the way of asking: reusing one context with `ResetDC` saves little, and Print Capabilities a paper is no better on the Canon.
- **One size is cheap:** 30 to 190 ms for one context, at most.
- **The margins are as expected:**
  - Microsoft Print to PDF: none on every paper but Super B, which has 4.4 mm at the bottom;
  - the HP: 3.3 mm on each side, with 16 mm at the bottom of most sizes, and 16.5 mm at the top and bottom of envelopes;
  - the Canon: 3 to 5 mm, more on envelopes. Its sizes marked "(Scaled)" report a lower resolution, but the same margins.
- **Borderless:**
  - neither driver lists a borderless paper of its own;
  - Print Capabilities, read once in 19 to 75 ms, list `psk:PageBorderless` with `psk:Borderless` for the Canon only. So `CanPrintBorderless` can be read cheaply, whichever way the margins are;
  - **a paper whose margins are all zero,** as on Microsoft Print to PDF, can print to the edge anyway. Its entry has `Margins` `None` and `CanPrintBorderless` true.
- **Chosen** (owner: "One size when asked"): the member that reads one size, as decision 2 now says.

## Outcome of the check on the HP over IPP (2026-11-29)

Read-only, against the HP ENVY 5540 at its IPP address, with nothing printed:

- **`media-col-database` went past SharpIppNext's limit:** with it in the capabilities request, SharpIppNext stopped at "Maximum attribute limit of 5000 exceeded", and the capabilities couldn't be read at all. With the limit raised in a probe outside the repository, the database held 260 entries: 24 sizes, each for 3 trays (`main`, `photo`, `auto`) and 4 kinds of paper.
- **The fallback alone would be wrong for most sizes:** `media-*-margin-supported` lists 0 and 2.96 mm on every side, so every size would be offered borderless. The database offers it for 11 of the 24, and not on envelopes.
- **So the database is read in a request of its own, allowed more attributes** (owner: "Own request, higher cap"). With that, the capabilities list all 24 sizes at 2.96 mm, and borderless on the same 11.
- **Validate-Job, with a borderless `media-col`:**
  - A4: `successful-ok`;
  - a DL envelope: `successful-ok-ignored-or-substituted-attributes`, so the printer reads the zero margins and would quietly print with margins. Refusing such a job here, before it is sent, is what tells the caller.

## Amendment after the pull request's review (2026-11-29)

The review of the pull request found six issues. The owner accepted the plan for the first five (owner: "Yes, start"). The sections above now say:

1. **A PPD queue's metric sizes had no margins.** CUPS lists a PPD's sizes in whole points, so A4 is 20990 by 29704 hundredths, and the match allowed one hundredth. It now allows 50, half a millimetre, as CUPS does. CUPS's source says why it uses half a millimetre, not Adobe's 5 points: many international sizes are very close together. Checked on the container: the CUPS-PDF queue's A4 now has an area.
2. **A refused margins request failed the capabilities.** It now falls back, then gives no areas, as vendor options do.
3. **Margins weren't checked against the paper.** They are now, on IPP and Windows, with a cap in the layouts.
4. **Windows opened a context for every image or text job.** The margins are now kept five minutes for each paper.
5. **`GetPrintableAreaAsync` over IPP read all the capabilities,** three requests. It now reads the margins request alone, which carries `media-supported` so custom sizes still give `null`, kept five minutes.

The sixth, cupsd once stuck at full CPU in the test container, came from neither this feature nor Latiprimere. It was a bug in Debian Bookworm's libcups 2.4.2: a signal during a TLS read, in practice `SIGCHLD` from a CUPS-PDF job's filters, leaves `errno` at `EINTR`, and cupsd retries the read forever. CUPS 2.4.17 fixed it. The test image now patches the library's two checks at build time (owner: "Patch libcups in image"); see `tools/virtual-printers/patch-libcups.sh` and its README.
