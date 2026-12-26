# 0090: Documents stage 3: documents as ZPL and ESC/POS

- Status: Accepted (owner, 2026-12-25: "Accepted, as recommended. Proceed.")
- Date: 2026-12-25

## Context

[ADR 0053](0053-document-generation-companion.md)'s stage 3: "Documents to label and receipt printers: barcodes and plain text as printer commands where they can be, the rest rendered through `IPdfRasterizer` and sent as ZPL `^GF` or ESC/POS `GS v 0` raster", in `Latiprimere.Documents.Rendering`, roughly 1–2 weeks. Owner, 2026-12-25: "Put together a plan for the change", on `feature/docs-rendered-zpl-esc-pos`.

**What is ready for it:**
- **Pages are laid out as a list of draw commands,** which `DocumentRenderer` writes as PDF ([ADR 0078](0078-documents-page-model-and-pdf.md)).
- **`IPdfRasterizer` renders bands in 8-bit grey** with smoothing off for text, lines and images ([ADR 0054](0054-rasteriser-options.md)).
- **`ZplLabel.Image` and `EscPosReceipt.Image`** write a `MonochromeImage` as `^GF` and `GS v 0` ([ADR 0072](0072-zpl-and-esc-pos-builders.md)).

**What isn't:**
- **Barcodes don't land on whole dots.** Fitted to their space, their modules are any width. A Code 128 symbol fitted to 600 dots on a 102 mm label at 203 dpi came out with one-module bars and spaces between 2 and 4 dots wide.
- **Whole-dot modules aren't enough.** PDFium rounds a filled rectangle's edges outwards, so one lying exactly on dot edges can gain a dot. Of 250 rectangles placed on whole dots, 250 came out wrong at 203 dpi, 98 at 300 and 29 at 600. Drawn 0.05 to 0.4 of a dot inside their edges, all 250 were exact at each resolution. (Tried 2026-12-25, in a scratch program outside the repository.)
- **A page has a fixed height.** A receipt's length depends on what's bought, so today it would end in blank paper or break on to a second page with the header repeated.
- **`ZplLabel.Image` can write a graphic larger than Zebra documents.** `^GF`'s byte counts go from 1 to 99,999 ([Zebra's reference](https://docs.zebra.com/us/en/printers/software/zpl-pg/zpl-commands/%5Egf.html)); a whole 102 × 152 mm label at 203 dpi is about 124,000 bytes. The builder doesn't check.

## Decision

Accepted 2026-12-25, D1 to D9 and the five questions as recommended.

**D1. Every page is sent as dots, barcodes and text included** (question 1). Recommended, and a change from ADR 0053's wording:
- **Text in the printer's own fonts** has other widths than the text that was measured, so lines would overrun or wrap differently, and embedded fonts (stage 2b) aren't in the printer.
- **Barcodes in whole dots** are as sharp as the printer's own, which are the same dots. The printer may choose another QR version or Code 128 subset than the layout did, so its symbol could be another size than the space kept for it.
- **The cost** is more data: up to about 124 KB before compression for a 102 × 152 mm label, and about 115 KB for a 200 mm receipt on 80 mm paper, which ESC/POS sends uncompressed. That's slow on a serial receipt printer.
- *Alternative:* printer commands for barcodes, as an option, for those that match the layout's size. It can be added later without breaking anything. Whoever wants the printer's own fonts and barcodes has the builders.

**D2. Laid out at the printer's resolution.** Recommended: the layout takes an optional resolution, internal, used only here:
- **A barcode's module is a whole number of dots:** fitted, rounded down; given, rounded to the nearest that fits. Less than one dot throws `DocumentLayoutException`, naming the barcode. The symbol starts on a whole dot.
- **Only barcodes change size,** so the rest breaks across lines and pages as in the PDF, unless a barcode's new height moves it.
- **Barcodes become a draw command of their own,** `BarcodeCommand`, which the PDF writes as the rectangles it does now. PDFs stay byte for byte as they are.

**D3. Drawn by PDFium, from a PDF made for the purpose.** Recommended: the document is written as a PDF in memory, unlike the one `ToPdf` gives in three ways, then rendered with smoothing off:
- **Pages a whole number of dots** in size, so nothing is scaled.
- **Fills, barcodes, straight lines and borders snapped to dots,** at least one dot thick, and drawn a quarter of a dot inside their edges, as the experiment showed is needed.
- **Colours already black or white** (question 4), so only images have greys:
  - **text and lines:** black, unless lighter than three-quarters white, so grey text prints rather than vanishing;
  - **fills:** black below half grey, else white, so pale table stripes disappear rather than speckling the text on them;
  - **images:** dithered, or thresholded by an option, for logos.

PDFium gave no grey pixels for unsmoothed text from 6 to 60 points, so nothing but images is dithered.

**D4. The API gives the builders** (question 3). Recommended, for the API review:

```csharp
IReadOnlyList<ZplLabel> labels = document.ToZplLabels(rasterizer, new ZplLabelSettings { Dpi = 203 });
await zebra.SubmitAsync(ZplLabel.Combine(labels, copies: 2), PrintOptions.Default);

EscPosReceipt receipt = document.ToEscPosReceipt(rasterizer, new EscPosSettings { PaperWidthDots = 576 });
await till.SubmitAsync(receipt.Cut().OpenCashDrawer().ToPrintContent(), PrintOptions.Default);
```

- **Cutting, the cash drawer, copies and `Raw`** are already on the builders, so they need no options here.
- **Settings are the builders' own.** A label's size is the document's page, so a size in `ZplLabelSettings` as well is refused. An optional `DocumentRasterOptions` holds how images are made black and white.
- **The caller passes an `IPdfRasterizer`,** as `Latiprimere.Preview` takes one, so the package carries no native code.
- **`ZplLabel.Combine` gains an overload with copies,** which it lacks.
- **Templates** work through `template.Build(model)`, which gives a `Document`.

**D5. Labels.** Recommended: one `ZplLabel` for each page:
- **Cropped to what's printed,** and placed there, so white margins aren't sent.
- **Landscape pages turned** a quarter turn, as label stock is fed short side first.
- **`ZplLabel.Image` splits a graphic** over 99,999 bytes into several, one under another. This fixes the builder for everyone who uses it.

**D6. Receipts, and pages as long as their content** (question 2). Recommended:
- **`PageSettings.ForRoll(width)`:** a page as tall as its header, content, footer and margins, 5 mm margins by default. Content past 5,080 mm, the longest page PDF readers commonly take, goes on to another page.
- **For PDFs too:** `ToPdf` writes the page at its length, and `PrintAsync` gives the printer that length as its paper size.
- **In templates and the designer:** the page is saved as a roll, in format version 1, and the designer offers it with the paper sizes.
- **The printer's printable width** (`PaperWidthDots`, 576 of an 80 mm roll's 640 dots) is taken from the middle of the page. Content wider than it is refused, rather than cut.
- **Pages follow one another** in one receipt, in the bands of 255 rows the builder already writes.
- **`GS v 0` is kept,** though [Epson](https://download4.epson.biz/sec_pubs/pos/reference_en/escpos/gs_lv_0.html) calls it obsolete and recommends `GS ( L`: the builder already uses it. If a real printer refuses it, `GS ( L` becomes a setting.

**D7. The package** (question 5). Recommended:
- **`Latiprimere.Documents.Rendering`,** referencing `Latiprimere.Abstractions`, `Latiprimere.Documents` and `Latiprimere.Documents.Commands`. CONTRIBUTING's rule that document builders reference only Abstractions gains this exception.
- **It sees `Latiprimere.Documents`' internals,** as the designer does, for the layout and the PDF writer. An application mixing versions of the two could then fail at run time, so how the package requires its own version of `Latiprimere.Documents` is settled in RD-1.
- *Alternative:* put it in `Latiprimere.Documents`, which would then bring the ZPL and ESC/POS builders to everyone who only wants PDFs.
- The same rules as the rest: .NET 10 and 11, Native AOT and trimming, PublicAPI files, the split licence.

**D8. Testing.** Recommended:
- **Dot for dot:** every symbology at 203, 300 and 600 dpi, upright and turned, each module a whole number of dots; then scanned by ZXing.Net, as ADR 0078's tests do.
- **Read back:** the ZPL and ESC/POS decoded by the tests' own readers and compared with the page as rendered.
- **Unchanged output:** PDFs byte for byte, and the builders' output for images under the limit.
- **Edges:** blank pages, grey and white text, a roll of one line and one past the longest page, a label over 99,999 bytes, content too wide.
- **Through Latiprimere:** an end-to-end scenario to the scripted IPP printer and AppSocket, and the Native AOT check.
- **On paper:** not yet, as neither a Zebra nor a receipt printer is on hand. The guide says so.

**D9. Not in this stage:** printer commands for text and barcodes (D1); the designer showing a page as a label printer would print it, which [ADR 0081](0081-visual-document-designer.md) planned for after this stage; status read back from the printer; other printer languages.

### Work packages

On `feature/docs-rendered-zpl-esc-pos`, each built, tested and shown to the owner before the next, in one PR:

1. **RD-1, pages as dots:** the package; the layout at a resolution; `BarcodeCommand`; the PDF for rendering, its snapping and colours; pages as `MonochromeImage`s.
2. **RD-2, ZPL:** `ToZplLabels`, cropping, landscape, large graphics split, `Combine` with copies.
3. **RD-3, rolls and ESC/POS:** `PageSettings.ForRoll` in the layout and the PDF, then `ToEscPosReceipt`.
4. **RD-4, rolls in templates and the designer:** the format, its schema and checks, and the designer's paper list.
5. **RD-5, docs and samples:** the labels and receipts guide, "Making documents", the installation page, the API reference and review, the Examples sample, the demo's Print tab, the changelog and plan.md.

### The owner's answers

Owner, 2026-12-25: "Accepted, as recommended": yes to all five.

1. **Barcodes and text (D1):** all as dots, rather than ADR 0053's printer commands where possible? *Recommended: yes.*
2. **Rolls (D6):** pages as long as their content in this stage, through PDFs, templates and the designer? *Recommended: yes. Without it, receipts only suit a fixed length.*
3. **The API (D4):** return `ZplLabel`s and an `EscPosReceipt`, rather than `PrintContent`? *Recommended: yes.*
4. **Colours (D3):** grey text printed black, pale fills dropped, images dithered? *Recommended: yes.*
5. **The package (D7):** its own, with sight of `Latiprimere.Documents`' internals? *Recommended: yes.*

## Consequences

- **One document prints on an office, label or receipt printer,** its barcodes exact to the dot on the last two.
- **A barcode can be a little smaller on a label** than in the same document's PDF, as its modules are rounded to whole dots.
- **PDFs sent to a label printer's driver don't improve.** Their barcodes are still scaled by the driver or the rasteriser; the guide points to this package instead.
- **Rolls widen the stage** beyond ADR 0053's 1–2 weeks, into the page settings, the template format and the designer.
- **Risks:**
  - **nothing tried on paper,** so a printer's own limits on graphics may only show later;
  - **PDFium's rounding could change** in an update. The dot-for-dot tests would catch it;
  - **text darker than its background only slightly** can turn black on black. The guide says to use strong contrast.

## What building found: RD-1, pages as dots, 2026-12-25

Built, for the owner to review, with these choices made while building:

- **The layout takes the size of a dot,** which only the barcodes' layout reads. A module width given is rounded to the nearest whole dots, at least one, or down where rounding up wouldn't fit.
- **A barcode fitted to its space is centred in it.** Whole-dot modules can leave some of the width over, up to a dot for each module, which would otherwise all be on the right.
- **Lines, areas and barcodes are turned into dots before the PDF is written,** by `DotSnapper`, from the page's draw commands into others the PDF writer already draws. So the writer has one way of drawing, whichever the PDF is for.
- **A side of a border is told from an area** (`FillCommand.IsLine`), as both are filled rectangles: a grey border prints black, as a line does, where a grey area is white (D3).
- **A line's thickness is rounded alone,** not each of its edges, so a border's four sides, or a table's lines, are as thick as each other wherever they fall.
- **Dashes are rectangles of whole dots too.** Lines with round ends, rounded corners, dashed outlines and ellipses are still drawn as curves or strokes, with their edges and thickness on whole dots.
- **Images are smoothed as they're scaled,** unlike D3's "with smoothing off": without it, making an image smaller skips pixels, so a logo's thin lines would come and go. Their greys are then dithered or thresholded.
- **Pages are rendered in bands** of about 4 million dots, so a page is held as dots, an eighth of a byte each, and one is rendered only when it's asked for. A page may have at most 64 million dots, as a `MonochromeImage` may.
- **The version of `Latiprimere.Documents` (D7)** isn't pinned: the package asks for its own version or later, as the four others that see another package's internals do (`Latiprimere.Cups`, `Latiprimere.Windows`, `Latiprimere.Preview` and `Latiprimere.Documents.Designer`), checked by packing it. An application that raises `Latiprimere.Documents` alone could still break it, so RD-5's guide is to say to keep the packages at one version.
- **Tested:** every symbology at 203, 300 and 600 dpi, at four places off the dots, upright and turned both ways, compared with its symbol dot for dot, and scanned at 203 dpi. Without the quarter-dot inset, 44 of the 66 tests fail. Nineteen PDFs, with every symbology, a border and a table, are byte for byte as they were before the change.

## What building found: RD-2, ZPL, 2026-12-25

Built, for the owner to review, with these choices made while building:

- **`ToZplLabels` is one extension method** with optional settings and options, 203 dpi and dithering if left out. It gives every label at once, not one at a time, so a mistake on a late page shows before anything is printed.
- **Only a page set to landscape is turned,** anticlockwise, as network printers' landscape pages are ([ADR 0067](0067-reverse-orientations-and-more-colour-modes.md)). A page whose size is itself wider than tall, such as 100 × 50 mm, is taken to be the label as it is fed, so it isn't.
- **White is cropped to the dot above and below, and to whole bytes at the sides,** so rows are copied as they are. That sends at most seven white dots more on each side.
- **Copies are `^PQ` for each label,** so every copy of the first page prints before the second. For whole sets, the labels are given again for each set.
- **Part of an image past the label's end isn't sent.** The builder already refused a field that starts off the label, and a split image's later parts would have.
- **One row over 99,999 bytes is refused,** as it can't be split: an image almost 800,000 dots wide.
- **A blank page is a label with no fields.** Whether every printer feeds a blank label for that wasn't found documented, so it's to be tried on paper.
- **`Latiprimere.Outbox` was missing from the end-to-end tests' packaged mode,** which a scenario has used since ADR 0088, so it's added beside this package.
- **The package is listed** on the installation page, in the packages' README and in the API reference now, rather than in RD-5, which still has the guides and samples.
- **Tested:** labels at 203, 300 and 600 dpi, in Z64 and hexadecimal, turned and not, read back by a reader written apart from the builder and compared with the page dot for dot.
- **The data is far smaller than D1 feared:** a 102 × 152 mm shipping label with an address, a table, a Code 128 barcode, a QR code and a Data Matrix symbol is 6 KB of Z64 at 203 dpi, 11 KB at 300 and 25 KB at 600, where its dots are 124 KB, 271 KB and 1.1 MB.

## What building found: RD-3, rolls and ESC/POS, 2026-12-25

Built, for the owner to review, with these choices made while building:

- **A roll's `Size` is its width by 5,080 mm,** the most a page may be, and `PageSettings.IsRoll` says it is a roll. Each laid-out page has its own height, which the PDF, the labels, the receipt and the designer's canvas take.
- **Almost nothing else in the layout changed,** as elements already take their own height unless something stretches them. One does behave differently: a panel flowing down columns has all the height it wants, so it is one column.
- **A page's length is rounded up to a hundredth of a millimetre,** as IPP gives paper sizes, so the page and the paper asked for are the same and nothing is scaled.
- **A job has one paper size,** so where a roll's pages differ in length, `PrintAsync` asks for the longest.
- **A page break starts another page,** as long as what follows it, so each can be a label of its own.
- **Landscape is refused on a roll,** as a page whose length isn't known can't be turned before it is laid out.
- **A blank roll is 3 points long at least,** the shortest page PDF has.
- **`ToZplLabels` takes rolls too,** for continuous label stock: each label's `^LL` is its page's length.
- **Something outside what the printer prints is a `DocumentLayoutException`,** giving the dots it covers and the dots there are, as the fix is wider margins. A page narrower than the printer prints is placed in the middle of it.
- **White to the right isn't sent, and white above, below and between is,** so the paper is fed as far as the page is long. Feed commands would be shorter, but their unit differs between printers.
- **The data:** a receipt 88 mm long, with three items and a QR code, is 50 KB, and one with 30 items 115 KB. Over a serial cable at 9,600 baud those take about 52 seconds and two minutes; over USB or a network it doesn't matter.
- **A template saved with a roll forgot it was one** until RD-4, below.
- **Tested:** receipts for 80, 60 and 58 mm paper at 203 and 180 dpi, with the printed width an odd and an even number of dots from the page's, read back by a reader written apart from the builder and compared with the page dot for dot.

## What building found: RD-4, rolls in templates and the designer, 2026-12-25

Built, for the owner to review, with these choices made while building:

- **A template's page says `"roll": true`, and nothing when it isn't one,** so other templates are saved byte for byte as before, and builds from before rolls still read them. Those builds refuse a template on a roll, as they do anything they don't know, rather than print it 5,080 mm long.
- **A roll's height in the file is 5,080 or left out.** Any other is refused, as it would be ignored. So is a landscape roll. `manifest.json` has no schema, so the format's page describes this.
- **`Document.GetPaper()` is public.** The CLI and Latiprimere Designer took the paper from the template's page, which for a roll is 5,080 mm long; so would any application that submits the PDF itself.
- **The designer offers rolls 80, 58 and 102 mm wide,** and any other in **Roll width**, which takes the place of **Landscape**.
- **Changing between a sheet and a roll changes the margins too, if they were the paper's own:** 10 mm for a sheet, 5 mm for a roll. Margins the user set are kept.
- **An empty roll is shown 40 mm longer than it prints,** as otherwise it would be only its margins, with nowhere to drop the first element. Once there is something on it, the page is as printed.
- **The print dialog of Latiprimere Designer offers the document's own paper** when the printer doesn't list it but takes sizes in a range that includes it. This helps labels as well, which were given the printer's first size.
- **Tested** through the designer's own property editors and undo, its canvas and drops, templates saved, loaded and written by hand, and the CLI printing a template on a roll to the scripted printer.

## What building found: RD-5, docs and samples, 2026-12-25

Built, for the owner to review, with these choices made while building:

- **The guide "Labels and receipts" has a section on documents,** which says to set the printer's resolution, design in black and white, keep the packages at one version, and send ZPL rather than a PDF through a driver where barcodes matter. It also says none of this has been tried on paper. "Making documents" has a receipt on a roll.
- **The Examples sample** has a receipt, and prints it as ESC/POS and the shipping label as ZPL. Its receipt is 83 mm long and 46 KB; its label is 5 KB at 203 dpi.
- **The demo sends any document as PDF, ZPL at 203 or 300 dpi, or ESC/POS for 80 or 58 mm paper,** a template of the user's own included. It is made as soon as it is chosen, so a receipt too wide for the paper says so before Print is pressed. The preview shows the page as its PDF, on the document's own paper, not as the printer's dots, and says so.
- **The API review** is in [api-review-documents-rendering.md](../api-review-documents-rendering.md), with four questions. The owner accepted its recommendations (2026-12-25: "Accept all four"), which changed no code.
- **Tested** by the examples and the demo printing to fake printers with PDFium rendering, by the document scenarios on .NET 10 from the projects and from packed packages, and by a native build of the demo, which starts and opens every page.
- **An older bug, fixed first:** Latiprimere Designer didn't catch `DocumentLayoutException` when printing or exporting, and nor did the CLI's `print-template`. Both now give the reason, and a failed export keeps the file that was there.
