# API review of cloud printing

> Status: **Accepted** 2026-12-29, all five, in [ADR 0095](decisions/0095-api-review-cloud-printing.md). The names below are those from before it. Part of CP-7 of cloud printing ([ADR 0094](decisions/0094-cloud-printing.md)). It covers all of `Latiprimere.CloudPrinting.Server` and `Latiprimere.CloudPrinting.Proxy`, and one addition to `Latiprimere.Abstractions`.

## Why now

Neither package has been published, so everything in them can still change freely. Once they are, a rename or a removal waits for a major version ([ADR 0044](decisions/0044-room-to-grow-after-1-0.md)).

## What it covers

| Part | Types |
|---|---|
| Setting up the server | `AddLatiprimereCloudPrintServer`, `CloudPrintServerOptions`, `CloudPrintServer` |
| Letting offices in | `AddLatiprimereOfficeSignIn`, `MapLatiprimereCloudPrinting`, `ICloudOfficeDirectory`, `CloudOfficeSignInDefaults`, `CloudPrintSecret` |
| Letting clients in | `AddLatiprimereCloudPrintClientSignIn`, `MapLatiprimereCloudPrintClients`, `ICloudPrintClientDirectory`, `CloudPrintClient`, `CloudPrintClientSignInDefaults` |
| A store of the application's own | `ICloudPrintStore`, `StoredCloudJob`, `StoredCloudPrinter` |
| The office end | `AddLatiprimereCloudPrintProxy`, `CloudPrintProxy`, `CloudPrintProxyOptions`, `CloudAccessTokenRequest`, `SharedPrinter`, `SharedPrinterState` |

## Overall

The shape holds. A server and an office end were written with it from scratch for the trial on the owner's HP and Canon, in about ten lines each, and an application prints to an office's printer as it does to any other. Five things are worth changing or settling.

Checked and fine as they are:

- **`CloudPrintProxy` and its options** follow `PrintOutbox`: the same constructor, `StartAsync`, `StopAsync`, `Directory` and `RetryFor`.
- **`AccessTokenProvider`** works as `IppNetworkOptions.AccessTokenProvider` does.
- **`CloudPrintProxyOptions.Printers` is a dictionary by name in the cloud,** so it can be read from an application's configuration, where a printer's ID, with its colons, couldn't be a key.
- **`RawPrinters` is a list apart from `Printers`,** so allowing raw documents is a decision of its own (CP-5).
- **`CloudPrintServer` only manages.** Printing, jobs and status go through `IPrinterCatalog`, so there is one way to do each.
- **The limits are all options,** with defaults that held up in CP-5's and CP-6's tests.

## Decisions for the owner

| # | Question | Recommendation |
|---|---|---|
| 1 | Names for offices that don't match those for clients | Rename five, so that both follow one pattern |
| 2 | What the application gives for an office | A `CloudPrintOffice`, as it gives a `CloudPrintClient` |
| 3 | A job that ended without anyone knowing how | Let its status say that it has ended |
| 4 | How a client's printers are written | Take a printer's ID as well, and log what can't be a printer |
| 5 | Room to grow | Say what may be added later |

### 1. Names

**Today** the names for clients, added last, say `CloudPrint`, and those for offices mostly don't. `MapLatiprimereCloudPrinting` also sounds as if it maps everything, when it only lets offices in.

| Now | Proposed |
|---|---|
| `AddLatiprimereOfficeSignIn` | `AddLatiprimereCloudPrintOfficeSignIn` |
| `MapLatiprimereCloudPrinting` | `MapLatiprimereCloudPrintOffices` |
| `ICloudOfficeDirectory` | `ICloudPrintOfficeDirectory` |
| `CloudOfficeSignInDefaults` | `CloudPrintOfficeSignInDefaults` |
| `CloudAccessTokenRequest` | `CloudPrintAccessTokenRequest` |

**Recommendation:** rename them. The addresses and the names of schemes, policies and claims stay as they are.

### 2. What the application gives for an office

**Today** `ICloudOfficeDirectory.FindSecretHashesAsync` returns a list of hashes, while `ICloudPrintClientDirectory.FindClientAsync` returns a `CloudPrintClient`. A list of text has no room for anything else. A setting for one office, such as a limit of its own, would later need a second method.

**Recommendation:** `FindOfficeAsync`, which returns a `CloudPrintOffice` with its `SecretHashes`, or `null` if there is no such office.

### 3. A job that ended without anyone knowing how

**Today** a job that an office lost, such as when its computer lost power while printing, ends as `PrintJobState.Unknown`. That state also means "not reported yet", so `PrintJobStatus.IsTerminal` is false and `WatchStatusAsync` goes on until the application gives up. With cloud printing this can really happen: 19 of CP-5's 555 jobs in trials that killed or cut off an end finished this way.

**Recommendation:** add `PrintJobStatus.IsEndUnknown` to `Latiprimere.Abstractions`: the job has ended, and may or may not have printed. `IsTerminal` is then true, so a watch ends by itself. The state stays `Unknown`, so code that switches over states isn't surprised. Only cloud printing sets it. Over IPP, `Latiprimere.Ipp` can tell it by the job having a time at which it finished and no state.

**Alternatives:**

- **A new state, such as `PrintJobState.Lost`.** It is easier to notice, but `PrintJobState` was never said to grow, so code that switches over it may not expect one.
- **Report it as `Aborted`,** as is done for a CUPS queue that was deleted. An application might then print the job again by itself, which is what `Unknown` is there to prevent.

### 4. How a client's printers are written

**Today** `CloudPrintClient.Printers` takes `amsterdam/labels`, or `amsterdam` for a whole office. The rest of the API writes that printer as `cloud:amsterdam/labels`, which is what `CloudPrintServer.GetPrinterId` and the printer list give. Given that, the client is told the printer doesn't exist. So is one whose printer is misspelt with a space or a slash too many.

**Recommendation:** take both ways of writing it, also in the claims of the application's own sign-in, and log a warning for one that can't be a printer or an office. Nothing more is let in than before.

### 5. Room to grow

**Recommendation:** say in the documentation, and in CONTRIBUTING.md's list, that:

- `SharedPrinterState` may gain values;
- `ICloudPrintStore`, which applications implement, gains members only with a default implementation.

## What this doesn't settle

- **Two applications can't share the store in files.** An application on several servers has to write its own `ICloudPrintStore`. Its rules are in its documentation, but only running it shows whether they are kept, so CP-7's guide will point to the tests the store in files has to pass.
- **The server hasn't had an independent review** (ADR 0094, CP-5).
