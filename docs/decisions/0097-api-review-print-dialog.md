# 0097: Public API review of the print dialog

- Status: Accepted (owner, 2026-12-29: "Accept")
- Date: 2026-12-29

## Context

`Latiprimere.Dialogs.Avalonia` ([ADR 0096](0096-print-dialog-for-avalonia.md)) hasn't been published, so its API can still change freely. Once it is, a rename or a removal waits for a major version ([ADR 0044](0044-room-to-grow-after-1-0.md)). The review covers `PrintDialog`, `PrintChoice`, `PrintSource` and `PrintPreviewView`, and `IPrinterSettingsWindow` in `Latiprimere.Abstractions`, all of them new. It was done by writing the guide's examples with them, and from what the demo and Latiprimere Designer needed.

The shape holds: a Print button takes three lines. Two things went wrong for an app, and are fixed.

## Decision

1. **A choice opens its own document: `PrintChoice.OpenDocumentAsync`.** After `ChooseAsync`, an app prints or queues the document itself. The preview had read the app's stream to its end by then, so the app would have sent an empty job, or, from a stream that can't seek, had nothing left to send. The method gives the document from its start. A function given to `PrintSource.Create` is called with the options chosen and the paper the preview used. The constructor takes the source too, as an optional third parameter, so an app can make a choice in its tests.
2. **`PrintPreviewView.Options` takes `null` as the defaults.** A binding can give one, whatever the type says, and the preview then showed an error that meant nothing to the user.
3. **The usual settings may grow.** `OfferedOptions` says so, as a later version may offer one more by default.

Alternatives to the first:
- **Only say it in the documentation.** It would still go wrong, and only once printed.
- **Rewind the app's stream when the dialog closes.** It doesn't help with a stream that can't seek, nor when a page is still being read.

## Looked at, and kept

- **No `AddLatiprimerePrintDialog`.** `services.AddSingleton<PrintDialog>()` does it, and finds the preview if there is one.
- **No interface for `PrintDialog`.** An app that wants to test without it wraps the one call it makes, as the demo and the Designer do. An interface couldn't gain members later.
- **`JobName` beside `Options.JobName`.** The name changes with every document, and setting `Options` forgets what the user chose.
- **`PrintSource.Create` takes PDF unless told otherwise,** as most apps make one.
- **Failures are shown, not raised.** The user can put most of them right, and the print systems log them.
- **`IPrinterSettingsWindow` takes a window's handle as `nint`,** so the core needs no UI types.

## Consequences

- Nobody has to change anything, as the package hasn't been published.
- An app that has opened a choice's document has to dispose its stream before the same `PrintSource` can be read again. The guide and the reference say so.
- `Latiprimere.Common` gains `BorrowedStream`, which reads another stream and hands it back.
