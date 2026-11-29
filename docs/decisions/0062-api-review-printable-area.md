# 0062: Public API review of printable area and borderless printing

- Status: Accepted
- Date: 2026-11-29

## Context

[ADR 0061](0061-printable-area-and-borderless-printing.md) adds printable areas and borderless printing to the public API before it freezes at 1.0 ([ADR 0044](0044-room-to-grow-after-1-0.md)): `PageMargins`, `PrintableArea`, `PrinterCapabilities.PrintableAreas` and `FindPrintableArea`, `IPrinter.GetPrintableAreaAsync`, `PrintOptions.Borderless` and `PrintOptionKinds.Borderless`. None of it has shipped. They were reviewed as Phase 4's additions were ([ADR 0057](0057-api-review-phase-4.md)), in [api-review-printable-area.md](../api-review-printable-area.md). The shape held, and six questions were put to the owner.

## Decision

Owner decision, 2026-11-29: "Accept all", each as the review recommends:

1. **Names:** keep `PageMargins`, `PrintableArea`, `CanPrintBorderless`, `Borderless`, `FindPrintableArea` and `GetPrintableAreaAsync`.
2. **`Borderless` stays in the default `AppliedOptions`,** as P4-10's options went in before 1.0: the default is every setting 1.0 has ([ADR 0055](0055-catalog-printers.md)).
3. **Docs corrected:**
   - `IPrinter.SubmitAsync`'s `NotSupportedException` covers settings the printer can't apply, not only the content's format;
   - `PrintableArea.Size` says that a custom size the printer doesn't list comes back as it was asked for;
   - `GetPrintableAreaAsync` says that a printer class wrapping another should forward it.
4. **Margins in landscape:** no helper, as which way a printer turns the page differs between printers. The capabilities guide says to keep the larger of each opposite pair clear.
5. **Windows queues that send PDFs over IPP:** `GetPrintableAreaAsync` answers for the driver, as ADR 0061 decided. Its remarks, `WindowsOptions.PrintPdfOverIpp`'s and the guide say that a borderless PDF sent over IPP is checked against the IPP printer instead.
6. **After 1.0, as additions:**
   - margins for each tray or kind of paper;
   - margins for custom sizes, on `MediaSizeRange`;
   - custom sizes matched by their dimensions over IPP;
   - `PrintableAreas` on Windows when asked for.

## Consequences

- No API changes. Decisions 1, 2 and 6 change nothing now; 3, 4 and 5 change docs only.
- CHANGELOG.md says that a printer class of your own now reports `Borderless` as applied by default, so it should override `AppliedOptions` if it can't print to the edge, and forward `GetPrintableAreaAsync` if it wraps another printer.
- The API reference is regenerated for the corrected docs.
