# 0078: Documents stage 2: the page model and PDF output

- Status: Accepted
- Date: 2026-12-10

## Context

[ADR 0053](0053-document-generation-companion.md) accepted document generation as a companion product, `Latiprimere.Documents.*`, in stages. Stage 2 is "the page model and PDF: text in the standard 14 fonts, lines, boxes, images, Code 128, EAN-13 and QR codes as vector shapes, flowing pages with headers and footers, simple tables", in a package `Latiprimere.Documents` that references `Latiprimere.Abstractions` at most, roughly 3–4 weeks. Stage 0, a guide to other libraries' PDFs, and stage 1, the ZPL and ESC/POS builders ([ADR 0072](0072-zpl-and-esc-pos-builders.md)), are done. Nothing waits for 1.0 (owner, 2026-12-01). Owner, 2026-12-10: "Documents stage 2 ADR".

Why it matters:
- **It is the companion's middle.** Stage 2b, embedded fonts, extends its text; stage 3 renders its documents to ZPL and ESC/POS. Both need its page model first.
- **Stage 1 places things in dots, in one printer's language.** A packing slip, a delivery note or an invoice needs text that wraps and flows across pages, tables, and headers and footers. Today that means another library (stage 0's guide) and its licence.
- **No other library starts from the printer:** the paper the printer has, and the margins it can't print in (`PrinterCapabilities.PrintableAreas`, [ADR 0061](0061-printable-area-and-borderless-printing.md)).

What exists:
- **The PDF writer,** internal to `Latiprimere.Ipp.Documents` ([ADR 0045](0045-pdf-writer.md)): objects written as they come, Flate and run-length streams, JPEGs passed through, PNGs decoded and laid over white, pages of any size, rectangles filled in RGB and stroked, lines, and text in Courier with `WinAnsiEncoding`. No other fonts, no measuring of text, no curves, no grey or colour for strokes, no clipping. ADR 0053 chose to compile its source into this package as well, as stage 1 does with the PNG decoder.
- **Barcode checks,** internal to `Latiprimere.Documents.Commands` (`BarcodeData`): the characters, lengths and check digits of Code 128, Code 39, EAN-13, EAN-8, UPC-A and Interleaved 2 of 5, and the capacity of QR codes, Data Matrix and PDF417. Stage 1 had the printer draw the symbols, so nothing in the repository yet turns data into bars or modules.
- **Public in the abstractions:** `MediaSize` in millimetres, the built-in sizes ([ADR 0064](0064-common-paper-sizes-and-skipped-print-systems.md)), `PrintableArea` and `PageMargins`, `PrinterCapabilities.FindPrintableArea`, and `PrintContent.FromPdf`, which a document ends as.
- **`Latiprimere.Preview`** ([ADR 0074](0074-preview-without-a-ui-framework.md)) already previews any PDF as it prints, so a document needs no preview of its own.
- **PDFium,** in the tests and through `Latiprimere.Rendering.Pdfium`, has the standard 14 fonts built in, so documents render the same through the raster route, Windows and the preview.

The standard 14 fonts:
- **Helvetica, Times and Courier,** each in regular, bold, italic and bold italic, **Symbol and ZapfDingbats.** ISO 32000-1 (9.6.2.2) requires every PDF reader to have them, so a PDF can use them without embedding anything.
- **Laying text out needs their widths.** Adobe publishes them as AFM files, with each glyph's width and the kerning pairs, under a notice that allows them to be used, copied and distributed with the notice kept. The widths would be compiled into the package as tables.
- **They cover Windows-1252 only,** through `WinAnsiEncoding` (Symbol and ZapfDingbats have their own encodings). Any other script needs a font embedded: stage 2b.
- **Not embedding them rules out PDF/A,** which needs every font embedded. Printing doesn't need it.

## Decision

Owner, 2026-12-10: "Accept as recommended, with the addition that it would be good to explore the opportunity to be able to save documents as templates with placeholders. We could have our own template format and extension (.lpd) for this and expect a specific type to build the document from using the template and an object." So D1 to D14 as recommended, the owner's answers to the five questions at the end, and D15 adds templates.

**D1. A tree of elements, laid out, then written.** Recommended: a document is a tree of elements a caller builds; Latiprimere measures and places them, splits them across pages, then writes the PDF.

```csharp
PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync();

Document slip = Document.Create(PageSettings.ForPrinter(capabilities, MediaSize.A4), document =>
{
	document.Header(header => header.Row(row =>
	{
		row.Item(Length.FromMillimeters(40)).Image(logo);
		row.Item().AlignRight().Text("Packing slip", TextStyle.Default.WithSize(18).Bold());
	}));

	document.Content(content =>
	{
		content.Text($"Order {order.Number}, {order.Date:d}");
		content.Spacing(Length.FromMillimeters(4));
		content.Table(table =>
		{
			table.Columns(columns => columns.Relative(3).Relative(1).Fixed(Length.FromMillimeters(25)));
			table.Header("Item", "Quantity", "Price");
			foreach (OrderLine line in order.Lines)
			{
				table.Row(line.Description, line.Quantity.ToString(), line.Price.ToString("C"));
			}
		});
		content.Barcode(BarcodeKind.Code128, order.Number, height: Length.FromMillimeters(15));
	});

	document.Footer(footer => footer.AlignCenter().PageNumber("Page {0} of {1}"));
});

IPrintJob job = await printer.SubmitAsync(slip.ToPrintContent(), PrintOptions.Default);
```

- **Elements:**
  - **containers:** `Column` (stacked, flowing down the page and on to the next), `Row` (side by side, in fixed, relative or measured widths), `Layers` (on top of each other), `Table` (D6) and `Absolute` (placed at a point, for labels);
  - **content:** `Text` (D4), `Image` (D7), `Barcode` (D8), `Line`, `Box` (a rectangle, with rounded corners), `Ellipse`, `Spacer` and `PageBreak`;
  - **decorations,** which wrap one element: `Padding`, `Border`, `Background`, `Align`, `Width` and `Height` (a fixed size, or a minimum and a maximum), `KeepTogether` (move to the next page rather than split) and `ShowOnce`.
- **Two ways of placing:** flowing, for slips, notes and invoices, and `Absolute`, in a fixed area such as a label, at positions in millimetres. A label is usually both: an absolute frame with flowing text in a box.
- **Measured, then drawn:** each element is asked how much room it needs in the space it's given, and whether it fits or must split; drawing comes after. Text, columns and tables can split across pages; anything else that doesn't fit on a page moves to the next one, and anything bigger than a whole page throws `DocumentLayoutException`, naming the element and its size, rather than being clipped silently.
- **Immutable once built:** `Document.Create` runs the builder once and keeps the tree, so a document can be written more than once, to a printer and to a file, and from several threads.
- **A design of its own:** the shape is common to layout libraries, but the names and the API are Latiprimere's, written from this record and its API review, not from another library's.
- *Alternatives:* absolute placement only, as stage 1 does, which can't flow an invoice of unknown length; or a template language (HTML, XAML, Razor), which would need a parser and a CSS engine, the general report engine ADR 0053 keeps out.

**D2. Lengths and pages.** Recommended:
- **`Length`,** a value type made from millimetres, points (1/72 in), inches or centimetres, with arithmetic. Points are kept inside, as PDF uses them. Stage 3 adds dots at a resolution.
- **`PageSettings`** gives the paper (a `MediaSize`), the orientation, and the margins. `PageSettings.ForPrinter(capabilities, size)` takes the printer's margins for that size from `FindPrintableArea` as the least the document's margins may be, so nothing falls where the printer can't print; with no printable area listed, 5 mm. A caller may ask for wider margins, never narrower, unless they choose `Borderless`, which needs the printer to list it ([ADR 0061](0061-printable-area-and-borderless-printing.md)).
- **One size for the whole document** in this stage, with landscape available. Pages of different sizes in one document are rare in what ADR 0053 aims at, and would complicate the header, footer and page numbers.
- **The coordinates are the page's own,** from the top left, in the direction text reads, as callers think of a page; the writer turns them into PDF's, which start bottom left.

**D3. Fonts.** Recommended:
- **The standard 14,** chosen by family (`Helvetica`, `Times`, `Courier`, `Symbol`, `ZapfDingbats`) and by weight and slant in `TextStyle`, never embedded.
- **Their metrics compiled in:** widths and kerning pairs from Adobe's AFM files, as generated tables, so nothing is read from disk. Adobe's notice goes into `THIRD-PARTY-NOTICES.txt`, and the question of whether it suffices goes on the owner's private list for the lawyer.
- **Kerning on by default,** written with PDF's `TJ`, and off with `TextStyle.Kerning = false`.
- **`WinAnsiEncoding` for the text fonts:** a character outside Windows-1252, or a control character, throws an `ArgumentException` when the text is added, naming the character and where it is, as the PDF writer does now. `TextStyle.MissingCharacter = '?'` replaces such characters instead. Symbol and ZapfDingbats take their own characters, by Unicode, mapped to their encodings.
- **Built for stage 2b:** text is measured and written through an internal font interface, so 2b's embedded TrueType and OpenType fonts add an implementation and a public way of loading a font, and change nothing a caller has written.
- *Alternative:* embed a free font, such as one of the Liberation or Noto fonts, now. It would cover more characters, but needs the font reader and subsetter that are stage 2b, and would add its licence. 2b is the place for it.

**D4. Text.** Recommended:
- **`TextStyle`,** an immutable record: family, size, bold, italic, colour, underline, strikethrough, line height, letter spacing and kerning, with `With…` methods. A document has a default style, which elements inherit and change.
- **Spans:** a `Text` element holds runs in different styles, for a bold word in a sentence.
- **Wrapping:** at spaces, after hyphens, and at line breaks in the text; a word wider than the line breaks between characters. No hyphenation dictionaries.
- **Alignment:** left, centre, right and justified, with the last line of a justified paragraph left aligned.
- **Splitting across pages** between lines, with a setting for the fewest lines left at the bottom or carried to the top (widows and orphans), two by default.
- **Page numbers:** `PageNumber(format)` with `{0}` for the page and `{1}` for the total. The total is known because the whole document is laid out before anything is written (D9).
- **Truncation:** text in a fixed box that doesn't fit is cut at the last whole line, with an ellipsis if asked for, rather than overflowing.
- **Not in this stage:** right-to-left and complex scripts, which ADR 0053 keeps out; hyperlinks; columns of newspaper text.

**D5. Lines, boxes and colour.** Recommended:
- **Lines** of any width, solid, dashed or dotted, with butt, round or square ends.
- **Boxes** filled, stroked or both, with rounded corners; **ellipses** and circles, drawn as Bézier curves.
- **Colour** as RGB or grey, `Color.FromRgb`, `Color.FromHex` and `Color.Black`; no CMYK or spot colours, which printers given PDFs by Latiprimere don't need.
- **The PDF writer gains** curves, dashes, line ends, grey and colour for strokes, clipping and saving the graphics state, which are a few operators each.

**D6. Tables.** Recommended, kept simple, as ADR 0053's "simple tables" says:
- **Columns** fixed, relative (a share of what's left) or as wide as their widest content.
- **Cells** that hold any element, with `ColumnSpan` and `RowSpan`, padding, borders and a background, and alternate row colours as a table setting.
- **A header row repeated** at the top of each page the table continues on; a footer row at the end.
- **A row is never split** across pages: it moves to the next page whole. A single row taller than a page throws `DocumentLayoutException`, as D1 says.
- **Not in this stage:** cells whose content flows across a page break, and nested tables splitting across pages. A nested table is allowed, but kept whole.

**D7. Images.** Recommended:
- **JPEG and PNG,** from a stream or bytes, through the readers the PDF writer already has: JPEGs passed through without being decoded, PNGs decoded and laid over white, with EXIF orientation followed, as `PrintContent.FromJpeg` and `FromPng` do ([ADR 0047](0047-printing-images.md)).
- **Sized** by width, height or both, fitted or filled, keeping the image's shape unless both are given and `Stretch` is chosen.
- **An image used more than once,** such as a logo in every page's header, is written into the PDF once.
- **Transparent PNGs** are laid over white, as now. A soft mask, so an image shows what's under it, is left out: it's rare on the documents ADR 0053 aims at, and the PDF writer would need it for both packages.

**D8. Barcodes as shapes.** Recommended:
- **Linear:** Code 128, Code 39, EAN-13, EAN-8, UPC-A and Interleaved 2 of 5, the same as stage 1. Data checked by `BarcodeData`'s source, compiled in as the PNG decoder is, so the rules and messages are the same in both packages.
- **QR codes,** model 2, versions 1 to 40, with numeric, alphanumeric and byte modes chosen for the data, the four error correction levels, and the mask chosen by ISO/IEC 18004's penalty rules.
- **Encoded here,** internal: Code 128's code sets A, B and C switched to give the shortest symbol, the EAN and UPC patterns, and QR's Reed-Solomon codes and placement. Stage 3 reuses the same encoders to draw symbols as raster where a printer lacks the command.
- **Drawn as filled rectangles** in whole multiples of the module width, with the quiet zone each symbology needs kept clear, so they scan from any printer. A module width given in millimetres, or the symbol fitted to a width, rounded down to whole modules.
- **The human-readable line** under linear codes in Helvetica, on by default, off by a setting.
- **Data Matrix and PDF417:** question 2 below.

**D9. Output.** Recommended:
- **`ToPrintContent()`** gives `PrintContent.FromPdf` over a seekable `MemoryStream`, which a busy network printer's retry and Windows copies need, as stage 1's builders do.
- **`WritePdf(Stream)`** for a file, an HTTP response or e-mail, writing as it goes, so the output never needs to seek.
- **Laid out whole, written as it goes:** the layout of every page is worked out before the first byte is written, which the page total needs and which a document of a few dozen pages makes cheap; the images and pages are written as they come, as ADR 0045 does.
- **Metadata:** title, author, subject and the producer (Latiprimere), in the document information dictionary.
- **A limit:** 10,000 pages, as [ADR 0076](0076-second-audit-fixes.md) set for text, so a mistake in a loop can't fill memory.

**D10. The PDF writer, shared.** Recommended: extended where it is, in `Latiprimere.Ipp.Documents`, and compiled into `Latiprimere.Documents` from the same source, as ADR 0053 decided. Its new abilities (fonts by resource name, `TJ`, curves, dashes, colour, clipping, graphics state, metadata) are internal and unused by `Latiprimere.Ipp` until it needs them. `Latiprimere.Ipp`'s tests must still pass unchanged, and its output for images and text stay the same byte for byte, which a test compares.
- *Alternative:* a second writer, in this package only, which would leave the two to drift apart, and make two places to fix a bug in PDF syntax.

**D11. The package.** Recommended:
- **`Latiprimere.Documents`,** in a namespace of the same name, referencing only `Latiprimere.Abstractions`, as CONTRIBUTING's rule for document builders says. It doesn't reference `Latiprimere.Documents.Commands`; the source they share is compiled into both.
- **Released with the core packages,** with the same number, under the split licence, for .NET 10 and 11, with Native AOT and trimming, PublicAPI files, and resources through the ResX source generator, as the rest.
- **No dependency injection:** a document is a value a caller builds, not a service. `Document.Create` is a static factory, as `PrintContent.FromPdf` is.

**D12. Testing.** Recommended:
- **Layout,** on the measured tree before anything is drawn: the position and size of each element in typical and edge cases, page breaks, repeated table headers, widows and orphans, and the errors.
- **Through PDFium:** documents rendered and their pixels checked, as ADR 0045's tests do, for each element, font and colour, and a full packing slip and label.
- **Text metrics** against the AFM widths, and a line's measured width against where PDFium draws its last glyph.
- **Barcodes scanned:** each symbol rendered by PDFium and decoded by a reader written apart from the encoder, at several sizes. For QR codes that reader is question 3.
- **Barcode encoders** against published examples: GS1's for EAN and UPC, and ISO/IEC 18004's worked example for QR.
- **Byte for byte:** `Latiprimere.Ipp`'s existing PDFs unchanged by the writer's new abilities (D10), and a strict check of each new PDF's cross-reference table, as PDFium repairs broken ones without saying so.
- **Through Latiprimere:** an end-to-end scenario sending a document to the scripted IPP printer, and the Native AOT check.
- **On paper:** a document printed on the HP when the owner says, as part of the sign-off's additions.

**D13. Docs and samples.** Recommended:
- **A guide,** "Making documents", with a packing slip, an invoice and a shipping label, and what the package doesn't do (other scripts, until 2b; reports, for which stage 0's guide points elsewhere).
- **The API reference,** generated as for the other packages.
- **The Examples sample:** the guide's three documents.
- **The CLI sample:** none, as a document is code, not a file to print.
- **The demo:** a Documents page with the three sample documents, previewed through `Latiprimere.Preview` and printed to the printer chosen, as the demo is where every feature is tried ([ADR 0068](0068-demo-app.md)).
- **The changelog, plan.md, progress.md** and the API review in the PR.

**D14. Building in parts.** Recommended: stage 2 is larger than anything built in one go so far, so in five work packages on `feature/docs-stage-two`, each built, tested and shown before the next starts, in one PR at the end (D15 adds one for templates, before the docs):
1. **DS-1:** the PDF writer's new abilities, the standard 14 fonts' metrics, `Length`, `Color`, `TextStyle`, and text measured and wrapped.
2. **DS-2:** the element tree and layout: columns, rows, layers, absolute placement, the decorations, page breaks, headers, footers and page numbers.
3. **DS-3:** images, lines, boxes and ellipses, and tables.
4. **DS-4:** the barcode encoders and barcodes as shapes.
5. **DS-5:** the guide, the samples, the demo page, the API reference and review.

**D15. Templates, added by the owner.** A document can be saved as a template with placeholders, in Latiprimere's own format with the extension `.lpdt` (the owner's `.lpd`, changed in ADR 0079 so it can't be taken for the LPD printing protocol), and built again from the template and an object of the type the template expects. This changes two things here, and leaves the rest to its own ADR:
- **The element tree is public data.** D1's tree is made of public element types holding values, not callbacks, so a document made in code can be saved as a template, and a template read back into the same tree. Placeholders are values in that tree, beside literal text, numbers and images.
- **A work package for templates,** after DS-4 and before the docs, so the guide, the samples and the demo cover templates too.

How the format, the placeholders, the binding to a type and the checks work is for [ADR 0079](0079-document-templates.md), accepted before the templates' work package starts.

### The owner's answers

Owner, 2026-12-10: "Accept as recommended".

1. **The API's shape (D1):** a tree of flowing elements with absolute placement beside it.
2. **Data Matrix and PDF417 (D8):** in this stage, after QR, as DS-4's second half, so stage 2 offers every symbology stage 1 does.
3. **A test-only barcode reader (D12):** ZXing.Net (Apache 2.0), referenced by the test project only, never by a package, to scan the rendered symbols.
4. **Adobe's font metrics (D3):** compiled in under Adobe's notice, without waiting for the lawyer; the question is on the lawyer's list.
5. **The work packages (D14):** in one PR, each shown before the next.

## Consequences

- **A new package, `Latiprimere.Documents`,** beside the core and stage 1, which no core package references. The core and its API don't change.
- **The PDF writer gains a second user and new abilities,** as ADR 0053 planned. A change to it must keep both packages building and passing, and `Latiprimere.Ipp`'s output unchanged.
- **The barcode checks' source is compiled into a second package,** and the new barcode encoders are written to be shared with stage 3.
- **Western European text only,** until stage 2b. The guide says so, and points to stage 0's libraries for anything else in the meantime.
- **Not PDF/A,** as the standard 14 aren't embedded. Stage 2b's embedded fonts make it possible later.
- **Risks:**
  - **scope creep,** towards a general layout engine. The print-first line of ADR 0053 and the "not in this stage" lists above guard against it;
  - **layout bugs that only show on some content,** such as a row exactly the height left on a page. The layout tests target these boundaries;
  - **a PDF reader that substitutes a different font** for one of the standard 14 when printing a PDF directly, with slightly different widths, so a line may end a little earlier or later than measured. Readers and printers use metric-compatible fonts for them, and PDFium's are Adobe's widths.
- **Templates (D15) make the element tree a format as well as an API:** a type or property renamed after a release breaks saved `.lpdt` files, not only code, so the API review treats it as both.
- **plan.md** marks stage 2 as chosen, and built when it is.

## Amendment, 2026-12-10: as built

Where DS-6 differs from D13, for the owner to confirm when reviewing the PR:

- **The demo:** the sample documents are a Document kind on the Print tab rather than a page of their own, with templates beside them ([ADR 0079](0079-document-templates.md)'s amendment), so they are previewed through `Latiprimere.Preview` and printed with every option the tab has.
- **The CLI sample:** `print-template`, from ADR 0079's T10, as a document in code still has no file to print.
- **The API reference** leaves out the references to the decision records, such as "(ADR 0078, D8)", that the package's comments give for its maintainers. The rule is in the reference's generator, so it holds for every package.
- **A sharp edge, in the guide:** a barcode with no module width is fitted to the width it's given, so in a row's `AutoItem` it takes the whole row. The guide's samples give it `Item(width)`, and the guide says why.

## Amendment, 2026-12-10: the API review

Decided (owner: "Accept all four"), from the [API review of Latiprimere.Documents](../api-review-documents.md):

- **One `QrErrorCorrection`,** in `Latiprimere.Abstractions` as `Latiprimere.QrErrorCorrection`, used by this package's barcodes and by `Latiprimere.Documents.Commands`, rather than an enum of that name in each, which an app using both namespaces couldn't name without qualifying it. Neither package had shipped it.
- **D9, output:** `Document.WritePdfAsync(stream, cancellationToken)` beside `WritePdf`, for a stream that refuses synchronous writes, such as an ASP.NET Core response's body. It lays the document out and writes it in memory, then copies it to the stream without blocking; `WritePdf` is for files and attachments.
- **The plain names UI frameworks also use,** such as `Color`, `FontFamily` and `TextAlignment`, are kept.

## Amendment, 2026-12-20: one Panel, with modes

Accepted (owner: "Accept and start"), after the owner, trying the designer, asked for the column and row elements to be renamed, "confusing with the table, which should be a holder of columns and rows", and then: "The distinct panel types should really be different modes of a single 'Panel' type - allowing the user to choose between 'Stack vertically', 'Stack horizontally', 'Absolute Positioning'. The overlay is simply a Z-index for the elements within the panel. We could also include a 'Flow Horizontally' and 'Flow Vertically' modes", and, on keeping the library as it is: "Make it a panel in the library and let's do this properly." The package has only been published as a preview, which no one uses yet, so nothing is kept for compatibility.

**Why:** D1's four containers, `Column`, `Row`, `Layers` and `Absolute`, are one idea, a holder of elements, with four ways of placing them. Each has its own type, builder, template name and item type, so turning a column into a row means rebuilding it, and in the designer "Column" and "Row" read as a table's. A table stays the one element with rows and columns.

**The decision:**

1. **`PanelElement` replaces `ColumnElement`, `RowElement`, `LayersElement` and `AbsoluteElement`,** with `RowItem` and `AbsoluteItem` replaced by one `PanelItem`. A panel has:
   - `Mode`, a `PanelMode`: `StackVertically`, `StackHorizontally`, `Absolute`, `FlowHorizontally` or `FlowVertically`;
   - `Items`, its `PanelItem`s, in order: the reading order when stacking or flowing, and the drawing order, later on top, when they overlap;
   - `Spacing`, between items along the way they go, and `LineSpacing`, between the lines or columns of a flow.

   A panel has no size of its own: like any element, it's sized by the size decoration around it, so `AbsoluteElement`'s `Width` and `Height` go.
2. **A `PanelItem` holds an element and its placement,** only what the panel's mode uses:
   - `Width`, an `ItemWidth`: automatic, fixed, or, when stacking horizontally, a share of what's left, as `RowItem`'s was;
   - `X`, `Y` and `Height`, for `Absolute`, with `Width` automatic meaning to the panel's right edge, as `AbsoluteItem`'s was;
   - `Fill`, for `Absolute`: the item covers the whole panel, whatever its `X`, `Y`, `Width` and `Height`, and the panel is at least as tall as the tallest filling item, which is what `Layers` did. A box behind text that always fits it is two filling items.

   The validator refuses a placement the mode doesn't use, naming it, such as a share in a flow or an `X` in a stack, rather than ignoring it; changing a panel's mode is the designer's job, which converts its items.
3. **Overlap is drawing order,** not a mode: in `Absolute`, items that overlap are drawn in order, the last on top, so bringing one to the front is moving it last.
4. **The three modes from today lay out as their elements did:** `StackVertically` as `Column`, splitting across pages between its items and within one that can split; `StackHorizontally` as `Row`; `Absolute` as `Absolute`, with `Layers` folded in through `Fill`.
5. **Two new modes, for repeated blocks such as cards, badges and labels from a collection:**
   - **`FlowHorizontally`:** each item at its width, automatic being its natural width up to the panel's, along a line, `Spacing` apart, starting a new line when the next doesn't fit; lines `LineSpacing` apart, each as tall as its tallest item, its items at its top unless their alignment says otherwise. At a page break, a whole line goes to the next page; a line is never split, and an item taller than a page throws `DocumentLayoutException`, as a row's does.
   - **`FlowVertically`:** items down a column, starting a new column to the right when the next doesn't fit the height; each column as wide as its widest item, `LineSpacing` apart. The height is the panel's, when a size gives it one, and otherwise what's left on the page, the flow going on to the next page when the width runs out. An item is never split across columns.

   Neither splits an item: what's flowed is meant to be kept whole.
6. **Repeated items:** in a stack or a flow, an item whose element repeats (ADR 0079) becomes one item for each repetition, each with the item's placement, so a card repeated over a collection flows as cards. In `Absolute`, where the repetitions would all be at one place, the repetitions are stacked vertically in the one item, as they are now.
7. **The builders:** `ContainerBuilder`'s `Column`, `Row`, `Layers` and `Absolute`, and their builders, are replaced by one method for each mode, each making a panel: `StackVertically(...)`, whose builder adds elements directly, as `Column`'s did; and `StackHorizontally(...)`, `Absolute(...)`, `FlowHorizontally(...)` and `FlowVertically(...)`, whose `PanelBuilder` adds items: `Item()`, `Item(width)` and `Item(share)` for a stack or flow, `At(x, y, width, height)` and `Fill()` for `Absolute`, each going on to the item's element as `RowBuilder.Item` does now. A document's header, content and footer are vertical stacks, as they were columns. D1's example becomes `header.StackHorizontally(row => ...)`.
8. **The template format** ([ADR 0079](0079-document-templates.md)) has one element type, `panel`, with `mode`, `items`, `spacing` and `lineSpacing`, each item with `width`, `x`, `y`, `height`, `fill` and `content`; `column`, `row`, `layers` and `absolute` go from it and from `docs/schemas/document-template-1.json`. The format keeps version 1: nothing has been saved in it that has to be read.
9. **Breaking, and recorded so:** the changelog's Unreleased section says what's removed and what replaces it, and `PublicAPI.Shipped.txt` keeps the old types as removed.

**Testing (D12):** each mode laid out, at a page break and not; the three modes from today giving the pages the old elements gave, in the tests that drew them; filling items; drawing order; a horizontal flow wrapping, splitting between lines and refusing an item too tall; a vertical flow filling a fixed height and a page; repeated items flowing; placements refused in modes that don't use them; templates written and read back with every mode; and the builders.

**Docs (D13):** the guides on making documents and on the template format, the API reference, and the samples, in their new names.

**The parts,** each shown to the owner before the next, on `feature/designer-toolbox-drag-drop` unless the owner makes a branch for it:

- **P1, the panel:** `PanelElement`, `PanelItem` and `PanelMode` with the three modes from today and `Fill`, in place of the four containers, through the layout, the validator, the builders, the templates, the schema, the samples and the docs; the designer moved onto it as it stands, its names changed in VD-7g.
- **P2, the flows:** `FlowHorizontally`, then `FlowVertically`, in the layout, the builders and the templates.

### What building found: P1, the panel

Built, for the owner to review, with these choices made while building:

- **Panels place their items as before.** The three modes lay out with the code the column, row and absolute elements had, and every test that drew pages with those elements draws the same pages with panels. Layers are a panel placing its items absolutely, each with `Fill`: the panel is as tall as the tallest filling item, or as far down as a placed one reaches, whichever is more.
- **An item's placement is nullable,** so "the mode's own" is told apart from a value given: no width is a share of 1 when stacking horizontally and the rest of the panel's width when placed; no `X` or `Y` is the panel's left or top. A placed item's width is an `ItemWidth`, fixed or automatic, so the same type serves both modes; an automatic one is as wide as its content.
- **The validator names the placement a mode doesn't use,** as "An item of a panel stacked vertically can't have a width: the panel's mode doesn't use it."
- **`PanelElement.Stacked(elements, spacing)`** makes a vertical stack of elements, which the builders, the template filler and the designer all needed where they made a column before.
- **The builders** keep their item methods: `HorizontalStackBuilder` has `Item()`, `Item(width)`, `RelativeItem(share)` and `AutoItem()`, as `RowBuilder` had, rather than the `Item(share)` this amendment sketched, so only the names of the containers change in code that uses them. `Absolute(build, width, height)` keeps its width and height, putting a size around the panel.
- **The schema and the template format** have one `panelElement`, and `packing-slip-v1.lpdt`, the file ADR 0079's T9 keeps from format version 1, was rewritten once with panels: no one used the preview, and the format keeps its number. From 1.0, it is never saved again.
- **The designer,** moved onto panels as it stands, shows a panel stacked vertically as a column, one stacked horizontally as a row, one whose items all fill it as layers, and any other placing its items absolutely as placed items, with the names and tiles it had, until VD-7g, built on 2026-12-22, which has one Panel with its mode. A new placed item is at the panel's top left, 30 mm wide, as before; one put into layers fills them.
- **The old types' files,** `ColumnElement.cs`, `RowElement.cs`, `RowItem.cs`, `LayersElement.cs`, `AbsoluteElement.cs`, `AbsoluteItem.cs` and `LayersBuilder.cs`, were deleted with the owner's go-ahead ("Delete them"), their members listed as removed in the public API files, and the API reference regenerated.

### What building found: P2, the flows, 2026-12-22

Built, for the owner to review, with these choices made while building:

- **Items stretch to their line's height** in a horizontal flow, as they do side by side in a stack, so cards' borders and backgrounds line up. Their content stays at the top unless its alignment says otherwise.
- **An item with no width takes its column's** in a vertical flow: its own natural width decides how wide the column is, and then it fills it. A fixed width stays as given.
- **Where nothing can go on to another page,** such as a flow with a fixed height, what doesn't fit is cut at the last whole line or column, as a stack cuts what's past its height. Where there's no height limit, such as in a header, a vertical flow is one column.
- **An item too tall or too wide is named itself** in the `DocumentLayoutException`, not the panel it's in.
- **A page break in a flow does nothing,** as in a horizontal stack.
- **`FlowBuilder`** has `Item()` and `Item(width)`, for both flows, apart from the stack's builder, so a share can't be asked for where the validator would refuse it. `FlowHorizontally(build, spacing, lineSpacing)` and `FlowVertically(build, spacing, columnSpacing)` make them; the panel keeps both as `Spacing` and `LineSpacing`.
- **`PanelMode`'s numbers:** `Absolute` stays 2, and the flows are 3 and 4.

## Amendment, 2026-12-21: table lines, column alignment, and printing a template

Accepted (owner: "Accept and start"), with [ADR 0081](0081-visual-document-designer.md)'s amendment of 2026-12-21, after the owner found an invoice template "was not straightforward to use", with the goal "for the end user to be able to print a class instance/object to the printer and be able to get a formatted printout from the template." The package is a preview no one uses, so the changes below break its API and template format, recorded in the changelog.

**Why:** an invoice's table has lines between its rows and columns and right-aligned money. A table has neither: each cell's text needs a border and an alignment of its own, so a table of lines and a heading row is dozens of decorations, and a column added later has none. And a filled template takes three calls to print, with the paper size given twice.

**The decision:**

1. **A table's columns are `TableColumn`s,** in place of `ItemWidth`s: each a `Width`, the `ItemWidth` it was, and an `Alignment`, a `HorizontalAlignment?`. A column's alignment places each of its cells' content as an alignment decoration around it would, its content at its own width; a cell whose content is aligned, or text with an alignment of its own other than left, keeps its own. `null`, the default, leaves the content as it is.
2. **`TableElement.Lines`, a `TableLines?`,** `null` for none:
   - `Outer`, around the table; `BetweenRows`; `BetweenColumns`; and `UnderHeader`, between the header rows and the body, each a `bool`;
   - `Thickness`, a `Length`, `Color` and `Style`, a `LineStyle`, for all of them.

   Lines are drawn on the cells' edges, inside the cells' padding, and never across a cell that spans them. On a page the table continues on, the outer line closes at the page's foot and opens at the next page's head, and the line under the header is drawn under the repeated header rows.
3. **`TableElement.HeaderBackground`, a `Color?`,** behind the header rows, with `AlternateRowBackground` for the body's.
4. **Printing a document or a template, in one call:** extensions on `IPrinter` in `Latiprimere.Documents`:
   - `PrintAsync(this IPrinter printer, Document document, PrintOptions? options = null, CancellationToken cancellationToken = default)`, which submits the document with its page's paper size where the options give none;
   - `PrintAsync<T>(this IPrinter printer, DocumentTemplate<T> template, T model, PrintOptions? options = null, CancellationToken cancellationToken = default)`, which builds the document from the model and prints it.

   Each returns the `IPrintJob`. `SubmitAsync` with `ToPrintContent` stays for those who want the content themselves.
5. **In the builders:** `TableColumnsBuilder`'s `Fixed`, `Relative` and `Auto` take an optional alignment, `table.Lines(...)` sets the lines, and `table.HeaderBackground(...)` the header's background.
6. **In the template file,** a column is `{ "width": <width>, "alignment": "right" }`, its alignment left out when it has none; a table has `"lines": { "outer": true, "betweenRows": true, "betweenColumns": false, "underHeader": true, "thickness": 0.5, "color": "#000000", "style": "solid" }`, each left out at its default, and `"headerBackground"`. The format keeps version 1, as with the panel: no one has templates to keep. The schema and the source generator's check follow.

**Rejected:** lines on each cell, as a cell's border, which an invoice's table would need on every cell again, and which two neighbouring cells would draw twice; a column's style beyond its alignment, as a cell's text style already does that, and the header style does it for the header.

**The order:** built before ADR 0081's VD-8 step 4, which shows these in the designer; `PrintAsync` before step 6's guide.

### What building found: table lines, column alignment and printing, 2026-12-21

Built, for the owner to review, with these choices made while building:

- **A column's alignment is the layout's own.** Each cell's content, where its column has an alignment and the content isn't aligned across already, nor text aligned other than left, is put in an alignment decoration the layout makes once for the table and draws with. The content is still the element it was, so the designer still finds it, and the template is unchanged. Text in a right-aligned column is placed at its own width, so a cell of several lines is right-aligned as a block, its lines left-aligned within it; a value on one line, as money is, ends at the column's edge.
- **Lines are drawn after the cells, centred on their edges,** each cell drawing its left edge after the first column and its top edge between rows or under the header, so a spanning cell has no line across it and no edge is drawn twice. The lines around the table have square caps, so the corners close. On each page, they're drawn around what's there, the header repeated included.
- **`TableColumn.Fixed`, `Relative` and `Auto`** make columns as the builder's methods do, which take the same optional alignment.
- **`PrintAsync` is four overloads, not two with optional parameters,** as `PrintJobExtensions` does, so more can be added without breaking compiled callers (RS0026): `PrintAsync(document)`, `PrintAsync(document, options, cancellationToken)`, `PrintAsync(template, model)` and `PrintAsync(template, model, options, cancellationToken)`, in `DocumentPrinting`. The paper is the page's only where the options name none.
- **`packing-slip-v1.lpdt`**, the file kept from format version 1, was rewritten again, its one table's columns as objects: the preview's format changed before anyone used it.
- **The guides and samples** print with `PrintAsync`, and the template file format guide describes the columns, the lines and the header background.
