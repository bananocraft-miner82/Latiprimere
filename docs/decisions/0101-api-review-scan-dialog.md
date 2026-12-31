# 0101: Public API review of the scan dialog

- Status: Accepted (owner, 2026-12-30: "Accept ADR 0101")
- Date: 2026-12-30

## Context

`Latiprimere.Scanning.Dialogs.Avalonia` ([ADR 0099](0099-scan-dialog-for-avalonia.md)) hasn't been published, so its API can still change freely. Once it is, a rename or a removal waits for a major version ([ADR 0044](0044-room-to-grow-after-1-0.md)). The review covers `ScanDialog`, `ScannedPages` and `ScannedPage`, all of them new. It also covers `ScanPdfWriter` in `Latiprimere.Scanning`, which came after [that package's own review](../api-review-scanning.md). It was done by writing the guides' examples with them, and from what the demo needed.

The shape holds: a Scan button takes three lines. One thing went wrong for an app, and is fixed.

## Decision

1. **`ScannedPages` and `ScannedPage` have public constructors.** Only the dialog could make them, so an app couldn't test what it does with the pages without a window and a scanner. The demo's own tests ran into it. `PrintChoice` has one for the same reason ([ADR 0097](0097-api-review-print-dialog.md)). `ScannedPage` refuses the resolutions and rotations that `ScanPdfWriter.AddPageAsync` refuses, so a mistake shows where it is made, not when the PDF is saved.

## Looked at, and kept

- **No `AddLatiprimereScanDialog`.** `services.AddSingleton<ScanDialog>()` does it.
- **No interface for `ScanDialog`.** An app that wants to test without it wraps the one call it makes, as the demo does. An interface couldn't gain members later.
- **`null` when the user cancels, an exception when the app does,** as `PrintDialog` has it.
- **`ScannedPage.Jpeg` isn't turned.** Turning it would mean decoding it and coding it again, which loses quality. `Rotation` says how far to turn it, and the PDF has it turned.
- **`Options.Format` is ignored rather than refused,** as an app may share its `ScanOptions` with scans of its own. The reference and the guide say so.
- **No list of settings to offer,** as `PrintDialog.OfferedOptions` is. A scanner has five settings, and all of them are ordinary. One can be added later.
- **Failures are shown, not raised.** The user can put most of them right, and the pages before them stay.
- **`ScannedPages` holds the pages in memory** and is disposed by the app. A scan can be confidential, and a temporary file can be left behind.
- **`ScanPdfWriter` has to be completed; disposing it isn't enough.** Finishing the PDF on disposal would make a half-done scan look like a whole one, as disposal also happens after an exception.
- **`ScanPdfWriter` doesn't close the stream,** as `SaveAsPdfAsync` doesn't: whoever opened it closes it.
- **`AddAsync` takes a scan and `AddPageAsync` one JPEG,** under two names, as only the second takes a resolution and a rotation.

## Consequences

- Nobody has to change anything, as the package hasn't been published.
- The constructors keep what they are given rather than copy it, so an app shouldn't change the bytes afterwards. The reference says so.
