# API review of documents on label and receipt printers

> Status: **Decided** (owner, 2026-12-25: "Accept all four"), with RD-5 of documents stage 3 ([ADR 0090](decisions/0090-documents-as-zpl-and-esc-pos.md)), as an addendum to the [Documents review](api-review-documents.md). Built as recommended, so nothing changed.

## Why now

Everything here is in `PublicAPI.Unshipped.txt`, and the Documents packages are previews with no users, so it can all still change freely. After 1.0, a rename waits for a major version ([ADR 0044](decisions/0044-room-to-grow-after-1-0.md)).

## What it adds

| Package | Members |
|---|---|
| `Latiprimere.Documents.Rendering`, new | `document.ToZplLabels(rasterizer, settings = null, options = null)`, a `ZplLabel` for each page; `document.ToEscPosReceipt(rasterizer, settings = null, options = null)`, an `EscPosReceipt`; `DocumentRasterOptions`, a record with `ImageConversion` and `Default` |
| `Latiprimere.Documents` | `PageSettings.ForRoll(width)` and `IsRoll`; `Document.GetPaper()` |
| `Latiprimere.Documents.Commands` | `ZplLabel.Combine(labels, copies)` |

The template format gains `"roll": true` on a page, in version 1 still.

## Overall

The shape holds. Checked and fine as they are:

- **The builders come back, not finished print content,** as decided with ADR 0090, so cutting, the cash drawer, copies and raw commands work as they do for a label built by hand.
- **The rasteriser is the first argument and has no default,** as `PrintPreview` takes one, so the package needn't bring PDFium.
- **The settings are the builders' own,** `ZplLabelSettings` and `EscPosSettings`, so the resolution is set in one place, whichever way a label is made.
- **Nothing is cut off silently.** What doesn't fit a page, what the printer can't reach and bars thinner than a dot are all `DocumentLayoutException`, as in the rest of `Latiprimere.Documents`.
- **`DocumentRasterOptions` is a record,** though it has one property, so another can be added after 1.0. A parameter added to a method would break compiled callers.
- **`GetPaper()` is a method,** as it lays the document out, and is named as `PreviewDocument.Paper` is.

## Decisions

| # | Question | Decided | Breaking? |
|---|---|---|---|
| 1 | A roll's `PageSettings.Size` is 5,080 mm long | A: keep it, with `IsRoll` and `GetPaper()` | No |
| 2 | A size in `ZplLabelSettings` is refused | A: keep refusing it | No |
| 3 | `Combine(labels, copies)` prints each label's copies together | A: keep it | No |
| 4 | Rendering can't be cancelled | A: leave it, as an addition for later | No |

### 1. A roll's `PageSettings.Size` is 5,080 mm long

A page on a roll has no length until it is laid out, but `Size` is a `MediaSize`, which needs one. As built, it is the longest a page may be. Our own CLI and designer app both printed with `Page.Size`, which would have asked for 5 metres of paper, so others may too.

- **Option A, recommended:** keep it. `IsRoll` says so, `GetPaper()` gives the paper to print on, `PrintAsync` uses it, and the reference and guide say which to use.
- **Option B:** make `Size` throw on a roll, and add a `Width` to read instead. Nobody prints 5 metres by mistake, but reading a property then throws, which .NET's guidelines advise against.

### 2. A size in `ZplLabelSettings` is refused

`ToZplLabels` takes the label's size from the page, so a width or length in the settings is an `ArgumentException`.

- **Option A, recommended:** keep refusing it. Settings shared with labels built by hand fail the first time they're used, with the reason, rather than print at a size nobody expected.
- **Option B:** ignore the size.
- **Option C:** use it as the label's, with the page at its top left, for a page smaller than the label. It could be added later, as nothing that works now would change.

### 3. `Combine(labels, copies)` prints each label's copies together

Two copies of a two-page document print pages 1, 1, 2, 2, by ZPL's own `^PQ`, which costs no more data for more copies.

- **Option A, recommended:** keep it. The reference says so, and passing the labels again prints whole sets.
- **Option B:** add a `collate` parameter now, which sends the labels once for each set.

### 4. Rendering can't be cancelled

Both methods run until they're done, as `ToPdf()` does. The shipping label takes about 10 ms and an A4 page at 300 dpi about 30 ms on the development computer, so only documents of hundreds of pages take seconds.

- **Option A, recommended:** leave it. An overload with a `CancellationToken` can be added after 1.0.
- **Option B:** add a `CancellationToken` to both now, checked between pages.
