# 0092: Public API review of scanning

- Status: Accepted (owner, 2026-12-26: "Accept all six")
- Date: 2026-12-26

## Context

`Latiprimere.Scanning` and `Latiprimere.Scanning.Escl` ([ADR 0091](0091-scanning-fax-and-cloud-printing.md)) haven't been published, so their API can still change freely. [api-review-scanning.md](../api-review-scanning.md) compares it with printing's and with what two real scanners did, and has the reasoning and the alternatives.

## Decision

1. **`ScannerCertificateException` is renamed `ScanCertificateException`,** as printing's is `PrintCertificateException`.
2. **`ScanFailureReason` gains `ScannerStopped` and `Canceled`.** A scan is `Canceled` whether the application or someone at the scanner stopped it, and also when a page being read breaks off because of it.
3. **`ScanFailureReason.CoverOpen` is removed,** until a scanner shows how it reports one.
4. **`ScanFeederState` gains `Jammed`.** A scanner with a jammed feeder and a glass still scans from the glass when the source is automatic, if it isn't stopped.
5. **Room to grow:** `ScanFailureReason`, `ScanFeederState`, `ScanSource`, `ScanColorMode` and `ScanFormat` say they may gain values, and CONTRIBUTING.md lists them. `IScanJob` gains `GetFeature<T>()`, with a default implementation.
6. **`SaveAsPdfAsync` stays as it is:** a scan that fails partway leaves a whole PDF of the pages before, and then throws.

Accepting the review also confirmed what ADR 0091 left open to it, in its sections on SC-3 and SC-4.

## Consequences

- Nobody has to change anything, as neither package has been published.
- An application can tell a cancelled scan from a failed one without reading the message.
- An open cover is reported as `ScannerStopped`, if the scanner says it is stopped.
