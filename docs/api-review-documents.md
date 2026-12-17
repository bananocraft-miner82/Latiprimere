# API review of Latiprimere.Documents and its templates

> Status: **Decided** (owner, 2026-12-10: "Accept all four"), and built, with the PR of documents stage 2 ([ADR 0078](decisions/0078-documents-page-model-and-pdf.md), D13, and [ADR 0079](decisions/0079-document-templates.md), T5 and the consequences), as an addendum to the [1.0 review](api-review-1.0.md) ([ADR 0040](decisions/0040-api-review-1-0.md)).

## Why now

After 1.0, a rename or a change to a type waits for a major version ([ADR 0044](decisions/0044-room-to-grow-after-1-0.md)), and the template format has a second contract: a name in a saved file can't change without a new format version and a reader kept for the old one (ADR 0079, T5). Everything here is in `PublicAPI.Unshipped.txt`, and no template has been saved by a release, so it can all still change freely.

## What it adds

A new package, `Latiprimere.Documents`, referencing only `Latiprimere.Abstractions`. After decision 1, `QrErrorCorrection` moves to `Latiprimere.Abstractions`, as `Latiprimere.QrErrorCorrection`, from both document packages; no other package's public API changes.

| Area | What it is |
|---|---|
| `Document`, `DocumentBuilder`, `PageSettings` | `Document.Create(page, build)`; `ToPrintContent()`, `WritePdf(stream)`, `WritePdfAsync(stream)`, `ToPdf()`, `CountPages()`; `Document.MaxPages`, 10,000. `PageSettings.For(size)`, `ForPrinter(capabilities, size)`, `WithMargins`, `Landscape()`, `Borderless()` |
| Builders | `ContainerBuilder`, with `ElementSlot`, `ColumnBuilder`, `RowBuilder`, `LayersBuilder`, `AbsoluteBuilder`, `TableBuilder`, `TableColumnsBuilder`, `TableRowBuilder` and `TextBuilder`, each method adding an element or wrapping the next |
| Values | `Length`, `Edges`, `Color`, `TextStyle`, `FontFamily`, `TextAlignment`, `HorizontalAlignment`, `VerticalAlignment`, `DocumentImage`, `Placeholder` |
| The tree, in `Latiprimere.Documents.Elements` | A record for each of the 21 kinds of element, with `DocumentElement` and `DecorationElement` under them; `TextRun` and its three kinds; `RowItem`, `AbsoluteItem`, `TableRow`, `TableCell`, `ItemWidth`; and the enums `BarcodeKind`, `ImageFit`, `ItemSizing`, `LineCap`, `LineDirection`, `LineStyle` |
| Templates, in `Latiprimere.Documents.Templates` | `DocumentTemplate` and `DocumentTemplate<TModel>`, `DocumentModel`, `DocumentModelContext` and `[DocumentModel]`, `DocumentModelType<T>`, `DocumentModelProperty` and its kind, `DocumentTemplateLimits`, `DocumentTemplateException` and `DocumentTemplateProblem`; `Load` and `LoadAsync`; `FileExtension`, `MediaType`, `FormatVersion` |
| Errors | `DocumentLayoutException`; `ArgumentException` for a character the fonts don't have, or barcode data that's wrong, when it's added |
| The source generator | `LPDT001` to `LPDT004` on models, `LPDT010` to `LPDT012` on templates |
| The format | `manifest.json` and `document.json`, described in [The template file format](site/guides/template-file-format.md), with its schema in [docs/schemas](schemas/document-template-1.json) |

## Overall

The shape holds. Everything a caller builds is immutable once built: a `Document` and a `DocumentTemplate` can be shared across threads, and the element records are positional or init-only. No third-party type is public, and nothing needs reflection, so it all works with trimming and Native AOT, which the AOT check covers with a template loaded, filled and printed.

Checked and fine as they are:

- **A document is a value, not a service,** with a static factory, as `PrintContent.FromPdf` is, and no dependency injection (ADR 0078, D11).
- **The element tree is public,** so a designer, or an application of its own, can read a template's tree and build one without the builders. Its names are the format's, in C# form.
- **Lengths are a `Length`,** not `double` millimetres as `MediaSize` and `PageMargins` are, as documents mix millimetres, points and inches; `PageSettings.ForPrinter` turns the printer's `PageMargins` into `Edges`.
- **Streams aren't disposed** by `WritePdf`, `Save` or `Load`, as `PrintContent` doesn't dispose its own.
- **`Placeholder.For(path, format, defaultValue)`:** the parameter can't be named `default`, a keyword, so it's `defaultValue`, read back as `Placeholder.Default`.
- **Constants:** `Document.MaxPages`, `Placeholder.MaxFormatLength`, `DocumentTemplate.FormatVersion`, `FileExtension` and `MediaType` are `const`, as `PreviewDocument.MaxImageBytes` is. Each is fixed by the format or by a decision, so a caller compiled against one value never sees another.
- **The format's names** are camelCase, lengths are points as numbers or text with a unit, and defaults are left out, so a saved file is short and reads well in a diff.
- **Added after the review:** `DocumentTemplateLimits.MaxBuildElements`, from the pen test's resource findings ([ADR 0079](decisions/0079-document-templates.md), amendment of 2026-12-12). An `init` property with a default, beside the other limits, so an addition rather than a change.

## Decisions

| # | Question | Decided | Breaking? |
|---|---|---|---|
| 1 | `QrErrorCorrection` in two packages | A: one enum, in `Latiprimere.Abstractions` | Yes, `Latiprimere.Documents.Commands`, unreleased |
| 2 | Writing and loading without blocking | A: `WritePdfAsync` and `LoadAsync`, built now | No, additions |
| 3 | The generator's codes, `LPD` | A: `LPDT001` and on, after the extension | Yes, unreleased |
| 4 | Names UI frameworks also use | Kept | No |
| 5 | Docs that said too much | Corrected in this PR | No |
| 6 | Additions that can wait | After 1.0, as additions | No |

### 1. `QrErrorCorrection` in two packages

**Today** `Latiprimere.Documents.Commands.QrErrorCorrection` and `Latiprimere.Documents.Elements.QrErrorCorrection` are two enums with the same four values. An application that builds both ZPL labels and PDF documents, with `using` for both namespaces, gets CS0104, "an ambiguous reference", on every use, and has to qualify one of them.

The two packages can't share one through each other: each references only `Latiprimere.Abstractions` (ADR 0072 and ADR 0078, D11). A type compiled into both from one source, as `BarcodeData` is, would be two types of one name in two assemblies, which is worse: CS0433.

- **Option A, recommended:** move it to `Latiprimere.Abstractions`, as `Latiprimere.QrErrorCorrection`, used by both. It breaks `Latiprimere.Documents.Commands`' API, which no release has shipped. Neither package's code changes beyond its `using`.
- **Option B:** rename the documents' one, such as `QrErrorCorrectionLevel`, so the two never meet. Two names for one idea.
- **Option C:** keep both, and say in the guides how to alias one.

**Recommendation:** A. **Decided:** A. `Latiprimere.QrErrorCorrection` is in `Latiprimere.Abstractions`, and both packages' copies are gone.

### 2. Writing and loading without blocking

**Today** `WritePdf(stream)` and `DocumentTemplate.Load(stream)` are synchronous. ASP.NET Core's request and response bodies refuse synchronous reads and writes by default, so `document.WritePdf(Response.Body)` throws `InvalidOperationException`, as `DocumentTemplate.Load(Request.Body)` does. ADR 0078's D9 names an HTTP response as somewhere `WritePdf` writes, and the first draft of the guide said so too; it now returns `Results.File(document.ToPdf(), "application/pdf")`, and loads uploads from `IFormFile.OpenReadStream()`, which is buffered.

- **Option A, recommended:** add `Document.WritePdfAsync(Stream, CancellationToken)`, which lays the document out as `WritePdf` does and copies each part to the stream as it's written, and `DocumentTemplate.LoadAsync` with the same overloads as `Load`, which reads the stream into memory, within `MaxSize`, without blocking, then loads it. Both are additions, so they could wait for after 1.0, but a web service is where templates from others come from.
- **Option B:** keep them synchronous, as the guides now explain.

**Recommendation:** A, in a small follow-up before 1.0. **Decided:** A, and built with this PR. `WritePdfAsync(stream, cancellationToken)` writes the PDF in memory, then copies it to the stream without blocking; `LoadAsync` has `Load`'s four overloads, with a cancellation token, and copies the file into memory within `MaxSize` without blocking. Tests use a stream that refuses synchronous reads and writes, as ASP.NET Core's do.

### 3. The generator's codes, `LPD`

**Today** the source generator reports `LPD001` to `LPD004` and `LPD010` to `LPD012`. ADR 0079's T8 turned down `.lpd` as the extension because a printing library's users could take it for the LPD protocol, and the codes carry the same three letters. A code can't be changed after 1.0 without breaking every `.editorconfig` and `#pragma` that names it.

- **Option A, recommended:** `LPDT001` and on, matching the extension, so `LPDT010` is plainly about a template.
- **Option B:** keep `LPD`, as a short prefix that nobody but Latiprimere uses for diagnostics.

**Recommendation:** A. **Decided:** A. The codes are `LPDT001` to `LPDT004` and `LPDT010` to `LPDT012`.

### 4. Names UI frameworks also use

`Color`, `FontFamily`, `TextAlignment`, `HorizontalAlignment` and `VerticalAlignment` are also in WPF, Avalonia, MAUI or `System.Drawing`, and `Document` and `Length` are common words. A file that uses both a UI framework and Latiprimere.Documents has to qualify or alias them. QuestPDF, and most libraries of this kind, use the same plain names, and the demo app, in Avalonia, needed no alias, as its documents are built in a file of their own.

**Recommendation:** keep them. Prefixed names, such as `DocumentColor`, would be longer in every document, where they're used far more than beside UI code. **Decided:** kept.

### 5. Docs that said too much

Corrected in this PR:

- **ADR 0078, D9, the guide and `WritePdf`'s own comment** named an HTTP response as somewhere `WritePdf` writes; the guide and the comment now say what works in ASP.NET Core (2).
- **ADR 0079, T2,** said JSON is read with System.Text.Json's source generation; it's read by hand, and T3 said the culture is given to `Build`; it's given with `WithCulture`. ADR 0079's amendment records both.
- **The API reference** gave the decision records' numbers, such as "(ADR 0078, D8)", on 54 of the package's 76 pages; the reference's generator now leaves them out.

### 6. Additions that can wait

After 1.0, as additions, each when someone asks: embedded fonts and other scripts (stage 2b, planned, and built so that nothing written now changes); `Build(model, culture)` beside `WithCulture`; hyperlinks; and templates that include other templates (ADR 0079, T11).
