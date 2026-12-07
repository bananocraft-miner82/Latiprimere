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

- **Applications can print sharper and smaller jobs** on Windows printers whose drivers draw text and shapes well, and save searchable PDFs through Microsoft Print to PDF.
- **Output depends on the driver** on the vector route, as it does for every Windows application that prints this way. The raster route stays for when it must look the same everywhere.
- **`BiLevel` keeps its guarantee only on the raster route.** Label printing is best on `Raster` or as raw ZPL, unless the spike shows a label driver does better with vectors.
- **One more public interface in the abstractions,** with a Windows device context as `nint`, implemented by one renderer.
- **The raster route for IPP printers that don't take PDF stays raster,** as those printers take only raster formats.
