# 0074: Preview without a UI framework

- Status: Accepted
- Date: 2026-12-08

## Context

An application that prints usually shows the pages first. Latiprimere gives no way to see what will print without a UI framework: a web app, a service that returns a picture to its client, or the UI add-ons planned later all have to lay pages out themselves, and none can match how Latiprimere lays them out.

plan.md lists it among the later items, to be built now ([plan.md](../plan.md), "Preview without a UI framework"): "a page of any `PrintContent` as an image, laid out as it would print, so a web app can show a preview". The plan puts it before the UI add-ons, which use it. Owner, 2026-12-08: "Preview, draft the ADR".

What exists:
- **PDFs render through `IPdfRasterizer`** and `IRasterDocument`, public since Phase 0, in bands, in `Bgra32` or `Gray8`, with smoothing options and passwords ([ADR 0054](0054-rasteriser-options.md)). [ADR 0044](0044-room-to-grow-after-1-0.md) expected a preview to be built on them. They render a PDF's page, not the paper it prints on.
- **Images and text are laid out by Latiprimere** into a PDF on the job's paper, `DocumentConverter`, internal to `Latiprimere.Ipp` ([ADR 0047](0047-printing-images.md), [ADR 0048](0048-printing-plain-text.md)). It keeps the printer's margins clear ([ADR 0061](0061-printable-area-and-borderless-printing.md)), turns the reverse orientations ([ADR 0067](0067-reverse-orientations-and-more-colour-modes.md)), and checks the page ranges. The Windows print system uses it through `InternalsVisibleTo`.
- **A PDF's page is placed on the paper by one rule** in two places: fitted inside it, centred, shrunk if larger and never enlarged, and turned a quarter when its orientation differs from the paper's. `RasterDocumentEncoder.Layout` in `Latiprimere.Ipp` does it for IPP raster jobs, and `PageLayout.Fit` in `Latiprimere.Windows` for the spooler.
- **Monochrome is rendered in grey,** and black and white only is thresholded without smoothing (`BiLevelRendering`), on both routes.
- **The demo app's Print tab has its own preview** ([ADR 0068](0068-demo-app.md), DA-3), with the rules copied: images placed by Latiprimere's rule and text in a monospaced font, "close to the printout, not the same, as Latiprimere's layout is internal". ADR 0068 says the demo uses this preview when it exists.

Who lays a document out, by print system:

| Content | Windows | Direct IPP | CUPS |
|---|---|---|---|
| PDF | Latiprimere (fit and centre) | Latiprimere when sent as raster; the printer when it takes PDF | CUPS |
| Image | Latiprimere | Latiprimere when the printer doesn't take the format; otherwise the printer | CUPS |
| Text | Latiprimere | Latiprimere when the printer doesn't take text; otherwise the printer | CUPS |

So a preview from Latiprimere's layout is exact on Windows and for what direct IPP converts, and close elsewhere, as printers and CUPS fit pages much the same way.

## Decision

Owner, 2026-12-08: "Accept ADR 0074": D1 to D12 as recommended.

**D1. A new package, `Latiprimere.Preview`.** Recommended: a package of its own, referencing `Latiprimere.Abstractions` and `Latiprimere.Ipp`, whose internals it sees, as `Latiprimere.Windows` does.
- **Its own package:** an application that doesn't preview carries nothing, and no core package gains a member for it.
- **The layout is used, not copied.** `DocumentConverter`, the page rule and the grey and black-and-white rendering are the code printing runs, so a preview can't drift from the printout. `RasterDocumentEncoder.Layout` moves to a class of its own, `PagePlacement`, which both use.
- **`Latiprimere.Ipp`'s dependencies come with it,** SharpIppNext and Tmds.MDns, both managed and AOT-clean. Nearly every application that previews already has them, through the Windows, CUPS or IPP packages.
- **No UI types,** as CONTRIBUTING.md requires: pixels and PNG bytes only.
- *Alternatives:* compiling the layout's source into the new package, as ADR 0072 and ADR 0073 did for a few files, which here is about 30 files and their messages; or the preview in `Latiprimere.Ipp` itself, which makes a package about a protocol the home of a feature that isn't.

**D2. The preview is public; the converter to PDF stays internal.** Recommended: no public `PrintContent` to PDF converter now, though plan.md named one.
- **A preview needs placement on paper,** which the converter alone doesn't give for PDFs.
- **The converter's text layout is narrow:** Courier, Windows-1252 only. Published, it would be API kept for years and outgrown by the Documents companion's stage 2, which writes PDFs properly ([ADR 0053](0053-document-generation-companion.md)).
- **It can be added later** without breaking anything, as a method beside the preview, if applications ask for the PDF itself.
- *Alternative:* `PreviewDocument.WritePdfAsync`, the laid-out PDF, for a browser's PDF viewer.

**D3. Opening a preview.** Recommended: a `PrintPreview` class, made with an `IPdfRasterizer`, whose `OpenAsync` reads the content and lays it out:

```csharp
services.AddLatiprimere()
	.AddLatiprimerePdfium()
	.AddLatiprimerePreview();

// Later, with the printer the user chose
using PreviewDocument document = await preview.OpenAsync(content, printer, options, cancellationToken);

for (int page = 0; page < document.PageCount; page++)
{
	PreviewImage image = document.RenderPage(page, width: 800);
	await using FileStream file = File.Create($"page-{page + 1}.png");
	image.WritePng(file);
}
```

- **Two overloads:** one taking `PrinterCapabilities`, or none, for an application that knows the paper; one taking an `IPrinter`, which reads its capabilities with `GetCapabilitiesAsync`. (As built: neither has optional parameters; see "What building found".)
- **Every format but raw needs the rasteriser,** as images and text are drawn through the PDF they're laid out in. Latiprimere has no JPEG decoder and no font rasteriser of its own, and adding them would be a second route to keep the same as the first. So the preview needs PDFium wherever it runs, which is every desktop and server platform Latiprimere targets.
- **Asynchronous to open, synchronous to render,** as reading the content is I/O and rendering is CPU-bound, as `IPdfRasterizer` already is. The content's stream isn't needed once `OpenAsync` returns, as for the rasteriser.
- **`AddLatiprimerePreview()`** registers `PrintPreview` as a singleton. It is resolved only where an `IPdfRasterizer` is registered; without one, resolving it fails with a message naming `AddLatiprimerePdfium`.
- *Alternatives:* an extension method on `IPrinter`, which hides that a rasteriser is needed and can't preview without a printer; or an interface, `IPrintPreview`, for tests, which a sealed class with a public constructor and a fake `IPdfRasterizer` already allows.

**D4. What the preview shows.** Recommended: the pages as Latiprimere would print them, by its own rules, each page the paper with the document placed on it.
- **The paper:** `PrintOptions.MediaSize`, else the capabilities' `DefaultMediaSize`, else the preview is refused with `ArgumentException`, saying to give a paper size. Guessing A4 or Letter would show a layout that may not print.
- **PDFs:** each page fitted on the paper, centred, shrunk if larger and never enlarged, by `PagePlacement`.
- **Images and text:** laid out by `DocumentConverter`, with the printer's margins from the capabilities' `PrintableAreas` for the paper, and borderless images to the edge when `Borderless` is set, exactly as printing does.
- **Orientation:** each page is shown upright, as the reader holds it: a landscape page is shown on landscape paper, not turned on portrait paper as the printer receives it. The reverse orientations, which only change which edge feeds first, look the same as their forward ones.
- **Page ranges:** every page is in the preview, and `IsPrinted(pageIndex)` says whether the ranges include it, so a dialog can dim the others, as the demo does. Ranges that select no pages fail as they do when printing.
- **Colour:** in colour, unless the job prints in grey: `Monochrome`, or the printer's default when its capabilities list `Monochrome` or `BiLevel` and not `Color`. `BiLevel` is thresholded without smoothing, as printing does. `PreviewDocument.PixelFormat` says which.
- **Not shown:** copies, collation, two-sided printing, finishings, the output bin and the paper's type. They don't change how a page looks.
- **The same errors as printing:** text with a character Courier can't show, an image too large or unreadable, a PDF's wrong password. A preview that opens is one Latiprimere can print.
- **`PrinterMargins`** (as built, `GetPrinterMargins(pageIndex)`), the printer's margins for the paper, turned with the page, or `null` when not known, so a UI can mark the area the printer can't reach. The preview doesn't draw it: PDF content there is cut off on paper, but the preview shows the page as the application made it.

**D5. How exact it is, and saying so.** Recommended: the documentation says the preview is Latiprimere's layout, the same as the printout on Windows and for what direct IPP converts, and close where CUPS or the printer lays the document out, as the table in the context shows. The API carries no flag for it.
- **A flag would need the print system's route for each format,** which `IPrinter` doesn't expose, and would change as printers do.
- *Alternative:* `PreviewDocument.IsExact`, worked out from the printer's print system and `DocumentFormats` when opened with an `IPrinter`.

**D6. Pixels out.** Recommended: `PreviewDocument` implements `IRasterDocument`, and adds a whole page as an image and PNG output.
- **As an `IRasterDocument`:** `GetPageSize` gives the paper as shown, in points, and `RenderBand` renders the paper, white, with the document on it, at any size, a band at a time. Code that renders PDFs renders previews unchanged, and a page at a printer's resolution never needs to be held whole.
- **`RenderPage(pageIndex, width)`** gives a `PreviewImage` of the whole page, its height following the paper's shape, in `PixelFormat`. It refuses an image over 64 MiB of pixels, about a letter-size page at 400 dpi in colour; larger ones go through `RenderBand`. A web app taking the width from a request is then safe from one request asking for gigabytes.
- **`PreviewImage.WritePng`,** a small PNG writer of Latiprimere's own, with no image library: 8-bit grey or RGBA, compressed with `ZLibStream`. What a browser shows, so a web app returns it as it is.
- *Alternatives:* PNG only, which makes a UI decode what was just encoded; or raw pixels only, which leaves every web app writing a PNG encoder.

**D7. Raw content isn't previewed.** Recommended: `OpenAsync` throws `NotSupportedException` for `PrintContent.FromRaw`, saying raw data is in the printer's own language.
- **Drawing ZPL or ESC/POS** needs a renderer for each language, which is the Documents companion's concern: its stage 3 renders a document both to these languages and to a PDF, and the PDF can be previewed.
- **The demo keeps showing raw data as text,** with its control bytes escaped.

**D8. Security and performance.**
- **Untrusted content:** a preview parses what printing parses, with the same limits: the PDFium memory budget, the image size checks and the PNG decoder's checks ([ADR 0058](0058-hardening-after-security-review.md)). The guide says that a web app previewing uploads exposes PDFium to them, as printing them does.
- **PDFium takes one call at a time** in a process, so previews and PDF jobs wait for each other. The guide says so, for servers with many users, and suggests small widths and caching the PNGs.
- **`PreviewDocument` isn't thread-safe,** as `IRasterDocument` isn't; `PrintPreview` is.
- **Cancelling:** `OpenAsync` takes a token. Rendering is synchronous, as the rasteriser's is; a band is the unit to stop between.

**D9. Tracing, logging and Native AOT.** Recommended: a span for opening a preview, `Preview` (as built, `latiprimere.preview.open`), with the format and page count, under `LatiprimereTelemetry.Name`, and none for rendering, which is called per band. Debug logging only. The package uses no reflection and is added to the Native AOT check.

**D10. Tests.**
- **Unit tests** for D3 to D7: the paper chosen, placement, orientation, page ranges, colour, margins, the errors, the size limit, and PNG output read back by Latiprimere's own PNG decoder.
- **The printout, pixel for pixel:** for PDFs, images and text in each orientation, in grey and black and white, the preview rendered at a printer's resolution is compared with the PWG raster `Latiprimere.Ipp` sends for the same job. They must be identical, apart from the turn of D4, which the test undoes.
- **End-to-end:** a scenario that previews a PDF, an image and text for a printer of each print system the harness has, and checks the page counts and sizes.

**D11. Docs and samples.**
- **Docs:** a "Previewing a print" guide, with an ASP.NET Core endpoint returning a page as PNG, a desktop example in bands, what is exact and what close (D5), and the security note; the package readme; the installation page; the API reference; the changelog; plan.md.
- **Samples:** the CLI sample's `preview` command, writing each page as a PNG; the Examples sample's preview of a PDF and of text; the demo app's Print tab using the package in place of its own layout, removing `TextPreviewLayout` and the copied image rule, and ADR 0068's coverage table.

**D12. When.** Recommended: built now, on a branch the owner creates, and released in the next preview. Its public API is reviewed in its pull request, as ADR 0070's to ADR 0073's were. The UI add-ons follow, each using it.

### Public API (additive, new package)

As built; "What building found" says what changed from the proposal.

- `PrintPreview`, a sealed class:
  - `PrintPreview(IPdfRasterizer rasterizer)`;
  - `Task<PreviewDocument> OpenAsync(PrintContent content, PrintOptions options, PrinterCapabilities? capabilities, CancellationToken cancellationToken)`;
  - `Task<PreviewDocument> OpenAsync(PrintContent content, IPrinter printer, PrintOptions options, CancellationToken cancellationToken)`.
- `PreviewDocument`, a sealed class implementing `IRasterDocument`:
  - `PageCount`, `GetPageSize`, `RenderBand` and `Dispose`, from `IRasterDocument`;
  - `Paper` (`MediaSize`), `PixelFormat` (`RasterPixelFormat`);
  - `PageMargins? GetPrinterMargins(int pageIndex)`;
  - `bool IsPrinted(int pageIndex)`;
  - `PreviewImage RenderPage(int pageIndex, int width)`;
  - `const long MaxImageBytes`, 64 MiB.
- `PreviewImage`, a sealed class: `Width`, `Height`, `Stride`, `PixelFormat`, `Pixels` (`ReadOnlyMemory<byte>`), `WritePng(Stream output)`, `byte[] ToPng()`.
- `LatiprimerePreviewServiceCollectionExtensions.AddLatiprimerePreview(this IServiceCollection)`.

### What it touches

- **New:** `src/Latiprimere.Preview`, its PublicAPI files and its tests.
- **`Latiprimere.Ipp`:** `PagePlacement` taken out of `RasterDocumentEncoder`, and `InternalsVisibleTo` for the new package. No behaviour changes.
- **`Latiprimere.Windows`:** `PageLayout.Fit` uses `PagePlacement` for where the page goes, if the two agree to the pixel; otherwise left as it is and noted.
- **The solution and build:** the solution, the packaged-mode versions, CONTRIBUTING.md's package list, the Native AOT check.
- **Samples, docs and the demo,** as D11.

## Consequences

- **An application without a UI framework can show what will print,** as PNGs or pixels, laid out by the code that prints it.
- **The demo's preview becomes exact** for what Latiprimere lays out, and loses its copies of the rules.
- **The UI add-ons have their base:** each draws `PreviewDocument`'s bands in its framework's bitmap.
- **A preview needs PDFium,** even for images and text.
- **`Latiprimere.Ipp`'s internals gain a second package that depends on them,** so a change there is checked against the preview's tests as well as Windows'.
- **Where CUPS or the printer lays a document out, the preview is close, not exact,** and the documentation says so.

## What building found (2026-12-08)

Built (owner: "Branch created, build") on `feature/preview-without-ui-framework`, as decided, with these differences and findings:

- **No optional parameters on `OpenAsync`.** The public API analysers refuse two overloads with optional parameters (RS0026), and one whose optional parameters aren't the most (RS0027), so both overloads take the options and the token. `PrintOptions.Default` gives the defaults. The overloads differ in their second parameter, a printer or the options, so neither call is ambiguous.
- **The printer's margins are per page,** `GetPrinterMargins(pageIndex)`, not a `PrinterMargins` property: they are turned with each page, and with no orientation chosen, a document's portrait and landscape pages are shown on paper lying different ways. Turned as the page is: landscape lies a quarter anticlockwise on portrait paper, so read upright, the paper's left edge is at the top; the reverse orientations the other way, or upside down. The demo's own preview had turned them the other way, with the right edge at the top; its test now checks the package's turn.
- **`PreviewImage.ToPng()`** beside `WritePng`, for a web app returning bytes, and **`PreviewDocument.MaxImageBytes`** public, so a caller can check a width before asking. The PNG is 8-bit grey or RGB, not RGBA, as pages are opaque.
- **A band at a printer's resolution matches to the pixel.** `RenderBand` works out the resolution from the band's size: a whole number of dots per inch when the paper is that many pixels at it, as `RasterDocumentEncoder` counts them, otherwise the exact ratio. It places the page as printing does on the paper as it lies unturned, then turns the result, centring the turned page again as printing's own turn does. A grey job asked for in `Bgra32` is widened, so a control's bitmap keeps one format; black and white only is rendered with `BiLevelRendering.SharpEdges`, or with the rasteriser's defaults if it refuses that, as printing does, then thresholded.
- **The pixel-for-pixel test** compares twelve jobs at 100 dpi with the PWG raster `RasterDocumentEncoder` writes: PDFs, text, a PNG and a JPEG, in each of the four orientations, in colour, grey and black and white only. All identical. The end-to-end scenario, `preview.pages.match-the-printout`, previews three PDF pages, two of text and a PNG for the scripted printer with ippeveprinter's profile, taking only PWG raster, prints them at its 600 dpi, and compares what it received: every pixel the same. It runs on every runner, and in the Native AOT check.
- **PDFium smooths text a hair differently depending on where a band starts.** Drawn as one band, a 600 dpi page differed from the printout in about 6,600 of its 33.7 million pixels, under 0.02%, all along text edges from where printing's second band began. Drawn in the bands printing uses, 16 MiB of the page's content from its top, it is identical. The guide says so.
- **The end-to-end scenario covers direct IPP only** of D10's print systems: the preview's paper and margins come from capabilities, which every print system gives the same way, and only direct IPP sends the rendered pages back to compare. The Examples scenario previews for Microsoft Print to PDF, and the CLI's for the scripted IPP printer.
- **`Latiprimere.Windows` keeps `PageLayout.Fit`.** It doesn't turn pages, as the driver applies the orientation, works in the device's coordinates from its printable area's offset, and renders below the device's resolution when capped, so `PagePlacement` isn't a drop-in. The size and centring arithmetic is the same, so a page is placed alike; the pixels are the driver's.
- **The CLI's `preview`** takes `print`'s options and writes only the pages that print, at 150 dpi. Its page lines say "1650 by 1275 pixels", not "1650 × 1275", as a console whose output is redirected garbled the sign.
- **The demo's preview of an image or text now needs PDFium,** as a PDF's did, since both are laid out as a PDF. `TextPreviewLayout`, the image placement and the image header reader are gone, with their tests; the preview takes the printer's capabilities, with the printable area the Print tab reads first among them.
- **The Examples sample** has the guide's code: pages of a PDF for a printer, text before a printer is chosen, drawing in bands, and a web endpoint, run by the `samples.examples.previewing-a-print` scenario, which posts a PDF to the endpoint and checks the PNG, the page count, 404 and 415.
