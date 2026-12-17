# 0079: Document templates, saved as .lpdt files

- Status: Accepted
- Date: 2026-12-10

## Context

[ADR 0078](0078-documents-page-model-and-pdf.md) accepted the Documents companion's stage 2: a tree of elements, laid out and written as PDF. Accepting it, the owner added templates (2026-12-10): "it would be good to explore the opportunity to be able to save documents as templates with placeholders. We could have our own template format and extension (.lpd) for this and expect a specific type to build the document from using the template and an object." ADR 0078's D15 made the element tree public data so that it can be saved, added a work package for templates, and left their design to this record.

What templates give:
- **Layouts changed without a release:** a packing slip's address block moved, or a returns note added, by editing a file, not code.
- **Layouts kept as data:** in a database, per customer or per site, chosen at run time. A service that prints for several shops can give each its own slip.
- **One layout, many documents:** a template built once and filled with each order, the commonest use for labels, slips and invoices.
- **A visual designer later:** a designer needs a file format to save to. Templates give it one.

What constrains them:
- **Native AOT and trimming,** which every package supports (ADR 0053). Reading an arbitrary object's properties by reflection, from paths found in a file, isn't safe under trimming: the properties may have been removed. System.Text.Json solved the same problem with a source generator and a context type.
- **Templates may come from people other than the developer,** such as a customer uploading their own layout. Loading one must never run code, read files outside it, or fill memory.
- **A file outlives the code that wrote it:** a template saved by one release must load in later ones, and must never print differently without saying so.
- **The element tree** (ADR 0078, D1 and D15) holds values, not callbacks, and has public element types: containers, content and decorations. A placeholder is one more kind of value in it.

What exists:
- **`System.Text.Json`,** with source generation, AOT safe, and `System.IO.Compression`'s ZIP support, both in .NET, so the format needs no new dependency.
- **The 10,000-page limit** of ADR 0078's D9, which bounds what a repeated section can make.
- **A JSON Schema** can describe the format for editors such as Visual Studio Code, which complete and check JSON against one.
- **"LPD" already means something in printing:** the Line Printer Daemon protocol (RFC 1179), which CUPS and Windows still offer. So an `.lpd` file in a printing library could be taken for something to do with it.

## Decision

Owner, 2026-12-10, to the five questions: "1. A zip 2. Yes, allow for untyped data 3. Yes, a build warning for misspelt placeholders 4. Ok, let's go with .lpdt 5. A visual designer is absolutely what I'd like and can be its own ADR as it'll be bigger. It should be both standalone as an app and also showcased in the demo app." So T1 to T12 as recommended, with the extension `.lpdt` (T8) and the designer planned (T11). The answers are at the end.

**T1. A template is a document with placeholders, bound to a model type.** Recommended:

```csharp
// Made in code, saved once
DocumentTemplate<Order> template = DocumentTemplate.Create(OrderModels.Default.Order, PageSettings.ForPrinter(capabilities, MediaSize.A4), document =>
{
	document.Content(content =>
	{
		content.Text(Placeholder.For("Number"), TextStyle.Default.WithSize(18).Bold());
		content.Table(table =>
		{
			table.Columns(columns => columns.Relative(3).Relative(1));
			table.Header("Item", "Quantity");
			table.RowsFor("Lines", row => row.Cells(Placeholder.For("Description"), Placeholder.For("Quantity")));
		});
		content.Barcode(BarcodeKind.Code128, Placeholder.For("Number"), height: Length.FromMillimeters(15));
	});
});

template.Save(File.Create("packing-slip.lpdt"));

// Loaded and filled, perhaps by another service
DocumentTemplate<Order> slip = DocumentTemplate.Load(File.OpenRead("packing-slip.lpdt"), OrderModels.Default.Order);
Document document = slip.Build(order);
await printer.SubmitAsync(document.ToPrintContent(), PrintOptions.Default);

// The model, described at compile time
[DocumentModel(typeof(Order))]
internal sealed partial class OrderModels : DocumentModelContext;
```

- **`DocumentTemplate<TModel>`** holds the tree with its placeholders. `Build(model)` gives a `Document` (ADR 0078), with every placeholder filled, which prints, previews and saves as PDF as any document does. A template is immutable and can build documents on several threads.
- **Placeholders are explicit in code:** `Placeholder.For(path)`, never found by scanning literal strings, so text from data that happens to contain `{{` is printed as it is.
- **Any document can be saved,** with or without placeholders. One without is a template of a fixed document.
- *Alternative:* templates that take any object, read by reflection, which isn't AOT safe; or a dictionary of values only, which loses the checks of T4.

**T2. The file: a ZIP of JSON and assets.** Recommended: an `.lpdt` file is a ZIP holding:
- **`manifest.json`:** the format's version, the model type's name, the culture for formatting, the page settings, and the Latiprimere version that saved it;
- **`document.json`:** the element tree, with styles, placeholders, repetitions and conditions;
- **`assets/`:** images, named by the SHA-256 of their contents, so a logo used on every page is stored once. Stage 2b's fonts will go here too.

JSON is read and written with System.Text.Json's source generation. Its names are fixed in the format, not taken from the C# types, so renaming a property in code never breaks a file. A JSON Schema for `document.json` is published on the website and named in the file, so an editor completes and checks it.

- *Alternatives:* one JSON file with images in Base64, which is easier to keep in source control but a third larger and hard to read with a logo inside; XML, which suits mixed text and styles but has weaker schema tooling in editors and no source-generated serializer.

**T3. Placeholders, repetition and conditions.** Recommended: enough to fill a print-first document, no more:
- **A value:** `{{Customer.Name}}` in text, as a whole value or within a string (`"Order {{Number}}"`), with a .NET format after a colon: `{{Date:d}}`, `{{Total:C}}`. Formatted in the template's culture, which `Build` can override. `{{{{` writes a literal `{{`.
- **Where:** text, barcode data, and an image's source (a `byte[]`, `ReadOnlyMemory<byte>` or `Stream` property). Not sizes, colours or styles: the layout stays the template's.
- **Repetition:** `"repeat": "Lines"` on a column's content or a table's rows, over any `IEnumerable<T>` property, with paths inside it relative to each item, `$root.` to reach the model, and `$index` for the item's number. Nested repetition is allowed.
- **Conditions:** `"when": "HasDiscount"` and `"unless": "…"` on any element: shown when the value is `true`, not null, or not an empty string or collection. No comparisons, arithmetic or functions: anything worked out belongs in the model, so a template stays a layout, not a program.
- **A missing value** (null somewhere along the path) prints nothing, or the element's `"default"` if it has one.

**T4. Binding to a type, checked early.** Recommended:
- **A source generator** for `DocumentModelContext`, as System.Text.Json's is for `JsonSerializerContext`: `[DocumentModel(typeof(Order))]` on a partial class generates, for `Order` and every type reachable from it, how to read each public property, without reflection. The model's types needn't be partial or in the same assembly.
- **Checked when loaded:** `Load` checks the manifest's model name against the type given, and every placeholder's path against the model: that it exists, and that it's a value for text, a collection for `repeat`, bytes or a stream for an image. All the problems are reported together, in a `DocumentTemplateException` naming each path and where it is in the file. A template that loads never fails to bind for a reason it could have found.
- **For data without a type** (owner: "Yes, allow for untyped data"), `DocumentModel.FromJson(JsonElement)` and `FromDictionary`, so a template can be filled from an API's JSON or a CLI's file. Their paths can only be checked when the document is built, and throw then.
- **Checked when compiled, as well** (owner: "Yes, a build warning for misspelt placeholders"): `.lpdt` files in a project, as `AdditionalFiles`, checked by the generator against the model they name, so a placeholder misspelt in a template is a build warning.

**T5. Versions.** Recommended:
- **`formatVersion`, 1 to start.** Every release reads every earlier version. A file of a later version throws, saying which release it needs.
- **Nothing unknown is ignored:** an element, a property or a value this release doesn't know throws when loaded, rather than printing without it.
- **The API review covers the format too** (ADR 0078's consequences): a change to it is a new version, with a reader for the old one kept.

**T6. Safe to load from others.** Recommended, as a template may come from a customer or a database:
- **No code runs,** and no type is found by a name in the file: the model type is the caller's.
- **Nothing outside the file is read:** images come only from `assets/`; there are no paths or URLs to other files.
- **Limits,** each with a default a caller can lower or raise: the ZIP's entries and uncompressed size, with a check against compression ratios that suggest a ZIP bomb; names that would leave the archive refused; the JSON's depth; the number of elements; and the 10,000 pages a built document can make.
- **Format strings** are .NET's own, limited in length, and can't call code.

**T7. Where it lives.** Recommended: in `Latiprimere.Documents` itself, as System.Text.Json and ZIP support are in .NET. The source generator ships inside the same package as an analyzer, as System.Text.Json's does, built from a project `Latiprimere.Documents.Generators` that isn't a package of its own.

**T8. The extension.** Decided (owner: "Ok, let's go with .lpdt"): `.lpdt`, for "Latiprimere document template", rather than the `.lpd` first suggested, which a printing library's users could take for the LPD protocol. The media type for web services is `application/vnd.latiprimere.document-template+zip`.

**T9. Testing.** Recommended:
- **Round trips:** every element, style, placeholder, repetition and condition saved and loaded back to an equal tree, and a document built from a loaded template drawn the same as one built in code, pixel for pixel through PDFium.
- **Errors:** each check of T4 and limit of T6, with hostile files: ZIP bombs, names leaving the archive, deep JSON, huge repetitions, unknown elements and later versions.
- **Versions:** files of each released format version kept in the tests, and loaded by every later release.
- **The generator:** its output for models with nesting, collections, nullable values, records and types from another assembly, and its warnings for `.lpdt` files.
- **Native AOT:** a template loaded, bound and printed in the Native AOT check.

**T10. Docs and samples.** Recommended:
- **A guide,** "Document templates", with the packing slip from ADR 0078's guide saved as a template, filled from an `Order`, and filled again from JSON.
- **The JSON Schema** on the website, and the format described in the reference.
- **The Examples sample:** the packing slip template, saved and filled.
- **The CLI sample:** `print-template <printer-id> <file.lpdt> <data.json>`, filling a template from a JSON file, with `print`'s options.
- **The demo's Documents page** (ADR 0078, D13): opening an `.lpdt` file, listing its placeholders, filling them from sample data or JSON, previewing and printing.

**T11. Not now.** A visual designer, which the owner wants, "both standalone as an app and also showcased in the demo app", in an ADR of its own, as it is larger than templates; it saves `.lpdt` files, so it builds on this format. Also not now: expressions and functions in templates; templates including other templates; translated text within a template. Each would be its own record if wanted.

**T12. When.** Recommended: DS-5, after ADR 0078's DS-4 and before the docs, which become DS-6. In two halves, each shown before the next: the format, loading, saving, placeholders and limits; then the source generator and its checks.

### The owner's answers

Owner, 2026-12-10:

1. **The container (T2):** "A zip".
2. **Models without a type (T4):** "Yes, allow for untyped data": `DocumentModel.FromJson` and `FromDictionary` beside typed models.
3. **Checking at compile time (T4):** "Yes, a build warning for misspelt placeholders".
4. **The extension (T8):** "Ok, let's go with .lpdt".
5. **A visual designer (T11):** "absolutely what I'd like and can be its own ADR as it'll be bigger. It should be both standalone as an app and also showcased in the demo app." Added to plan.md.

## Consequences

- **`Latiprimere.Documents` gains a file format,** which, like a public API, can only grow: a change is a new version, and old files keep loading.
- **The element tree's public types are fixed by two contracts,** the C# API and the format's names, which the API review checks together.
- **The package ships a source generator,** the first in Latiprimere, with its own tests, and an analyzer inside the package.
- **Templates from others are safe to load** within the limits of T6, which the guide sets out, with how to lower them for uploads.
- **plan.md** lists templates under stage 2, as DS-5, and the visual designer as an item of its own, which reads and writes this format.

## Amendment, 2026-12-10: as built

Where DS-5 and DS-6 differ from the decision above, for the owner to confirm when reviewing the PR:

- **T2, the JSON:** read with `JsonDocument` and written with `Utf8JsonWriter`, by hand, rather than with System.Text.Json's source generation. Its names are still fixed in the format, not taken from the C# types. Reading by hand lets every name a release doesn't know be refused, with where it is in the file, as T5 asks, and keeps the defaults out of the files saved, which a serializer's contract types would need attributes and converters for. Neither needs reflection, so templates still work with trimming and Native AOT.
- **T2, the schema:** `docs/schemas/document-template-1.json`, a draft-07 JSON Schema of `document.json`, which every saved file names in `$schema`. The tests check every file the library saves against it, and that it refuses what the reader refuses. The website has to serve it at `https://latiprimere.com/schemas/document-template-1.json`, which is the website's repository to do.
- **T3, the culture:** given once, on the template, with `WithCulture`, rather than to `Build`. A template is immutable, so a culture of its own per use is one call: `template.WithCulture(culture).Build(model)`.
- **T10, the format described:** in a guide, "The template file format", rather than in the API reference, which is generated afresh from the code each time.
- **T10, the demo:** a Document kind on the Print tab, rather than a page of its own, so documents are previewed and printed with every option the tab has for PDFs. It offers the three sample documents, the packing slip made from a template filled from JSON; a `.lpdt` file opened, with its placeholders listed, filled from the sample order or a JSON file chosen; and the sample saved as a template.

## Amendment, 2026-12-10: the API review

Decided (owner: "Accept all four"), from the [API review of Latiprimere.Documents](../api-review-documents.md):

- **Loading without blocking:** `DocumentTemplate.LoadAsync`, with `Load`'s four overloads and a cancellation token, for a stream that refuses synchronous reads, such as an ASP.NET Core request's body. It copies the file into memory within `MaxSize` without blocking, then loads it as `Load` does, with the same checks and exceptions.
- **The generator's codes** are `LPDT001` to `LPDT004` and `LPDT010` to `LPDT012`, after the extension, rather than `LPD`, the letters turned down for the extension in T8. They can't change after 1.0 without breaking every `.editorconfig` and `#pragma` that names them.

## Amendment, 2026-12-12: the pen test's resource findings

Decided (owner: "Yes, all six"), from a security report of uncontrolled resource consumption. T6's limits bounded what a file holds, but not everything it could make or ask for:

- **What a template makes:** `DocumentTemplateLimits.MaxBuildElements`, 1,000,000 by default, counts the elements, runs, rows and cells `Build` makes, after every repeat is filled, as repeats nested in each other multiply. `WithCulture` keeps it. An image from the model that a repeat shows on every line, such as a logo, is decoded once and shared.
- **Counted before unpacking:** the ZIP's entries are counted from its central directory before any is opened, so `MaxEntries` holds whatever the archive's other records say.
- **Refused whatever the limits:** a placeholder's format asking for more than two digits of precision (`F100`); a page-number format over 64 characters, or with a width or precision over two digits. Each part a text's placeholders split it into now counts towards `MaxElements`, as it is a run.
- **Laying out:** a document that would lay out more than 25 million elements, counting headers and footers on every page and each time it is laid out again for its page count, is refused with a `DocumentLayoutException`. Measured, 32,000 paragraphs lay out in under a second, and the hostile case, a large header on 9,000 pages, about five seconds to refuse; the 5 million first proposed would have refused real documents. A table's cells are placed, and its automatic columns measured, once for the layout rather than on every page it is on, which had made a long table's cost grow with the square of its rows: 16,000 rows took 4.5 seconds, and take 0.4 now.
- **Images:** `DocumentImage.FromStream` reads a PNG's or JPEG's start and refuses one that isn't an image, or a PNG too large, before reading the rest; an interlaced PNG is refused if unpacking it would take more than 256 MiB; and an image in a JSON model is refused by its base64 length before it is decoded.
- **Barcodes:** Code 128 and Code 39 hold up to 256 characters, and PDF417 data is checked against the most a symbol holds before its codewords are built.

Outside templates, from the same report: a preview refuses a document of more than 10,000 pages and can be cancelled while it is opened; an IPP raster page is limited to 1.2 billion pixels in all, as well as 100,000 each way; mDNS discovery keeps at most 1,000 services from a browse, the one looked for always among them; and a saved DEVMODE is cut to the size its header gives.
