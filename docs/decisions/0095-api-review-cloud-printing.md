# 0095: Public API review of cloud printing

- Status: Accepted (owner, 2026-12-29: "Accept on all five, proceed")
- Date: 2026-12-29

## Context

`Latiprimere.CloudPrinting.Server` and `Latiprimere.CloudPrinting.Proxy` ([ADR 0094](0094-cloud-printing.md)) haven't been published, so their API can still change freely. [api-review-cloud-printing.md](../api-review-cloud-printing.md) has the reasoning and the alternatives.

## Decision

1. **Names for offices follow those for clients:** `AddLatiprimereCloudPrintOfficeSignIn`, `MapLatiprimereCloudPrintOffices`, `ICloudPrintOfficeDirectory`, `CloudPrintOfficeSignInDefaults` and `CloudPrintAccessTokenRequest`. Addresses, schemes, policies and claims keep their names.
2. **An application gives a `CloudPrintOffice` for an office,** from `FindOfficeAsync`, with its `SecretHashes`, or `null` if there is none.
3. **`PrintJobStatus` gains `IsEndUnknown`:** the job has ended, and may or may not have printed. `IsTerminal` is then true, so following it ends by itself. The state stays `Unknown`.
4. **A client's printers can also be written as printer IDs,** such as `cloud:amsterdam/labels`, in `CloudPrintClient.Printers` and in the claims of the application's own sign-in. One that can't be a printer or an office is logged as a warning.
5. **Room to grow:** `SharedPrinterState` may gain values, and `ICloudPrintStore` gains members only with a default implementation. Both say so, and CONTRIBUTING.md lists the first.

**Changed since, by the code review of 2026-12-29** ([ADR 0094](0094-cloud-printing.md#what-the-code-review-found-2026-12-29)): `ICloudPrintStore.AddJobAsync` returns `null` for a printer that isn't stored, and `CloudPrintServerOptions` gains `MaxFinishedJobsPerPrinter`. `PrintAuthenticationException` gains `IsCredentialUnavailable`, which only adds to a published package.

## Consequences

- Nobody has to change anything for 1, 2, 4 and 5, as neither package has been published.
- The third adds to `Latiprimere.Abstractions`, which has been published, and breaks nothing. `Latiprimere.Ipp` sets it for a job without a state that has a time at which it finished, so any IPP printer that reports a job so is followed to its end too. It asks for one more attribute, `time-at-completed`, each time it reads a job.
- An application that treats every `IsTerminal` status that isn't `Completed` as a failure to print again should look at `IsEndUnknown` first, as the job may have printed. The guides say so.
