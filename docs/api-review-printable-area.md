# API review of printable area and borderless printing

> Status: **Decided and applied** (2026-11-29): all six as recommended (owner: "Accept all"). Recorded in [ADR 0062](decisions/0062-api-review-printable-area.md). Part of plan.md's Tier 1 item 3, planned for 1.0 ([ADR 0061](decisions/0061-printable-area-and-borderless-printing.md)), as an addendum to the [1.0 review](api-review-1.0.md) ([ADR 0040](decisions/0040-api-review-1-0.md)) and [Phase 4's](api-review-phase-4.md) ([ADR 0057](decisions/0057-api-review-phase-4.md)).

## Why now

The earlier reviews' reasons still hold: after 1.0, a rename or a change to an interface waits for a major version ([ADR 0044](decisions/0044-room-to-grow-after-1-0.md)). Everything here is in `PublicAPI.Unshipped.txt`, so it can still change freely.

## What it adds

All of it is in `Latiprimere.Abstractions`. No other package's public API changes.

| Addition | What it is |
|---|---|
| `PageMargins` | A record: `TopMillimeters`, `BottomMillimeters`, `LeftMillimeters`, `RightMillimeters`, with the paper in portrait; `PageMargins.None` for all four at zero |
| `PrintableArea` | A record for one paper size: `Size`, `Margins`, `CanPrintBorderless` |
| `PrinterCapabilities.PrintableAreas` | Every listed size's area; empty on Windows |
| `PrinterCapabilities.FindPrintableArea(size)` | The entry for a size, matched by `MediaSize.Name`, or `null` |
| `IPrinter.GetPrintableAreaAsync(size, cancellationToken)` | One size's area, or `null`; the default implementation reads the capabilities |
| `PrintOptions.Borderless` | `bool`, `false` by default |
| `PrintOptionKinds.Borderless` | `1 << 16`, in the default `AppliedOptions` |

## Overall

The shape holds. Everything new is a record, a record property, an enum value, or an interface member with a default implementation, so applications' test fakes compile unchanged. No SharpIppNext or Win32 type is public.

Checked and fine as they are:

- **Units and orientation follow `MediaSize`:** millimetres as `double`, with the paper in portrait.
- **`PageMargins.None`** is a static read-only field, as `PrintOptions.Default` and `RasterRenderOptions.Default` are.
- **`CanPrintBorderless` is `bool`, not `bool?`,** unlike `SupportsPageRanges`: a printer that doesn't say gives no `PrintableArea` at all, so `null` would mean nothing more.
- **Refusing borderless throws `NotSupportedException`,** as every other option a printer can't apply does, from the catalog's check to an output file over IPP.
- **The larger answer's limit of 100,000 attributes is internal,** as [ADR 0058](decisions/0058-hardening-after-security-review.md)'s other limits are. `IppNetworkOptions` has no setting for any of them.
- **The catalog's printer forwards `GetPrintableAreaAsync`,** so a Windows printer from the catalog asks its driver, rather than getting the default's empty answer.

## Decisions for the owner

| # | Question | Recommendation | Breaking? |
|---|---|---|---|
| 1 | The new names | Keep them all | No |
| 2 | `Borderless` in the default `AppliedOptions` | Keep it there, as P4-10's options went in | Behaviour, previews only |
| 3 | Docs that don't say enough | Correct four places | No |
| 4 | Margins in landscape | No helper; the guide says what to do | No |
| 5 | Windows queues that send PDFs over IPP | Keep ADR 0061's answer, and say so | No |
| 6 | Additions that can wait | After 1.0, as additions | No |

### 1. The new names

- **`PageMargins`,** not `Margins`, which `System.Drawing.Printing` already has, in hundredths of an inch. An application using both would have to qualify one of them on every use.
- **`PrintableArea`,** the name `System.Drawing.Printing.PageSettings` gives the same thing. There it is a property, so the names don't clash. WPF's `System.Printing` calls it `PageImageableArea`, which only people who know Print Schema would look for.
- **`CanPrintBorderless`,** as .NET's `Stream.CanSeek` says what one object can do. `Supports` names in the capabilities come from IPP's `-supported` attributes, such as `SupportsPageRanges` from `page-ranges-supported`. IPP has no `borderless-supported` attribute.
- **`Borderless`,** the word on IPP printers' and Windows drivers' own dialogs, and in Print Schema's `psk:PageBorderless`.
- **`FindPrintableArea`,** as `IPrintSystem.FindPrinterAsync`: a lookup that may give `null`.
- **`GetPrintableAreaAsync`,** as `GetCapabilitiesAsync` and `GetDetailsAsync`.

**Recommendation:** keep them all.

### 2. `Borderless` in the default `AppliedOptions`

**Today** the default `AppliedOptions`, shipped in 11.0.12-preview, gives every setting that version of `PrintOptions` has. This change adds `Borderless` to it. An `IPrinter` class of an application's own, written against that preview, would then say it applies `Borderless` without knowing of it, and the catalog would let a borderless job through to print with margins.

**Recommendation:** keep `Borderless` in the default, as P4-10's six options went in before 1.0. The default is meant to be every setting 1.0 has ([ADR 0055](decisions/0055-catalog-printers.md)); previews promise no compatibility; and the catalog's check exists for settings added after 1.0, which an adapter adds by overriding `AppliedOptions`. CHANGELOG.md already says that classes of your own keep compiling, and needs one more line: such a class now reports `Borderless` as applied, so it should override `AppliedOptions` if it can't print to the edge.

**Alternative:** leave it out of the default, so a class of one's own has to say it applies it. Then the default would no longer be "every setting this version has", but every setting up to `MediaType`, fixed a version before 1.0, and each of Latiprimere's own adapters would override it to add `Borderless`.

### 3. Docs that don't say enough

**Recommendation:** correct these four, with no API change:

- **`IPrinter.SubmitAsync`'s `NotSupportedException`** says only "The printer cannot accept documents in the content's format". It is already thrown for page ranges on raw data, an output file over IPP, a PDF password, and a setting the catalog's printer doesn't apply, and now for borderless. It should say: the printer can't print the content as asked, in its format or with a setting it can't apply.
- **`PrintableArea.Size`** says "as the printer lists it". On Windows, a custom size inside the driver's range isn't listed, and comes back as it was asked for. It should say so.
- **`IPrinter.GetPrintableAreaAsync`** should say that a class of one's own that wraps another printer forwards it, as the catalog's printer does. Otherwise the default answers from the capabilities, which are empty on Windows, and gives `null` for every size.
- **The capabilities guide** should say what to do in landscape (decision 4).

### 4. Margins in landscape

**Today** margins are given with the paper in portrait, as `MediaSize`'s dimensions are. A caller laying out a landscape page has to turn them.

Which way to turn them depends on the printer: IPP has both `landscape` and `reverse-landscape`, and drivers differ. So a helper such as `PageMargins.ForOrientation(PageOrientation.Landscape)` would have to guess which edge the top margin ends up on.

**Recommendation:** no helper. The guide says to keep the larger of each opposite pair clear, top and bottom, left and right, as Latiprimere's own layouts do. That costs at most a few millimetres where a printer's margins differ from side to side, as the HP's do through its Windows driver (16 mm at the bottom and 3.3 mm elsewhere).

### 5. Windows queues that send PDFs over IPP

**Today** a Windows queue with `WindowsOptions.PrintPdfOverIpp` sends PDF jobs straight to its IPP printer. `GetPrintableAreaAsync` answers for the driver, as the capabilities do, but a borderless PDF going over IPP is checked against the IPP printer. The two can disagree. On the HP, the class driver offers no borderless printing, while over IPP 11 sizes can be printed to the edge. A caller that checks first would choose `Fit` for a PDF that could have been printed borderless. Images and text always go through the driver, so no single answer is right for every job.

**Recommendation:** keep ADR 0061's answer, the driver's: it is right for every job that goes through the queue, including PDFs when the printer can't be reached. Say so in `GetPrintableAreaAsync`'s remarks and in `PrintPdfOverIpp`'s. An application that wants the IPP printer's answer can find that printer through the IPP print system.

**Alternative:** answer from the IPP printer when `PrintPdfOverIpp` is set and the printer is found. Then images, text and PDFs that fall back to the queue would be checked against the wrong answer.

### 6. Additions that can wait

After 1.0, as additive changes:

- **Margins for each tray or kind of paper,** where a printer's `media-col-database` gives them, rather than the largest on each side;
- **Margins for custom sizes,** on `MediaSizeRange`, if real printers need them;
- **Custom sizes matched by their dimensions over IPP,** so that `MediaSize.Custom(210, 297)` finds A4's area. Today it gives `null`;
- **`PrintableAreas` on Windows when asked for,** for an application that wants every size's margins and can wait the seconds it takes on some drivers.
