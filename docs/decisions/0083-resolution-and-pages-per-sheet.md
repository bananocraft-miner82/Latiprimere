# 0083: Resolution and pages per sheet as typed options

- Status: Accepted
- Date: 2026-12-17

## Context

[plan.md](../plan.md)'s tier 2, item 6: settings that today only vendor options reach, typed so they work the same on every print system. [ADR 0056](0056-typed-options-before-1-0.md) typed quality, finishings, output bin and media type in P4-10. Resolution and pages per sheet were left for later, and are what remains of the item.

Owner, 2026-12-17: "Let's start with a plan for item 6", then, to the plan's questions: "For question 1, let resolution win - but add a configuration option so that this can be overridden by the package consumer. For 5, any count. For the rest, use recommendations."

What exists today:
- **IPP and CUPS:** both reach the printer only as vendor options, `ipp:printer-resolution` and `ipp:number-up` ([ADR 0032](0032-vendor-options-in-capabilities.md)). SharpIppNext 5.0.3 models `printer-resolution` and `number-up`, with their `-supported` and `-default` attributes.
- **Raster:** `RasterJobPlanner` chooses the resolution itself, from the printer's default and `IppNetworkOptions.MaxRenderDpi`. Nothing places several pages on a sheet.
- **Windows:** the DEVMODE has `dmPrintQuality` and `dmYResolution`. `dmPrintQuality` holds either a quality, as a negative `DMRES_*` value, or the resolution across, as a positive number of dots per inch, so quality and resolution can't both be sent. Pages per sheet reach the driver only through its Print Capabilities, as `windows:feature:psk:DocumentNUp`, where the driver lists it.
- **Layout:** `Latiprimere.Ipp` lays out text and images, and its internals are visible to `Latiprimere.Windows` and `Latiprimere.Preview`, so placing pages on a sheet can be written once for all three.

## Decision

### Public API

- **`PrintResolution`,** a record struct of `Across` and `Down`, in dots per inch, both at least 1. Most printers use the same each way; some list 600 by 1200. `ToString` writes `600` or `600x1200`. `PrintResolution.Symmetric(dpi)` makes one the same each way.
- **`PrintOptions`** gains:
  - `Resolution`: `PrintResolution?`, `null`, the default, for the printer's default;
  - `PagesPerSheet`: `int`, default 1, from 1 to `PrintOptions.MaximumPagesPerSheet`, 100, or `ArgumentOutOfRangeException`. Any count is allowed (D5), not only those printers usually list.
- **`PrinterCapabilities`** gains:
  - `Resolutions` and `DefaultResolution`;
  - `PagesPerSheet`: the counts the printer places itself, from `number-up-supported`, a range expanded to its counts;
  - `MaxPagesPerSheet`: `int?`, where Latiprimere places the pages itself for every format the printer takes, any count from 1 to this, which is `PrintOptions.MaximumPagesPerSheet`; `null` where it doesn't.
- **`PrintOptionKinds`** gains `Resolution = 1 << 19` and `PagesPerSheet = 1 << 20`. They stay out of `IPrinter.AppliedOptions`' default, as `Hold` and `Priority` did ([ADR 0077](0077-holding-releasing-and-restarting-jobs.md)), so a printer written without them refuses a job that sets them. The IPP, CUPS and Windows printers override it to include them; AppSocket's doesn't, as it sends only raw data.
- **Resolution is in dots per inch only** (D6). A printer that reports dots per centimetre has them converted, rounded to the nearest dot per inch, when its capabilities are read.

### Placing pages on a sheet

One layout in `Latiprimere.Ipp`, used by raster, the Windows GDI path and `Latiprimere.Preview`, so a preview shows what will print:

- **The grid:** for a count of n, every grid of columns and rows with at least n cells and no empty row, with the pages upright or turned a quarter, is tried; the one giving the largest pages wins, then the one with fewest empty cells, then the upright one. This gives the usual layouts without listing them: two per sheet side by side and turned on a portrait sheet, four in two by two, six in three by two and turned, nine in three by three, and any other count as well as it fits.
- **Order:** left to right, then top to bottom, as the sheet is read. Other orders (`presentation-direction-number-up`) and borders between pages stay vendor options.
- **Each page** is scaled to its cell by `PrintOptions.Scaling` as it would be to a sheet, and centred in it. The sheet's printable area ([ADR 0061](0061-printable-area-and-borderless-printing.md)) is what is divided.
- **Page ranges** choose the pages before they are placed: pages 2 to 5 at four per sheet are one sheet. **Duplex** alternates by sheet. **Copies and collation** count sheets.

### IPP and CUPS

- **Job attributes:** `printer-resolution` and `number-up`.
- **Who places the pages** (D4):
  - A document sent as it is, a PDF, has `number-up` sent when the printer lists that count, and the printer places the pages.
  - Otherwise, and always for raster, Latiprimere renders the pages and places them itself; `number-up` isn't sent. A PDF whose count the printer doesn't list is rendered for this, through `IPdfRasterizer`, where one is configured and the printer takes a raster format.
  - Where neither is possible, the job is refused with `NotSupportedException` before anything is sent.
- **Resolution on the raster path** replaces the planner's choice, and must be one the printer lists for that raster format, or the job is refused with `NotSupportedException`. The resolution goes in the raster page headers too.
- **Resolution above `IppNetworkOptions.MaxRenderDpi`** (D2) is refused with `NotSupportedException` where Latiprimere renders the job: the cap is the host's limit on rendering, and printing at a lower resolution than asked would hide it. A PDF sent as it is isn't rendered, so the cap doesn't apply to it.
- **Raw data** with more than one page per sheet is refused with `NotSupportedException`, as its pages can't be seen. Its resolution is sent as `printer-resolution`, for the printer to apply if it can.
- **Vendor options:** `ipp:printer-resolution` or `ipp:number-up` with the typed option is refused, as for quality; the key alone works as before.
- **Capabilities:** `printer-resolution-supported` and `-default`, `number-up-supported`. `MaxPagesPerSheet` is set when Latiprimere can render every format the printer takes: it takes a raster format and a PDF rasteriser is configured, or it takes no PDF.

### Windows

- **Resolution** goes as `dmPrintQuality`, the dots per inch across, and `dmYResolution`, down. The capabilities list `DC_ENUMRESOLUTIONS`. A resolution the driver lists none of is refused with `NotSupportedException`; a driver that lists none is sent it as asked.
- **Quality and resolution together** (D1): resolution wins by default, as it says more. `WindowsOptions.QualityWithResolution`, of the enum `WindowsQualityWithResolution`, lets the application choose:
  - `Resolution`, the default: the resolution is sent, and the quality isn't;
  - `Quality`: the quality is sent, and the resolution isn't.

  The setting not sent is logged at Information. `AppliedOptions` still lists both, as each is applied when set alone.
- **Resolution above `WindowsOptions.MaxRenderDpi`** is refused with `NotSupportedException` on the raster route (D2). The vector route ([ADR 0071](0071-vector-pdf-printing-on-windows.md)) draws through the driver, which the cap doesn't limit, so it isn't refused there.
- **Pages per sheet** are placed by Latiprimere in the GDI path (D3), with the shared layout, so every driver can do them, any count. `dmNup` is left as the driver has it, and `psk:PagesPerSheet` isn't set. `windows:feature:psk:DocumentNUp` with the typed option is refused; the key alone works as before, with the driver placing the pages. `MaxPagesPerSheet` is 100 for every queue that takes PDFs, images or text.
- **Raw data** with more than one page per sheet is refused, as on IPP. Raw data doesn't use the DEVMODE, so a resolution with it isn't applied, as duplex and quality aren't today.
- **`WindowsOptions.PrintPdfOverIpp`:** a PDF goes to the IPP printer only if it can do the resolution and pages per sheet asked; otherwise the queue prints it, as for the other options (`FindUnsupported`).

### Everywhere else

- **`Latiprimere.Preview`** shows the sheets as placed. The resolution asked doesn't change the preview's own, which the caller chooses as today.
- **The CLI** gains `--resolution` (`600` or `600x1200`) and `--pages-per-sheet`; the samples, the demo's Print tab and the guide show both.

## Decisions taken with the owner

- **D1:** quality and resolution together on Windows: resolution wins, and `WindowsOptions.QualityWithResolution` lets the application have quality win instead.
- **D2:** a resolution above the render cap is refused, not lowered.
- **D3:** Latiprimere places pages on a sheet itself on Windows, rather than through the driver's Print Ticket.
- **D4:** on the IPP raster path Latiprimere always places the pages itself, and `number-up` is sent only with a document sent as it is.
- **D5:** any number of pages per sheet, to a limit of 100, not only the counts printers usually list.
- **D6:** resolution in dots per inch only.

## Consequences

- **Additive:** new members, an enum, a record struct and two flags; nothing existing changes, so package validation needs no suppressions.
- **The limit of 100 pages per sheet** is Latiprimere's, set so a mistaken count can't make pages too small to see; it can rise later.
- **Tests:**
  - **Abstractions:** `PrintResolution`'s bounds and text; the defaults; pages per sheet's bounds; the new capabilities' defaults; `AppliedOptions`' default without the new flags.
  - **Layout:** the grids for 1, 2, 4, 6, 9 and 16 on portrait and landscape sheets, and for counts such as 3, 5 and 7; order; scaling and centring in a cell; page ranges before placing; duplex and copies by sheet.
  - **IPP:** each attribute; `number-up` sent only for a PDF sent as it is with a listed count; a PDF with an unlisted count rendered, and refused without a rasteriser; raster at the resolution asked, and refused when the format doesn't list it or it's above the cap; the vendor keys refused with the typed options; raw refused with pages per sheet; the capabilities, a range of `number-up-supported` expanded, and dots per centimetre converted.
  - **Raster encoder:** four pages at four per sheet as one page, its headers at the resolution asked.
  - **Windows:** `dmPrintQuality` and `dmYResolution`; quality and resolution together under both settings of `QualityWithResolution`; `DC_ENUMRESOLUTIONS`; an unlisted resolution refused; above the cap refused on raster and not on vector; the GDI request given sheets of placed pages; `windows:feature:psk:DocumentNUp` with the typed option refused; `PrintPdfOverIpp` falling back to the queue.
  - **Preview:** a preview at four per sheet is the PWG raster the printer would receive, pixel for pixel, as for one per sheet ([ADR 0074](0074-preview-without-a-ui-framework.md)).
  - **The harness:** `windows.output.pages-per-sheet` prints a four-page PDF at four per sheet to Microsoft Print to PDF, and gets one page.
- **The sign-off** gains four and six per sheet, and a resolution other than the default, over IPP and through the HP's Windows queue.

## What building found (2026-12-17)

Built the same day, on `feature/resolution-pages-per-sheet`. What the code showed:

- **The layout is a document of sheets.** `SheetDocument` is an `IRasterDocument` whose pages are the sheets, so the raster encoder, the GDI path and the preview render them as they render any page, and none of them changes. It draws on a device context too when the document it places does, so the vector route ([ADR 0071](0071-vector-pdf-printing-on-windows.md)) places pages as drawings.
- **The whole paper is divided, not its printable area,** and each page is shrunk to fit its place, never enlarged, rather than scaled by `PrintOptions.Scaling`. Both raster and the GDI path fit a page to the whole paper today, so the sheet is fitted as one page would be, and a page's own margins keep its content clear of the edge. `Scaling` still applies to an image or text as it is laid out, before its pages are placed.
- **A sheet's shape** is the paper's own unless the job asks for an orientation. For an image or text, it is the laid-out page's orientation, as Windows already prints it: IPP and the preview do the same, so all three agree. The preview matches the PWG raster printout pixel for pixel at two, three and four per sheet.
- **On Windows the sheets are made once the device context exists,** from the paper the driver chose, so a driver's own paper and orientation are what is divided.
- **The driver's own pages per sheet** is the Print Schema's `psk:DocumentNUp`, or `psk:JobNUpAllDocumentsContiguously`, not `PagesPerSheet`, which names its options. With the typed option, either is refused with `ArgumentException`.
- **The render cap on Windows is checked in the GDI path,** which alone knows whether a job is drawn as pixels or vectors, after the PDF is opened and before anything is spooled.
- **`PrintPdfOverIpp`** sends a resolution only with a PDF sent as it is; a job the IPP printer would render as raster goes to the queue, as the route can't see the raster format's resolutions. Pages per sheet go over IPP when the printer places the count or Latiprimere can render for it.
- **`MaxPagesPerSheet` on IPP** needs the printer's formats to be known, a PDF rasteriser and a raster format the printer takes. A CUPS queue doesn't say which formats it takes, so it has only its own `PagesPerSheet`. "Or it takes no PDF", above, was dropped: such a printer still needs a raster format for Latiprimere to place pages.
- **The vendor listing** leaves out `ipp:printer-resolution` and `ipp:number-up`, as it leaves out `print-quality`. The keys still work alone. The vendor options guide's two-per-sheet example now optimises for text instead.
- **The demo** offers the counts the printer places and the usual 2, 4, 6, 9 and 16 up to `MaxPagesPerSheet`; the CLI and the API take any count.
