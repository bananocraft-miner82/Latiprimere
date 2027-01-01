# API review of scanning

> Status: **Accepted** (owner, 2026-12-26: "Accept all six"), recorded in [ADR 0092](decisions/0092-api-review-scanning.md) and built. "Today" below is how it was before. Part of SC-5 of scanning ([ADR 0091](decisions/0091-scanning-fax-and-cloud-printing.md)). It covers all of `Latiprimere.Scanning` and `Latiprimere.Scanning.Escl`.

## Why now

Neither package has been published, so everything here can still change freely. Once they are, a rename or a removal waits for a major version ([ADR 0044](decisions/0044-room-to-grow-after-1-0.md)).

## What it covers

| Part | Types |
|---|---|
| Finding scanners | `IScannerCatalog`, `ScannerCatalog`, `ScannerListing`, `SkippedScanSystem`, `ScannerInfo`, `IScanSystem` |
| A scanner | `IScanner`, `ScannerCapabilities`, `ScanSourceCapabilities`, `ScannerStatus`, `ScannerState`, `ScanFeederState` |
| A scan | `ScanOptions`, `ScanSource`, `ScanColorMode`, `ScanFormat`, `IScanJob`, `ScannedDocument`, and `ScanJobExtensions.SaveAsPdfAsync`, new in SC-5. `ScanPdfWriter` came after this review, with [ADR 0099](decisions/0099-scan-dialog-for-avalonia.md#sd-1-as-built), and is reviewed in [ADR 0101](decisions/0101-api-review-scan-dialog.md) |
| Failures | `ScanException` with `ScanFailureReason`, and its five more particular kinds |
| Registration | `AddLatiprimereScanning` |
| eSCL | `EsclOptions`, `EsclScanSystemFactory`, `AddLatiprimereEscl` |

## Overall

The shape holds: it reads as printing's does, and the real scanners needed no change to it. Six things are worth changing or settling. Most come from what the owner's HP and Canon did, which wasn't known when the API was drawn up.

Checked and fine as they are:

- **The interfaces, the catalog and its listing** match `IPrinterCatalog`, `IPrintSystem` and `IPrinter`, member for member where both have the thing.
- **`EsclOptions`' names** are `IppNetworkOptions`' with `Scanner` for `Printer` and `Http` for `Ipp`. `PageTimeout` is its own, as printing has no such wait.
- **`ScanOptions.Duplex` is a `bool`,** where printing has `DuplexMode`: which edge a sheet is turned on matters to a printout, not to a scan.
- **`ScannedDocument` is a class, not a record,** as two with the same stream aren't the same value.
- **`ScanOptions` may gain properties** later without breaking anything, such as an area away from the corner.

## Decisions for the owner

| # | Question | Recommendation |
|---|---|---|
| 1 | `ScannerCertificateException`'s name | Rename it `ScanCertificateException` |
| 2 | Telling a cancelled scan and a stopped scanner from other failures | Add `ScanFailureReason.Canceled` and `ScannerStopped` |
| 3 | `ScanFailureReason.CoverOpen`, which nothing gives | Remove it until a scanner shows how it is reported |
| 4 | A feeder that says paper is stuck | Add `ScanFeederState.Jammed` |
| 5 | Room to grow | Say which enums may gain values, and add `IScanJob.GetFeature<T>()` |
| 6 | What `SaveAsPdfAsync` does when a scan fails partway | Keep it: finish the PDF with the pages that came, then throw |

### 1. `ScannerCertificateException`

**Today** printing's is `PrintCertificateException`, and scanning's other names follow printing's: `ScanAuthenticationException` for `PrintAuthenticationException`, `ScannerUnreachableException` for `PrinterUnreachableException`. This one alone doesn't.

**Recommendation:** rename it `ScanCertificateException`.

### 2. Cancelled scans and stopped scanners

**Today** both end in a `ScanException` whose `Reason` is `Unknown`, so only the message tells them apart, and messages are for people.

- **Cancelled:** an application that calls `CancelAsync` while another part of it reads the pages gets an exception it can't tell from a failure. So does one whose user pressed Cancel at the scanner.
- **Stopped:** both the owner's scanners reached this state, the Canon after an empty feeder and the HP with a fault. A person has to go to the scanner, which is what `ScanFailureReason` is for.

**Recommendation:** add `Canceled` and `ScannerStopped`.

**Alternative for cancelling:** end the pages without an exception. A scan cut short would then look complete.

### 3. `CoverOpen`

**Today** no code gives it: no source we may use says how eSCL reports an open cover. An application could write a case for it that never runs.

**Recommendation:** remove it. If decision 5 is accepted, it can come back as an addition once a scanner shows us.

**Alternative:** keep it for other adapters, such as one for WIA, and say in its documentation that eSCL never gives it.

### 4. A jammed feeder

**Today** a scanner that reports `ScannerAdfJam` has a `ScannerStatus.FeederState` of `Unknown`, although Latiprimere knows, and refuses to scan from the feeder because of it.

**Recommendation:** add `ScanFeederState.Jammed`. Its documentation would say that some scanners also report it for a feeder that was empty, as the Canon does.

### 5. Room to grow

- **Enums:** ADR 0044 has an enum that may gain values say so, and what to do with one the application doesn't know. Scanning's don't yet. **Recommendation:** say it for `ScanFailureReason`, `ScanFormat`, `ScanColorMode`, `ScanSource` and `ScanFeederState`, and list them in CONTRIBUTING.md. `ScannerState` is fixed, as `PrinterState` is.
- **`IScanJob`** has no `GetFeature<T>()`, though `IScanner`, `IPrinter` and `IPrintJob` do. The catalog wraps a scan, so without it an adapter has no way to offer more. **Recommendation:** add it, with `IPrintJob`'s default implementation.

### 6. `SaveAsPdfAsync` when a scan fails

**Today** if paper jams after 30 sheets, the PDF is finished with those pages, and then the `ScanException` is thrown. The application can keep the file and scan the rest, or delete it.

- If nothing came before the failure, nothing is written.
- If the scanner was making the PDF itself, what came of it can't be finished.
- Cancelling leaves the file unfinished.

**Recommendation:** keep it. The documentation says so.

**Alternative:** leave the PDF unfinished on any failure. Simpler to describe, but the 30 pages are lost, and the file can't be opened.

## Decided while building, to confirm

Accepting the review confirms these too. ADR 0091's sections on [SC-3](decisions/0091-scanning-fax-and-cloud-printing.md#what-building-found-sc-3) and [SC-4](decisions/0091-scanning-fax-and-cloud-printing.md#what-building-found-sc-4) have the reasons.

- **Defaults suit any scanner:** the feeder if it has paper, otherwise the glass; colour; about 300 dpi.
- **`MaxDocumentBytes`** is 256 MiB.
- **A scan whose end the scanner never confirms** gives its pages and logs a warning.
- **`ScanException` isn't a `PrintException`.**
- **Left out:** a default scanner, areas away from the corner, resolutions that aren't square, and following a scanner's status. Each can be added later.
