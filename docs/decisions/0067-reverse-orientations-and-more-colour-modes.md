# 0067: Reverse orientations and more colour modes

- Status: Accepted
- Date: 2026-12-01

## Context

The plan's tier 3, item 13: "reverse orientations and the `auto` colour mode, in the enums that may grow" ([ADR 0011](0011-capability-model.md), [ADR 0044](0044-room-to-grow-after-1-0.md)). Owner, 2026-12-01: nothing waits for 1.0.

What exists:
- **`PageOrientation`** has `PrinterDefault`, `Portrait` and `Landscape`. **`ColorMode`** has `PrinterDefault`, `Monochrome` and `Color`. Both say in their documentation that they may gain values, and that code should treat one it doesn't know as `PrinterDefault` ([ADR 0044](0044-room-to-grow-after-1-0.md)). Latiprimere's own code does: it sends no orientation or colour mode it doesn't know.
- **IPP has more.** `orientation-requested` has `reverse-landscape` (5), the page turned a quarter clockwise, where landscape (4) turns it a quarter anticlockwise, and `reverse-portrait` (6), upside down (RFC 8011, 5.2.10). `print-color-mode` (PWG 5100.13) has `auto`, `auto-monochrome`, `bi-level`, `process-bi-level`, `process-monochrome` and `highlight` besides `monochrome` and `color`. SharpIppNext has all of them.
- **What the printers on hand list:**

  | Printer | `orientation-requested-supported` | `print-color-mode-supported` (default) |
  |---|---|---|
  | HP ENVY 5640 | `portrait` | `auto`, `auto-monochrome`, `monochrome`, `color`, `process-monochrome` (`auto`) |
  | CUPS queues in the test container | all four | `monochrome`, `color` |
  | `ippeveprinter` | all four | `monochrome` |

- **The HP's default colour mode reads as nothing today:** `auto` maps to no `ColorMode`, so `PrinterCapabilities.DefaultColorMode` is `null` for it, and its `auto-monochrome` and `process-monochrome` become `Monochrome`.
- **Latiprimere turns pages itself** where it lays them out: PDFs rendered as raster for IPP ([ADR 0035](0035-printing-pdfs-as-raster.md)), images and text laid out as a PDF ([ADR 0047](0047-printing-images.md), [ADR 0048](0048-printing-plain-text.md)), and every PDF, image and text job on the Windows spooler, which Latiprimere draws through GDI ([ADR 0009](0009-windows-pdf-printing.md)). Landscape turns a page a quarter anticlockwise, as IPP's does.
- **The Windows DEVMODE has only portrait and landscape,** and `DMCOLOR_MONOCHROME` or `DMCOLOR_COLOR`. Print Tickets have `psk:ReversePortrait`, `psk:ReverseLandscape` and `psk:Monochrome` (black and white, no grey) where a driver lists them; most drivers' lists vary.
- **Bi-level is already half there:** IPP raster renders 1-bit black when a printer's default is `bi-level`, dithered from grey ([ADR 0054](0054-rasteriser-options.md)), and the rasteriser can turn smoothing off for sharp edges on thermal printers. No application can ask for it.

The rest of item 13, IPP notifications for printers that wait on `notify-wait`, is left to an ADR of its own: no printer tested offers them, and it changes how the watch members work, not what an option means.

## Decision

Accepted as recommended, all five (owner, 2026-12-01: "Proceed on the new branch", on `feature/reverse-orientations-more-colour-modes`).

**D1. Reverse orientations.** Recommended: two new values, `PageOrientation.ReverseLandscape` (3) and `PageOrientation.ReversePortrait` (4), meaning what IPP's do:

| Value | The page's content |
|---|---|
| `Landscape` | turned a quarter anticlockwise: its top along the paper's left edge |
| `ReverseLandscape` | turned a quarter clockwise: its top along the paper's right edge |
| `ReversePortrait` | upside down |

- **IPP and CUPS** send `orientation-requested` 5 or 6, as they send 3 and 4 today. **Where Latiprimere lays the pages out,** raster, images and text, it turns them itself, as it does for landscape, whatever the printer lists.
- **Windows** turns the pages itself as it draws them through GDI, with the DEVMODE set to portrait or landscape to match the paper's shape, so every driver can, without a Print Ticket. A raw job is sent as it is, as for landscape today.
- **Capabilities:** IPP lists them where the printer lists them; Windows lists each beside the orientation it reverses, as Latiprimere turns the pages itself.
- *Uses:* a label printer whose labels come out upside down for how they are fed or applied, envelopes fed flap first, and duplex sheets bound at the top.
- *Alternatives:* on Windows, the driver's `psk:ReverseLandscape` and `psk:ReversePortrait` through a Print Ticket, where it lists them, which many drivers don't; or leaving them to vendor options, as today.

**D2. `ColorMode.Auto`.** Recommended: a new value (3): the printer prints each page in colour or monochrome as its content needs, so a page of black text costs no colour ink.
- **IPP** sends `print-color-mode=auto` where the printer lists it. **The capabilities** list `Auto` where it does, and a default of `auto`, as the HP's, reads as `Auto` rather than `null`. `auto-monochrome`, the printer choosing between its kinds of monochrome, stays `Monochrome`.
- **Where Latiprimere renders the pages as raster,** it renders them in colour where the printer takes colour raster, and sends `auto`, so the printer decides each page from what it receives, as it does for a PDF.
- **Windows** checks each page it has drawn for colour, and prints it in colour or monochrome: the DEVMODE's `dmColor` is set for each page with `ResetDC`, which GDI allows between pages. Windows lists `Auto` where it lists `Color`. Whether drivers honour the change on every page is checked on the Canon's and the HP's queues while it is built, and recorded here.
- *Alternatives:* Windows refuses `Auto`, not listing it, which leaves Windows applications to choose colour per job themselves; or Windows treats `Auto` as `Color`, which costs ink on black pages and misleads.

**D3. `ColorMode.BiLevel`.** Recommended: a new value (4): black and white only, no grey and no halftoning, so text, lines and barcodes print with sharp edges. It is what label and receipt printers print, and what PWG 5100.13's `bi-level` means: content is thresholded, not dithered.
- **IPP** sends `bi-level`, or `process-bi-level` where the printer lists only that. **The capabilities** list `BiLevel` where either is listed; `Monochrome` stays listed for such a printer too, as today, and is sent as `bi-level` to a printer that lists no `monochrome`, so a request that works today still does.
- **Where Latiprimere renders the pages,** IPP raster and the Windows spooler, it renders in grey with smoothing off and thresholds each pixel at half, rather than dithering, and sends 1-bit black where the printer takes it (PWG raster's `black_1`) or grey of only black and white where it doesn't. On Windows the DEVMODE asks for monochrome. Windows lists `BiLevel` wherever it lists `Monochrome`, as Latiprimere renders it.
- *Alternatives:* leaving bi-level to the printer's default, as today, where no application can ask for it; or dithering, as the raster path does for a printer whose default is bi-level, which suits photos but blurs barcodes. That default's behaviour is unchanged.

**D4. What else of IPP's.** Recommended: no more values now. `process-monochrome` (grey from all the colour inks) and `auto-monochrome` stay `Monochrome`, and `highlight` (black and one colour) has no printer on hand to check it; each can be added later as these are. `orientation-requested`'s `none`, the printer not turning anything, isn't added: `PrinterDefault` already leaves the page as the document has it.

**D5. When, and how the values are numbered.** Recommended: now, in the next preview, as the owner asked of every item. The values are added after the existing ones, so their numbers don't change, as [ADR 0044](0044-room-to-grow-after-1-0.md) requires. Code that switches over the two enums meets values it doesn't know only if it was written to the old ones, which their documentation already covers.

### Public API (additive)

- `PageOrientation.ReverseLandscape = 3`, `PageOrientation.ReversePortrait = 4`.
- `ColorMode.Auto = 3`, `ColorMode.BiLevel = 4`.
- The enums' documentation says what each value means, and that more may come.

### Tests and docs

- **Unit tests:** IPP's mapping both ways for each value; capabilities from the HP's, CUPS's and `ippeveprinter`'s captured attributes, the HP's default reading `Auto`; raster pages turned clockwise and upside down; thresholded black with no grey pixels; Windows pages turned, `dmColor` per page for `Auto`, and the DEVMODE for `BiLevel`.
- **Harness scenarios:** each orientation of a page with an arrow on it, through the scripted printer and the CUPS container, the raster checked; `BiLevel` raster with only black and white; and on Windows, Microsoft Print to PDF's output turned as asked.
- **On paper, in the sign-off:** a reverse-landscape page and an `Auto` job of a colour page and a black page on the HP, over IPP and through its Windows queue; a `BiLevel` barcode on the HP. Each sheet only when the owner says.
- **Docs:** the options guide's orientation and colour sections, with a picture of each orientation; the test page names the new modes; the changelog.

## Consequences

- **Four new enum values,** added after the old ones.
- **The HP, and other printers whose default is `auto`,** report `Auto` as their default colour mode, where they reported none; an application that compared the default with `Color` or `Monochrome` sees neither.
- **Windows jobs in `Auto` may switch colour on each page,** which drivers that ignore a change between pages print in the mode of the first; recorded once checked.
- **Bi-level output is sharp, not dithered,** so photos printed `BiLevel` look stark: the guide says to use `Monochrome` for them.
- **Item 13 is done but for IPP notifications,** which wait for an ADR of their own.

## What building found

Built 2026-12-01, as decided, with these details settled in building:

- **The pages are turned with the PDF's own `/Rotate`** where Latiprimere lays images and text out: a reverse landscape page is laid out landscape and marked to turn a quarter clockwise, a reverse portrait page half way round. A printer or renderer that takes the PDF turns it as any PDF reader does, so a printer such as the HP, which lists only portrait, prints them too. PDFium honours `/Rotate` in both the page size and the rendering, checked in the unit tests.
- **IPP raster** turns a page with the rasteriser's own rotations: a quarter clockwise for reverse landscape, half way for reverse portrait. On landscape paper, reverse landscape is upside down from landscape, as IPP's is.
- **Windows** sets the DEVMODE to the reverse orientation's shape and draws the page upside down on it: the reverse of the driver's own landscape, which turns a quarter anticlockwise on most drivers. On Microsoft Print to PDF, which writes landscape pages as landscape, a line at the top left of a text page came out at the bottom right of a portrait page in reverse portrait, at the top left of a landscape page in landscape, and at its bottom right in reverse landscape.
- **Which keyword goes for a colour mode** depends on what the printer lists, so a monochrome, bi-level or auto job asks for `print-color-mode-supported` first: one small request. Bi-level goes to a printer that lists neither `bi-level` nor `process-bi-level`, as the CUPS queues and `ippeveprinter`, as `monochrome`, the nearest it has; the pages Latiprimere renders are black and white either way. Auto goes as nothing to a printer that doesn't list it, so it prints in its default.
- **A default of `bi-level` reads as `BiLevel`,** where it read `Monochrome`, as it says what the printer prints. `auto-monochrome`, which mapped to nothing, now reads as `Monochrome`.
- **Auto on Windows** renders each page at 50 dpi to check it for colour, a pixel whose red, green and blue are more than 12 apart counting as colour, and calls `ResetDC` between pages only when the colour changes. Microsoft Print to PDF printed a colour page in colour and a page of black text with none. Whether a printer's driver takes a change between pages in one job is left to the sign-off, on the HP's queue printed by its driver; Microsoft Print to PDF can't show it.
- **Bi-level** is rendered with text, line and image smoothing all off, then each pixel made black or white below or above half grey. On Windows the band is made so before it is drawn, and the DEVMODE asks for monochrome.
- **The samples:** the CLI's `print` takes `--color auto|bw` and `--orientation`; the harness has `manual.reverse-orientations` and `manual.auto-and-black-and-white` for the sign-off.

A review after building found, and these were changed:

- **A Windows queue's IPP route** would have sent a PDF in a reverse orientation, black and white or auto to a printer that doesn't list it, though the queue lists them as its own. The route now reads `orientation-requested-supported` and `print-color-mode-supported` with the rest, and a job the printer can't carry out goes through the driver. A printer taking only raster is still sent reverse orientations and black and white, as Latiprimere renders those.
- **A JPEG to a printer that takes JPEG**, as the HP does, went as it is with `orientation-requested` 5 or 6, which the HP doesn't list. It is now laid out as a PDF when the printer doesn't list the orientation.
- **On Windows, images and text** were turned in the PDF itself, a fixed quarter clockwise, while PDFs were the driver's landscape upside down; on a driver that turns landscape clockwise the two disagreed. Images and text are now laid out in the forward orientation and turned as PDFs are, so reverse landscape is always the other way from landscape on the same printer. The enum's documentation says a Windows driver decides which way landscape turns.
- **The colour check** rendered a whole page at 50 dpi in one buffer, up to about 400 MB for the largest page a PDF allows. It is now at most 1,000 pixels along the longer side.
- **The colour modes** were asked for at every monochrome, bi-level or auto job, and a failure failed a job that had worked. They are now read once for each printer object, with a raster job's attributes when there are some, and a printer that can't be asked is sent the plain keyword. Monochrome goes to a printer listing `process-monochrome` or `auto-monochrome` and not `monochrome` as that, before `bi-level`.
- **Black and white to a printer taking only colour raster** wasn't thresholded; colour pixels are now made black or white by their luma.
- **On Windows, auto's colour** is merged through the driver with `DocumentProperties` before `ResetDC`, so a driver that keeps its own copy of the setting takes it, and a driver that won't switch keeps its setting for the rest of the job, logged, rather than failing it.
- **A rasteriser that can't turn smoothing off** says so with `NotSupportedException`; black and white is then rendered smoothed and still thresholded, rather than failing.

## Turning pages for macOS's CUPS (2026-12-31)

The paper checks on a Mac cut off a landscape page's ends on the HP's CUPS queue, though the job asked for `print-scaling` `auto-fit`. The owner decided: "Fix them all", for this and for pages larger than their paper.

**What macOS's filters do,** measured with `cupsfilter` and the HP queue's PPD:

| Sent with a PDF | Result |
|---|---|
| `print-scaling`, any value, or `scaling` | Ignored: the page is drawn at its full size |
| `orientation-requested` 4 or 5 | Turned at its full size, so its ends are cut off |
| `fit-to-page` | Shrunk if it is larger than the paper, never enlarged |
| `fit-to-page` with `orientation-requested` 4, 5 or 6 | Shrunk, but not turned |
| `fit-to-page`, a page the size of the paper | The same place and size as without it |
| `fit-to-page`, a smaller page | Its own size, centred rather than in the bottom left corner |
| Neither, a landscape page | Upright and cropped; with `fit-to-page`, turned and whole |
| `number-up` | Pages placed whole, with or without `fit-to-page` |

Images and text are fitted to the paper without either.

**So, for this machine's own CUPS on macOS, and a PDF printed one page to a sheet:**
- **Landscape, reverse landscape and reverse portrait** are laid out here on sheets of the job's paper, as raster jobs place them (`PagePlacement`), with the `IPdfComposer` of [ADR 0098](0098-save-as-pdf-in-the-print-dialog.md), and sent without an orientation. The composer is the one registered to combine documents, so there is no new API.
- **Otherwise** `fit-to-page` goes in place of `print-scaling`.
- **A vendor option that sizes, turns or places the pages** turns both off.

**Limits:**
- Without PDFium, or for a protected PDF, which the composer refuses, CUPS turns the pages and may cut them off, as before. The second is logged as a warning.
- A PDF with a password isn't turned, as the new one would have none.
- A page a point or so larger than the paper is shrunk to the printable area, about 97%, rather than by that point. The usual 595 by 842 point A4 isn't.
- A CUPS server given by name isn't taken to be a Mac's, as its system isn't known.
