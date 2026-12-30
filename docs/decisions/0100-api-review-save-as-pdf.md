# 0100: Public API review of Save as PDF

- Status: Accepted (owner, 2026-12-30: "Accept ADR 0100")
- Date: 2026-12-30

## Context

Save as PDF ([ADR 0098](0098-save-as-pdf-in-the-print-dialog.md)) adds to two packages. None of it has been published, so it can still change freely; once it is, a rename or a removal waits for a major version ([ADR 0044](0044-room-to-grow-after-1-0.md)). This review adds to that of the print dialog ([ADR 0097](0097-api-review-print-dialog.md)). It was done by writing the guide's example and the demo's use of it, and from what `Latiprimere.Preview` needed.

| Package | New |
|---|---|
| `Latiprimere.Dialogs.Avalonia` | `PrintDialog.OffersSaveAsPdf`, `SavedPdf` with `FileName` and `LocalPath` |
| `Latiprimere.Abstractions` | `IPdfComposer`, `PdfSheet`, `PdfPlacement`, `PdfComposeOptions` |
| `Latiprimere.Rendering.Pdfium` | `PdfiumRasterizer` implements `IPdfComposer` |

## Decision

**Publish it as it is.** Telling a saved file from a printed job takes one `if`, and an app that only checks for `null` needs no change.

## Looked at, and kept

- **`SavedPdf` through `GetFeature`,** as for every other thing only some jobs have. An app that overlooks it follows a job that has finished, which does no harm.
- **`SavedPdf` is a class, not a record.** Nobody compares two, and a record would add equality to the API for good.
- **`LocalPath` can be `null`.** In a sandbox the system gives an app no path. `FileName` is always there to show.
- **The job's `PrinterId` isn't documented.** It is `pdf:file`, but an app should ask for `SavedPdf` rather than compare IDs. The guide says the printer isn't in the catalog.
- **`OffersSaveAsPdf` is one switch for both ways of saving.** An app that doesn't want files wants neither. A second one can be added later.
- **`PdfPlacement` counts from the top left, in points,** as `RasterBand` counts from the top, not from the bottom left as inside a PDF. It is stretched to its rectangle rather than fitted, so the caller, who knows the layout, decides.
- **`PdfPlacement` is a record struct with its values in the constructor.** Another value would have to be a property of its own, not a constructor parameter, which would break callers.
- **`IPdfComposer.Compose` blocks, as `IPdfCombiner.Combine` does,** since PDFium does. Unlike `Combine`, it takes a token, as a long document takes seconds.
- **A hidden layer is a `PrintException`,** in `Compose` and now in `Combine` too. An app can only show the message, which names the page. A type of its own can be derived from it later.
- **A protected PDF is a `PrintException` in `Compose`** when its password isn't given, since the review of 2026-12-30. Giving the password says that the caller knows the new PDF has none.
- **No public way to make a PDF with print settings without the dialog.** ADR 0098 leaves that out (D7). `IPdfComposer` is there for an app that lays its own pages out.

## Consequences

- Nobody has to change anything, as none of it has been published.
- `IPdfComposer` can gain members only with a default implementation, as an app may implement it.
- `IPdfCombiner.Combine`, which is published, refuses a PDF it used to combine wrongly. The changelog says so.
