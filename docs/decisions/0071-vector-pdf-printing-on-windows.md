# 0071: Vector PDF printing on Windows

- Status: Accepted
- Date: 2026-12-07

## Context

The Windows spooler can't take a PDF, so Latiprimere renders each page with PDFium into bitmaps and draws them through the driver with `StretchDIBits` ([ADR 0009](0009-windows-pdf-printing.md)). Bitmaps were chosen as every driver takes them. Images and text are laid out as PDFs and printed the same way. CUPS and network printers are sent the PDF as it is when they take PDF, and so are Windows queues' printers with `PrintPdfOverIpp` on ([ADR 0027](0027-direct-ipp-for-windows-queues.md)). Only the spooler path is always raster.

A developer who saw the package announced asked why there's no vector printing on Windows. On a project of theirs, a PDF printed to a Zebra label printer looked poor as a bitmap, so they moved to sending ZPL. Raw ZPL already works ([labels guide](../site/guides/labels-and-receipts.md)), and the guide now explains why the raster path needn't look poor on a thermal printer:
- pages are rendered at the printer's resolution;
- `ColorMode.BiLevel` makes each dot black or white, with no dithering ([ADR 0067](0067-reverse-orientations-and-more-colour-modes.md));
- a page that fits is printed at its actual size.

What a raster-only path still costs:
- **Spool size and time:** an A4 page at 600 dpi is about 100 MB before the driver compresses it. 100 pages took 66 s to Microsoft Print to PDF, 93% of it in the driver.
- **Text on office printers:** a driver given text and shapes can use its own fonts and halftoning, at its full resolution.
- **Files from virtual printers:** a PDF saved with Microsoft Print to PDF holds pictures of the pages, with no text to select or search.

What PDFium offers: on Windows, `FPDF_RenderPage` draws a page to a device context as GDI calls, for paths, text and images, instead of a bitmap. `FPDF_SetPrintMode` chooses how: `FPDF_PRINTMODE_EMF`, the default, is the mode Chromium uses to print PDFs on Windows; the PostScript modes send PostScript to a PostScript driver. Both functions are exported by the PDFium build Latiprimere ships (bblanchon/pdfium-binaries, checked in the win-x64 `pdfium.dll` on 2026-12-07). Content GDI can't draw, such as transparency and some shadings, PDFium draws as bitmaps, object by object.

What it touches: the Windows adapter knows PDFium only through `IPdfRasterizer` and `IRasterDocument`, which render bands into buffers. Drawing to a device context is a new contract. The GDI path's features are built on bitmaps:
- reverse orientations turn the bitmap ([ADR 0067](0067-reverse-orientations-and-more-colour-modes.md));
- `ColorMode.Auto` checks the rendered pixels of each page for colour;
- `ColorMode.BiLevel` thresholds the pixels;
- copies the driver can't make are drawn again;
- pages are placed by the printable area ([ADR 0061](0061-printable-area-and-borderless-printing.md)).

## Decision

Owner, 2026-12-07: "Accept ADR 0071": D1 to D7 as recommended.

**D1. A vector route, beside the raster one.** Recommended: add a second way to draw a page on the Windows spooler path. PDFium draws each page to the printer's device context with `FPDF_RenderPage`, in `FPDF_PRINTMODE_EMF`. The raster route stays as it is. Considered and not recommended:
- **The XPS print path** (the Print Document Package API): it needs XPS, and nothing converts PDF to XPS short of drawing it, so it adds a format and doesn't remove the drawing.
- **`Windows.Data.Pdf`:** it renders to bitmaps, as PDFium already does.
- **PostScript passthrough** (`FPDF_PRINTMODE_POSTSCRIPT3` and the passthrough modes): only for PostScript drivers, which the test printers at hand don't have. Left for later, behind the same option (D2).

**D2. How it is chosen.** Recommended: `WindowsOptions.PdfRendering`, of a new enum `WindowsPdfRendering`, with `Raster`, the default, and `Vector`. An enum, not a flag, leaves room for PostScript (D1). It applies to every PDF, image and text job on the spooler path. Not recommended for now: a per-job choice. A vendor option can add one later if applications ask, without changing this.

**D3. The contract.** Recommended: a new interface in the abstractions, `IPdfPageDrawer`, which an `IRasterDocument` may also implement. It has one method, which draws a page into a rectangle of a Windows device context given as `nint`, turned by a quarter, half or three-quarter turn. `PdfiumDocument` implements it on Windows. The adapter checks for it, as ADR 0044 does for features; with `Vector` set and a rasteriser that doesn't draw to a device context, it prints as raster and logs a warning once. Considered and not recommended:
- **The Windows adapter referencing PDFium directly:** it would tie the adapter to one renderer, which ADR 0009 avoided.
- **A Windows-only package for the drawer:** a package for one class.

**D4. How each feature works on the vector route.** Recommended:
- **Orientation, reverse orientations and placement:** PDFium's `rotate` argument turns the page, and the rectangle places it, by the same layout as now.
- **Copies, collation, page ranges, duplex, paper and the Print Ticket:** unchanged, as they are set in the DEVMODE or by which pages are drawn.
- **`ColorMode.Auto`:** each page is rendered once at 50 dpi to check for colour, as a bitmap that small costs little, then drawn as vectors.
- **`ColorMode.Monochrome` and `BiLevel`:** the driver is set to monochrome, and the driver turns greys into dots. `BiLevel`'s thresholding needs pixels, so on the vector route it can't promise no dithering; the docs say so, and a label printer gets the raster route's guarantee only on `Raster`.
- **Memory:** no bands. PDFium draws a page at a time; a page's bitmaps for content GDI can't draw are PDFium's, at the device's resolution. Measured in the spike (D5).

**D5. A spike first.** Recommended: before the API, a spike that prints the same documents both ways and compares them. Documents: a text-heavy invoice, a page with transparency and gradients, and a 102 x 152 mm shipping label with a Code 128 and a QR code. Drivers:
- Microsoft Print to PDF: output size, time and memory against ADR 0009's figures; whether text can be selected.
- The HP ENVY's class driver: the printed page, held beside the raster one.
- A Zebra driver (ZDesigner) on a FILE: port, which needs no printer: what ZPL the driver writes for each route (fonts and barcodes as commands, or `^GF` bitmaps), and how large it is. This needs the owner to install the driver.

The spike decides D4's measurements and whether D2's default stays `Raster`. Its findings go in this ADR.

**D6. The default.** Recommended: `Raster` stays the default in 1.0. The raster route is tested on every driver at hand and behaves the same on all of them; vector output depends on each driver. Revisit when the vector route has been used in the field.

**D7. When.** Recommended: now, as every planned item proceeds before 1.0. The spike first, then the build, on a branch the owner creates, with the new API reviewed in the same PR.

### Public API (additive)

- `Latiprimere.Windows`: `WindowsPdfRendering` (`Raster`, `Vector`); `WindowsOptions.PdfRendering`.
- `Latiprimere.Abstractions`: `IPdfPageDrawer`.

### What it touches

- **Windows:** a `GdiVectorPrinter` beside `GdiRasterPrinter`, sharing the DEVMODE, page order and layout; the options' validation; the log warning (D3).
- **Rendering.Pdfium:** `FPDF_RenderPage` and `FPDF_SetPrintMode` imports, Windows only; `PdfiumDocument` implements `IPdfPageDrawer`; drawing takes PDFium's process-wide lock, as rendering does.
- **Tests:** unit tests for the route chosen and the fallback; integration tests on the local test queues and Microsoft Print to PDF, checking that a saved PDF has text.
- **The demo:** the option on the Settings page ([ADR 0068](0068-demo-app.md)). **The CLI sample:** none, as it sets no Windows options.
- **Docs:** the Windows section of "CUPS and Windows" and the labels guide; the changelog; the API reference; plan.md.

## Consequences

- **Applications can print faster, with a quarter of the memory,** and send smaller jobs for pages of shapes, labels and line art. Text-heavy jobs are larger, as text is drawn as outlines; and as it is outlines, a PDF saved through Microsoft Print to PDF still has no text to select (spike).
- **Output depends on the driver** on the vector route, as it does for every Windows application that prints this way. The raster route stays for when it must look the same everywhere.
- **`BiLevel` keeps its guarantee only on the raster route.** Label printing is best as raw ZPL, or as a PDF on `Raster` with `BiLevel`: the spike found a Zebra driver turns vectors into a bitmap with thinner, broken small type.
- **One more public interface in the abstractions,** with a Windows device context as `nint`, implemented by one renderer.
- **The raster route for IPP printers that don't take PDF stays raster,** as those printers take only raster formats.

## What the spike found (2026-12-07)

A throwaway console program, kept out of the repository, printed the same PDFs both ways. It used Latiprimere's raster route as it is, and drew the vector route with PDFium's `FPDF_SetPrintMode(FPDF_PRINTMODE_EMF)` and `FPDF_RenderPage`, each page at actual size, centred, as the raster route places it. Each run had its own process. Documents:
- `mixed-1-page.pdf` and `mixed-100-pages.pdf`, ADR 0009's timing documents;
- `line-art.pdf`;
- two made for the spike: a 102 x 152 mm label with bars of 0.25 mm modules, a 25 x 25 grid of 0.5 mm modules, hairlines and a 50% grey box, and an A4 page with two 50%-opaque rectangles and an axial shading.

**Microsoft Print to PDF, 600 dpi:**

| Document | Raster: time, peak memory, file | Vector: time, peak memory, file |
|---|---|---|
| mixed, 1 page | 2.7 s, 228 MiB, 1,703 KiB | 1.2 s, 63 MiB, 220 KiB |
| line art | 1.5 s, 129 MiB, 712 KiB | 0.8 s, 58 MiB, 9 KiB |
| transparency | 2.1 s, 225 MiB, 797 KiB | 0.8 s, 60 MiB, 21 KiB |
| label | 1.2 s, 91 MiB, 429 KiB | 0.8 s, 58 MiB, 21 KiB |
| mixed, 100 pages | 68.3 s, 227 MiB, 12.6 MiB | 47.5 s, 63 MiB, 21.4 MiB |

**The HP ENVY's class driver, its output written to a file, 600 dpi:**

| Document | Raster: time, peak memory, driver output | Vector: time, peak memory, driver output |
|---|---|---|
| mixed, 1 page | 2.7 s, 222 MiB, 1,459 KiB | 0.6 s, 57 MiB, 454 KiB |
| transparency | 2.7 s, 220 MiB, 578 KiB | 0.6 s, 55 MiB, 640 KiB |
| label | 0.8 s, 86 MiB, 212 KiB | 0.3 s, 53 MiB, 111 KiB |

What it showed:
- **Faster, and a quarter of the memory.** The vector route's peak stays near 60 MiB, as no page is held as a bitmap.
- **Text is drawn as outlines, not as text.** Every vector PDF from Microsoft Print to PDF has no fonts and no text objects, only filled paths, even for a page that names Arial, a Windows font. So the searchable PDFs this ADR's Context expected don't come from this route. Text keeps its shapes at any zoom, but it can't be selected or searched.
- **Outlines make text-heavy jobs larger.** The 100-page document's file is 70% larger as vectors, as each page's glyphs are paths. Line art, labels and pages of shapes are a twentieth of the size or smaller.
- **Transparency is drawn as one image,** for the area it covers, and the rest as vectors, as the Context said. It looks the same as the raster route's page.
- **On paper, the HP printed both routes clearly** (owner: "Those prints for the HP printed absolutely fine and clear"): the label and the mixed page, each both ways, with no difference reported between them. On an office inkjet at 600 dpi, the route makes no visible difference.
- **The pages look the same,** placed at the same size and position. Rendered back from the PDFs, the label's bars, grid and text match. The 0.1 mm hairline is one device pixel wide on the vector route, as GDI draws no line thinner, and lighter on the raster route.

**The Zebra ZD421's driver (ZDesigner ZD421-203dpi ZPL, a version 3 driver), on a FILE: port, 203 dpi:** the label printed on a 102 x 152 mm custom size, through the raster route with the default colour mode, with `BiLevel`, and through the vector route. The ZPL each wrote was decoded and compared dot for dot.
- **The driver sends a bitmap whatever it is given.** Every job is one `^GF` graphic field, compressed as Z64, the same size and place on each route (688 x 976 dots). No ZPL text (`^A`) or barcodes (`^BC`): the vector route's text and bars reach the printer as dots, as the raster route's do. Jobs are 6 to 8 KiB either way; the vector route drew the page in 0.2 s against 0.9 s.
- **Bars are the same on every route:** 64 bars of 2, 4, 6 and 8 dots, as the 0.25 mm module is 2 dots.
- **Small type is best on the raster route with `BiLevel`.** 6 pt text came out solid and even. The raster route's default colour mode gives ragged, speckled edges, as the smoothed edges are dithered. The vector route gives thinner strokes with dots missing, some characters broken, as GDI fills only the dots whose centres fall inside a glyph.
- **Greys:** the vector route's driver fills the 50% grey box with an even pattern. `BiLevel` makes it white, as half grey falls on the white side, and the default raster route dithers it with noisy edges.

So, for the developer's question: a vector route wouldn't have made their Zebra labels better. The driver turns everything into a bitmap, and Latiprimere's raster route with `BiLevel` makes a better one for text and barcodes than the driver makes from vectors. Raw ZPL, with the printer's own fonts and barcodes, is still the best.

What it means for the decisions:
- **D1 and D3 stand:** the route works through the PDFium build Latiprimere ships, with nothing else.
- **D2 and D6 stand:** raster stays the default. The vector route's gains are speed and memory, and smaller jobs for pages without much text; not searchable text, and not better labels.
- **D4 stands,** with `BiLevel` keeping its guarantee only on the raster route, which the spike shows is the better route for labels.
- **The guide's advice for labels is right as it is:** raw ZPL first, else a PDF with `BiLevel` on the raster route. It gains a note that greys at half or lighter become white under `BiLevel`.

## What building found (2026-12-07)

Built the same day, on the spike's branch, as decided. What the code showed:

- **The vector route is a second way of drawing a page in `GdiRasterPrinter`,** not a `GdiVectorPrinter` beside it, as "What it touches" had it. Everything else a job does is the same for both routes: the DEVMODE, the copies made here, the page order, the colour switching of an auto job and the page's place. So only the drawing of each page differs, and nothing is copied.
- **`ColorMode.Auto` needed nothing new:** its colour check already renders each page at 50 dpi, which the vector route uses as it is (D4).
- **PDFium's `RenderTimeout` (ADR 0058) can't apply.** `FPDF_RenderPage` has no progressive form for a device context, so a page can't be stopped part way, and a page built to keep PDFium busy holds its lock as long as it takes. The option's docs and the guide say so; the raster route, the default, keeps the timeout.
- **`FPDF_SetPrintMode` is PDFium's, not a document's,** so it is set to `FPDF_PRINTMODE_EMF` each time a page is drawn, under PDFium's lock.
- **A device context in memory tests the drawing without a printer:** a 32-bit bitmap selected into one, drawn on and read back, shows the page in place and turned, with the same pixels the band rendering gives.
- **The fallback is logged once per print system,** as `GdiRasterPrinter` lives as long as its print system; every job without a drawer is still printed, as pictures.
- **The option is an enum, so the demo shows it as a drop-down,** as CUPS's encryption is, and saves it by name.
- **A review after building found the vector route leaving colour to the driver** for `Monochrome` and `BiLevel` jobs, though ADR 0054 found drivers that ignore the DEVMODE's colour. `IPdfPageDrawer.DrawPage` takes a `grayscale` argument, which PDFium turns into `FPDF_GRAYSCALE`, and a page is drawn in grey whenever its pixels would have been: for `Monochrome` and `BiLevel` jobs, and an auto job's pages without colour. A test draws the blue rectangle as an even grey.
- **The same review found no bound on drawing a page.** Holding PDFium's lock without a timeout lets one page hold up every PDF in the process. No check before drawing can tell how long a page will take, so the option's docs, the interface's and the guide now say to use `Vector` for PDFs from trusted sources and keep `Raster` for uploads.
- **`FPDF_RenderPage` reports nothing** once the page is loaded: content PDFium can't draw is left out. The interface's docs say so.
