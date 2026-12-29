# 0088: A durable outbox

- Status: Accepted (owner, 2026-12-24: "Accept all"; after DO-1, Q10 "Yes, as recommended")
- Date: 2026-12-24

## Context

[plan.md](../plan.md)'s tier 2, item 10: a durable outbox, as a separate package, so jobs for a network printer that is off wait on disk and are retried for hours, not only the 2 minutes of the busy retry. Owner, 2026-12-24: "Put together a plan for the item below, asking any questions needed".

**What exists today:**
- **Direct IPP retries a busy printer only,** for `IppNetworkOptions.BusyRetryDuration`, 2 minutes by default ([ADR 0017](0017-retry-busy-ipp-printers.md)). A printer that is off fails `SubmitAsync` at once. ADR 0017 rejected queueing jobs inside the core as a print spooler; a separate package keeps that out of the core.
- **The Windows spooler and CUPS hold jobs themselves,** for their own queues. A CUPS server or print server that is off, and AppSocket printers ([ADR 0073](0073-appsocket-print-system.md)), have nothing in between.
- **A printer that is off can't be looked up.** `IppNetworkPrintSystem` reads a printer's attributes when `GetPrinterAsync` finds it, so an `IPrinter` for it can't be had while it's off.
- **Failures to reach a printer are told apart only internally,** by `IppConnectionErrors.IsConnectFailure`: the name didn't resolve, the connection was refused, or the connect timeout ran out. A package over the public API can't see it.
- **The caller owns a `PrintContent`'s stream** and disposes it once the job is submitted, so a job waiting for hours can't keep it.
- **[ADR 0055](0055-catalog-printers.md)** placed the outbox in the catalog's layer. Built over the public catalog API instead, as `Latiprimere.HealthChecks` is, it needs nothing of the core but the exception below.

## Decision

Accepted 2026-12-24, every decision as recommended (owner: "Accept all").

### What it does

- **A new package, `Latiprimere.Outbox`,** depending on `Latiprimere.Abstractions` only, with the dependency injection and hosting abstractions for its registration.
- **Any printer through the catalog** (Q1). It matters most for direct IPP and AppSocket, as the guide says; a CUPS server or print server that is off is covered too.
- **Jobs are queued by printer ID,** not by `IPrinter`, as a printer that is off can't be looked up. The printer is looked up through the catalog at each attempt.
- **On disk before anything is sent.** `EnqueueAsync` copies the documents and writes the job, and returns once both are on disk. The job is then sent at once in the background, so a printer that is on prints with no delay.
- **Several documents in one job,** through `IPrinter.SubmitAsync`'s list ([ADR 0087](0087-several-documents-in-one-job.md)).
- **One job at a time for each printer, in order** (Q8). When a printer comes back, its jobs go in the order they were queued; other printers aren't held up by one that is off.

### What is retried

Only failures where nothing reached the printer (Q2):
- the printer couldn't be reached: the new `PrinterUnreachableException`, below;
- the printer wasn't found when it was looked up, for a DNS-SD name (`ipp:dnssd:`) only, as an announced printer that is off stops being announced. Any other printer not found fails the job at once, as its ID is wrong (Q10, after DO-1);
- the printer was still busy after the busy retry, or isn't accepting jobs;
- no access token could be got for the printer, as when the sign-in service can't be reached (`PrintAuthenticationException.IsCredentialUnavailable`, added 2026-12-29 after [ADR 0094](0094-cloud-printing.md)'s review). A token that was refused still fails the job at once.

Anything else fails the job at once: a refusal by the printer, an option it doesn't apply, or a connection lost part way through the upload, which could already have printed. A job is never risked twice on paper.

### Telling unreachable printers apart

A new **`PrinterUnreachableException : PrintException`** in `Latiprimere.Abstractions` (Q3), thrown when no connection to the printer or print server opened, so nothing was sent. Direct IPP, CUPS, AppSocket and the Windows queues' IPP route throw it where `IppConnectionErrors.IsConnectFailure` is true today, or the equivalent. It derives from `PrintException`, so callers catching that are unchanged, and applications without the outbox can catch it too. Which print systems throw it, and where, is the spike's first point (DO-1).

### Timing

- **Retried for 24 hours by default** (Q4), so a job sent overnight prints in the morning. `PrintOutboxOptions.RetryFor` changes it.
- **Waits from 30 seconds,** doubling up to 5 minutes, with jitter so jobs for many printers don't all try at once.
- **`RetryNowAsync`,** for an application that knows a printer is back, tries the printer's waiting jobs at once.
- **Time through a `TimeProvider`,** so hours of retries are tested in milliseconds.

### States

`Waiting`, `Sending`, `Sent` (with the printer's job ID, so `IPrinter.GetJobAsync` reaches it), `Failed` (with the reason), `Expired`, `Canceled` and `Unknown`. (Spelled `Cancelled` until DO-5, which took the library's spelling, as in `PrintJobState.Canceled`.)

- **A job found `Sending` after a restart** is marked `Unknown` and not sent again (Q6): it may have printed. `PrintOutboxOptions.ResendUnknown` sends it again, for applications that would rather risk a second copy than none.
- **A waiting job can be cancelled.** Once sent, it is the printer's job, cancelled through `IPrintJob`.

### On disk

- **One folder for each job,** with `job.json` and the documents as they were given. `job.json` holds the printer ID, the options, each document's format and text encoding, the attempts, the next attempt's time, the state and the reason for it.
- **Written atomically:** to a temporary file, then renamed.
- **A format of its own,** versioned, not `PrintOptions` serialised as it is. A test round-trips every `PrintOptionKinds` value, so an option added without its place in the format fails the build's tests, as ADR 0055's test does for the catalog's refusals.
- **One process per folder** (Q7), held by a lock file. A second process fails to open it with a clear message. Several servers sharing a folder aren't supported.
- **Readable by the current user only:** the folder is created with that access on Windows and mode 700 elsewhere.
- **Kept only as long as needed** (Q8): a job's documents are deleted as soon as it is sent, expires, fails or is cancelled; its record is kept for 7 days, then deleted.

### Secrets

Jobs carrying secrets are refused when queued, with `NotSupportedException` (Q5): a PDF's password, `PrintOptions.ReleasePin`, `AccountId` and `AccountingUserId`. Encrypting them, through ASP.NET Core Data Protection or a protector of the application's own, can be added later without breaking anything.

### Public API

A sketch, for the API review in DO-2 and DO-5:

```csharp
namespace Latiprimere.Outbox;

public sealed class PrintOutbox : IAsyncDisposable
{
	public PrintOutbox(IPrinterCatalog catalog, PrintOutboxOptions options, ILoggerFactory? loggerFactory = null, TimeProvider? timeProvider = null);

	public Task StartAsync(CancellationToken cancellationToken = default);
	public Task StopAsync(CancellationToken cancellationToken = default);

	public Task<OutboxJob> EnqueueAsync(string printerId, IReadOnlyList<PrintContent> documents, PrintOptions options, CancellationToken cancellationToken = default);
	public Task<OutboxJob?> GetJobAsync(string id, CancellationToken cancellationToken = default);
	public Task<IReadOnlyList<OutboxJob>> GetJobsAsync(CancellationToken cancellationToken = default);
	public Task RetryNowAsync(string printerId, CancellationToken cancellationToken = default);
}

public sealed record PrintOutboxOptions
{
	public required string Directory { get; init; }
	public TimeSpan RetryFor { get; init; }                 // 24 hours
	public TimeSpan KeepFinishedFor { get; init; }          // 7 days
	public bool ResendUnknown { get; init; }                // false
}

public sealed class OutboxJob
{
	public string Id { get; }
	public string PrinterId { get; }
	public Task<OutboxJobStatus> GetStatusAsync(CancellationToken cancellationToken = default);
	public IAsyncEnumerable<OutboxJobStatus> WatchStatusAsync(CancellationToken cancellationToken = default);
	public Task<bool> CancelAsync(CancellationToken cancellationToken = default);
}
```

with `OutboxJobStatus` (the state, attempts, next attempt, the printer's job ID and the reason) and `OutboxJobState`. An overload of `EnqueueAsync` takes one document. `services.AddLatiprimereOutbox(...)` registers it as a hosted service, started and stopped with the host; without a host, the application calls `StartAsync` and `StopAsync`.

### Telemetry

Under `LatiprimereTelemetry.Name` ([ADR 0065](0065-tracing-and-metrics.md)): the jobs waiting, attempts, jobs sent, failed and expired, and the time from queued to sent. Each attempt goes through the catalog's printer, so its spans are the catalog's.

### Testing, test first

As for ADR 0087 (Q9): a failing test for one behaviour, the least code to pass it, then tidying with the tests green. New members start as stubs that throw `NotImplementedException`, with their `PublicAPI.Unshipped.txt` lines. The spike is not built this way; what it finds becomes test cases.

- **Abstractions and adapters:** each print system throws `PrinterUnreachableException` for a printer that is off, and `PrintException` as before for a refusal.
- **The store:** a job written and read back with every option; a half-written job ignored; the lock refusing a second outbox; documents deleted when finished, records after `KeepFinishedFor`; secrets refused when queued, with nothing written.
- **The sender, with a fake catalog and a fake `TimeProvider`:** a job sent at once; retried while the printer is unreachable, or not found by a DNS-SD name, with the waits growing to 5 minutes; failed at once on a refusal, a lost upload or any other printer not found; expired after `RetryFor`; one job at a time per printer, in order, while another printer's jobs go; `RetryNowAsync`; `Sending` after a restart becoming `Unknown`, and sent again with `ResendUnknown`.
- **The harness, with the virtual printers' container:** a job queued for a stopped `ippeveprinter`, the printer started, the job printed.

### Work packages

| # | What | Done when |
|---|---|---|
| DO-1 | Spike: what each print system throws when its printer is off and when it isn't found, through the catalog's lookup and `SubmitAsync`: direct IPP, AppSocket, CUPS with cupsd stopped, and a Windows queue's IPP route. With the container's printers stopped and started | Done 2026-12-24: see "What the spike found". Q10 answered |
| DO-2 | `PrinterUnreachableException`, thrown by the adapters, and its API review | Done 2026-12-24: see "What building found (DO-2)" |
| DO-3 | The store: the format, atomic writes, the lock, access, the options' round trip and clearing up | Done 2026-12-24: see "What building found (DO-3)" |
| DO-4 | The sender: per-printer order, waits, the deadline, what is retried and restarts (secrets moved to DO-3) | Done 2026-12-24: see "What building found (DO-4)" |
| DO-5 | `PrintOutbox`, `OutboxJob`, the hosted service and telemetry, and the API review | Done 2026-12-24: see "What building found (DO-5)" and "API review (DO-5)" |
| DO-6 | The harness scenario, the CLI, the demo, the guide, the example and the changelog | Done 2026-12-24: see "What building found (DO-6)" |

None of this breaks the API: the package is new, and the exception derives from the one thrown today.

### What the spike found (DO-1, 2026-12-24)

With a throwaway console app on Windows (owner: "Start DO-1"), against the virtual printers' container, through a catalog of one print system and a catalog of all four. A printer was "off" in three ways: a port nothing listens on (refused), an address nothing answers at (`10.255.255.1`, the connect timeout, set to 3 seconds), and a name that doesn't resolve. A printer "going off after it was found" was a TCP forwarder in front of `ippeveprinter` or cupsd, stopped between the lookup and `SubmitAsync`. The shared container wasn't stopped: to a client, cupsd stopped and a closed port look the same.

| Print system | Lookup of a printer that is off | `SubmitAsync` once it is off | A printer that isn't there |
|---|---|---|---|
| Direct IPP, configured by URI | `PrintException`, a connect failure | The same | `PrinterNotFoundException`: a reachable printer without that path, or a URI not configured |
| Direct IPP, by DNS-SD name | `PrinterNotFoundException`, after the discovery time: not announced | The same as by URI | The same: the two can't be told apart |
| CUPS, with a server given | `PrintException`, a connect failure | The same | `PrinterNotFoundException`: a queue cupsd doesn't have |
| AppSocket | Succeeds: nothing is asked of the printer | `PrintException`, with the socket's error as `NativeErrorCode` | `PrinterNotFoundException`: an address not configured |
| Windows, through a queue's IPP route | Succeeds: the spooler's queue | The spooler takes the job and holds it (from the code and its tests, below) | `PrinterNotFoundException` |

- **The catalog passes failures through unchanged.** A lookup on an off printer throws the print system's `PrintException`, not `PrinterNotFoundException`, in a catalog of one or of all four. Only a listing skips a print system that is off.
- **So, for every print system but DNS-SD names, an off printer isn't "not found".** `PrinterNotFoundException` means the printer, server or queue answered and the ID isn't there, or the ID isn't configured. That is the opposite of what the decision assumed (see Q10).
- **Direct IPP and CUPS fail in the shapes `IppConnectionErrors.IsConnectFailure` knows:** `HttpRequestException` with `ConnectionError` or `NameResolutionError`, or `TaskCanceledException` over `TimeoutException`. Their messages say "Could not communicate with the print system" or "did not answer in time".
- **AppSocket fails in shapes of its own.** A refused connection is a `SocketException`, treated as busy and retried for its own `BusyRetryDuration`, an unresolvable name the same with `HostNotFound`, and a timeout a bare `TaskCanceledException` with no `TimeoutException` under it. Inner exceptions can't be read the same way across print systems, which bears out Q3: DO-2 adds AppSocket's three cases to `PrinterUnreachableException`.
- **AppSocket's `GetStatusAsync`** gives `Unknown` for a refused connection but throws for the other two. The outbox doesn't rely on it; DO-2 leaves it as it is.
- **The Windows IPP route never throws for an off printer** when the document's stream can seek. A connect failure reading the printer or sending the job falls back to the driver, and the spooler holds the job (`WindowsPrinter.TrySubmitOverIppAsync`; `WindowsPrinterIppRoutingTests`, `WindowsPrinterWsdRoutingTests` and the end-to-end `WindowsIppFallbackScenarios.Unreachable`). The outbox's documents are files, so its Windows jobs are always `Sent`, and Windows queues gain nothing but a record. Only a stream that can't seek rethrows the connect failure. DO-2 makes that a `PrinterUnreachableException` too. Not tried on a real queue, so nothing went to paper.
- **Refusals come before anything is sent:** a job of two documents with no PDF combiner was refused at once, printer off or not, as ADR 0087 intends. So the outbox fails such a job at its first attempt, without waiting.
- **A refused connection takes about 2 seconds on Windows,** as Windows retries the connection before giving up. A timeout takes the connect timeout.
- **Once the forwarder was back,** the same `IPrinter` printed (IPP job 49, `Completed`; CUPS job 77), so the outbox can keep a printer it found between attempts rather than looking it up each time.
- **Not tried:** a busy printer and `server-error-not-accepting-jobs` (DO-2 and DO-4 cover them with `FakeIppClient`), a Windows queue whose printer is really off, Linux and macOS clients, and a connection lost part way through an upload.

**Q10, for the owner: should a printer that isn't found still be retried?** The decision retries `PrinterNotFoundException`, on the assumption that an off printer isn't found. The spike shows that holds only for DNS-SD names. Recommended: fail a job at once on `PrinterNotFoundException`, as the ID is wrong, except for an ID of the form `ipp:dnssd:`, which is retried until `RetryFor` runs out, as an announced printer that is off stops being announced. Then the consequence below about wrong IDs applies to DNS-SD names only.

**Answered** 2026-12-24 (owner: "Yes, as recommended"). "What is retried" and the sender's tests say so.

### What building found (DO-2, 2026-12-24)

Built test first (owner: "Start DO-2"): the exception and its public API lines first, then tests for each adapter that failed because a plain `PrintException` came instead, then the code.

| Print system | Thrown for | Still `PrintException` |
|---|---|---|
| Direct IPP and CUPS (`SharpIppClientAdapter`) | `HttpRequestException` with `ConnectionError` or `NameResolutionError`; the connect timeout (`TimeoutException` under the cancellation) | Any other `HttpRequestError`, such as `ResponseEnded`; the response timeout, as the request may have arrived; HTTP refusals |
| AppSocket (`AppSocketTransport`) | No connection opened: refused, after the busy retry; a name that doesn't resolve; the connect timeout. On sending a job and on the status probe | A connection that opened, then was reset before the printer took anything; anything once sending |
| Windows | Nothing of its own. For a document whose stream can't seek, the IPP printer's exception passes through, now a `PrinterUnreachableException` | As before |

- **TLS failures stay as they were,** a `PrintCertificateException` or a `PrintException`. Nothing of a job is sent before the handshake either, but a certificate that isn't trusted won't be trusted an hour later, so the outbox shouldn't wait for it.
- **`IppConnectionErrors.IsConnectFailure`** is true for the new type whatever its inner exception, as well as for the shapes it knew, so the Windows route falls back to the spooler for either.
- **The fake IPP client** (`FakeIppClient.AddUnreachable`) throws the new type, as the adapter now does.
- **The documentation** of `IPrinter.SubmitAsync`, both overloads, `IPrintSystem.FindPrinterAsync` and `IPrinterCatalog.GetPrinterAsync` names it; `GetPrinterAsync`'s `PrinterNotFoundException` now says it means the ID was answered without, or isn't configured. The errors guide has it in its table and in "Should you retry?", and its example catches it, as `HandlingErrors.cs` does. The API reference is regenerated.

**Tests,** red first, then green: the exception itself (2); `IsConnectFailure` for the type (1); the adapter for each connect failure and the connect timeout, and failures once connected staying `PrintException` (5); a real refused connection through `IppNetworkPrintSystemFactory` and through `CupsPrintSystemFactory` (2); AppSocket refused, timed out, not resolved, and reset once connected (4), with the status probe's test changed (1); and the Windows route falling back for the type, and passing it through for a stream that can't seek (2). Every suite of the five projects passes on .NET 10 and .NET 11, as do the catalog, health check, preview, shared code, API reference and examples suites, and the IPP, CUPS and Windows integration tests against the virtual printers' container.

### What building found (DO-3, 2026-12-24)

Built test first (owner: "Start DO-3"): `Latiprimere.Outbox` and its test project, the store as stubs, its tests failing against them, then the format and the store. Everything is internal; DO-5 gives the package its public API.

- **The package isn't packed yet** (`IsPackable` false), so no release carries a package with nothing public in it, and the release workflow needs no SBOM for it until DO-5. CONTRIBUTING lists it with the extensions, and with its test project.
- **The layout** is `outbox.lock`, then `jobs/<id>/job.json` and `jobs/<id>/document-<n>`. A job is written into `jobs/<id>.partial`, its documents flushed to the disk, then renamed, so a crash leaves all of it or nothing. A new state goes to `job.json.<n>.tmp`, then replaces `job.json`. Opening the store removes what a crash left of either.
- **IDs are version 7 GUIDs,** so they sort by time, and **each job has a sequence number,** which carries on after a restart; jobs load in that order, which DO-4 keeps for each printer.
- **The format is written by hand** with `Utf8JsonWriter` and read with `JsonDocument`, as `Latiprimere.Documents` reads its templates, so nothing needs reflection under Native AOT. It says what it is (`"format": "latiprimere-outbox-job"`) and its version (1). Only settings that differ from `PrintOptions.Default` are written, enumerations by name.
- **What a reader doesn't know:** a later version is refused, naming both versions. An option this version doesn't know refuses the job, rather than sending it without, say, its staples. Anything else unknown is ignored, so a later version can keep more about a job without raising the version. A value `PrintOptions` refuses, such as 0 copies, refuses the job.
- **A job that can't be read is logged as a warning and left in its folder,** for someone to look at, and the others load. A `job.json` that names another job than its folder is one of these, so a copied file can't be sent twice.
- **Secrets are refused by the store,** rather than by the sender as first planned, since the store is what writes to the disk. The message names the setting: `PrintContent.Password`, `PrintOptions.ReleasePin`, `AccountId` or `AccountingUserId`. The format has no place for them either.
- **Documents are copied from each stream's position to its end,** as `PrintContent` reads them, so a stream that can't seek is fine and the caller can dispose it once the job is added. They are read back as seekable files, so a document can be sent again from its start.
- **Clearing up:** a finished job's documents are deleted when it finishes, and on loading if a crash came between. `Purge` deletes the records of jobs finished longer ago than the time kept. An `Unknown` job keeps its documents, since the application may send it again. A file that can't be deleted is logged and tried again later.
- **Access:** a new folder gets an access list on Windows that gives the current user alone full control and inherits nothing; elsewhere mode 700, and files 600. A folder that exists is used as it is, so an application that chose its own access keeps it.
- **The lock** is `outbox.lock` opened with `FileShare.None`. On Unix, .NET takes it with `flock`, which a second outbox in the same process or another sees; `DOTNET_SYSTEM_IO_DISABLEFILELOCKING` would turn it off, and a network share may not honour it, which is one more reason a shared folder isn't supported.
- **For DO-4:** the store doesn't serialise changes to one job, so the sender is to be the only writer of a job's state once it is added. A text document's encoding is kept by its web name; one from a code page provider needs that provider registered before the outbox reads the job, and one that can't be had fails the job when it is opened.

**Tests,** red first (27 of 28 failed against the stubs; the one that passed checks only that the sample sets every option): the format round-tripping every setting but the secrets, compared property by property, and a guard that the sample sets each `PrintOptionKinds` value, so an option added later fails here first; the defaults; a job's state and times; no secret in the file; a later version, an unknown option, damaged files and a refused value each refused (9 in all, with the damaged files as 4 cases). The store adding and reloading a job with its documents and options; a stream that can't seek; the order over two openings; a saved state reloaded; the lock refusing a second store until the first is disposed; leftovers of a crash removed; a damaged job logged and left; each secret refused with nothing written; no documents, the same one twice and an empty printer ID refused; documents deleted and the record kept; a crash's leftover documents deleted on loading; `Purge` keeping what isn't old enough, and `Unknown` and waiting jobs; and the folder's access, by Windows' access list or the Unix mode (19, with the secrets as 4 cases). All 28 pass on .NET 10 and .NET 11, the package builds with the trim and AOT analyzers' warnings as errors, and the solution builds. The native AOT publish of `tools/aot-check` covers it once the CLI and the harness use it (DO-6).

### What building found (DO-4, 2026-12-24)

Built test first (owner: "Start DO-4"): the sender and the retry rule as stubs, with a scripted catalog and printer and a clock whose timers fire as it is moved on, then 47 tests that failed against them, then the code. All of it is internal; DO-5 puts `PrintOutbox` in front of it.

- **A loop for each printer with jobs waiting,** started when one is added or loaded and ended when it has none, so a printer that is off holds up only its own jobs. Each loop takes its printer's oldest waiting job, by its sequence number, and holds the later ones until that one is sent, fails or expires.
- **What is retried** is one rule of its own (`OutboxRetries`): `PrinterUnreachableException`; `PrinterNotFoundException` for an `ipp:dnssd:` ID only; and a `PrintException` whose `NativeErrorCode` is IPP's busy (`0x0507`) or not-accepting-jobs (`0x0506`). Anything else fails the job at once, with its message as the reason: a refusal, a connection lost during the upload, a print system's own timeout, a certificate not trusted, a printer that takes one document a job given several, or the job's documents gone from the disk.
- **The waits** are 30 seconds, doubling to 5 minutes, each cut by up to a fifth at random. The last is cut short to end at the deadline, `QueuedAt` plus `RetryFor`, so a job is tried right up to it; one that fails then expires, with the last failure as its reason. A job whose deadline passed while the outbox was stopped expires without an attempt, its reason saying it wasn't sent in time.
- **Before anything is sent the job is saved as `Sending`,** and if that can't be written it isn't sent, so a crash can't leave a job that printed looking as if it hadn't. After the attempt a failure to save is logged and the new state kept in memory; after a restart the job is found `Sending`, so `Unknown`, which is the safe side.
- **Stopping lets a job being sent finish.** If the token given to `StopAsync` is cancelled first, the send is cancelled: a job already being submitted is left `Unknown`, with its documents; one whose printer was still being looked up goes back to `Waiting`, as nothing was sent. The waits end at once.
- **After a restart** a job found `Sending` becomes `Unknown`, or `Waiting` again with `ResendUnknown`, with a warning logged either way.
- **Cancelling** works for a job that is waiting or `Unknown`, and deletes its documents; not for one being sent, which is the printer's now, nor one finished.
- **`RetryNowAsync`** wakes the printer's loop and has it try its next job without waiting for that job's next attempt.
- **Every change of state is made under one gate,** and written to disk before it is seen; a finished job's documents are deleted before it is seen finished. The sending itself is outside the gate. A `JobChanged` event reports each change once it is on disk, for DO-5's `WatchStatusAsync` and telemetry.
- **Finished jobs older than `KeepFinishedFor` are deleted** when the sender starts and, as jobs finish, at most once an hour, so no timer runs for it.
- **Found while building:** the first build showed a job as finished a moment before its documents were deleted, which a test caught once in a few runs; the order is now the other way. A print system's own timeout, thrown as an `OperationCanceledException` while the outbox wasn't stopping, would have left the job `Sending`; it now fails the job, as the upload may have reached the printer, with a test of its own.

**Tests,** red first (47, then 1 more for the timeout found later): the retry rule for each kind of failure, with the DNS-SD case, and the waits, with and without jitter (21, with the cases of the theories). The sender: a job sent at once with its documents and options; jobs queued before a start sent; an unreachable printer's job sent once it is back; the waits growing to 5 minutes over 8 attempts; busy and not accepting jobs retried; a refusal, a printer's own timeout and a printer ID not found failing at once; a DNS-SD printer found again; the last attempt at the deadline, then expiry; expiry without an attempt after a stop; two jobs for one printer one at a time and in order; another printer's job sent while one is off; `RetryNowAsync`; `Unknown` after a restart, and sent again with `ResendUnknown`; cancelling a waiting job, one being sent and an `Unknown` one; stopping while sending, with and without waiting, and while looking the printer up; adding after a stop and starting twice refused; old records deleted on starting; and each change reported (27, with the cases of the theory). All 76 of the package's tests pass on .NET 10 and .NET 11, run 15 times on each and 20 more as four copies at once without a failure; the package builds with the trim and AOT analyzers' warnings as errors, and the solution builds.

### What building found (DO-5, 2026-12-24)

Built test first (owner: "Start DO-5"): the public types as stubs with their `PublicAPI.Unshipped.txt` lines, 21 tests that failed against them, then the code.

- **`PrintOutbox` opens its folder when first used,** by `StartAsync` or `EnqueueAsync`, not in its constructor, so making one touches nothing and a job can be added before the host starts it. A second outbox on the folder fails there with `IOException`.
- **`OutboxJob` is a handle,** as `IPrintJob` is: `GetStatusAsync` reads the sender's copy, and once the job's record has been deleted, after `KeepFinishedFor`, gives the last status it saw rather than failing.
- **`WatchStatusAsync` listens to the sender's changes,** not by polling: it gives the status now, then each change, and ends once the job is finished or `Unknown`, which changes no more on its own. While building it, the sender's change event moved inside its gate: raised after it, two quick changes could reach a watcher in the wrong order, `Sending` after `Waiting`.
- **Registration:** `AddLatiprimereOutbox(configure)` checks the options at once, registers the outbox as a singleton with the catalog, the logger factory and a registered `TimeProvider`, if any, and a hosted service that starts and stops it with the host. A second call does nothing. The package now depends on `Microsoft.Extensions.Hosting.Abstractions` and `Microsoft.Extensions.DependencyInjection.Abstractions`, both MIT, like those it had; the third-party notices name them.
- **`IDisposable` as well as `IAsyncDisposable`:** a test's service provider, disposed without `await`, refused to dispose an outbox that was only async-disposable, as an application's would. `Dispose` waits for jobs being sent, as `DisposeAsync` does; everything else in the library is `IDisposable`.
- **Telemetry,** under `LatiprimereTelemetry.Name`: a span `latiprimere.outbox.send` for each attempt, with the job's ID, the printer's ID, the attempt's number and its outcome, around the catalog's own spans; and four metrics, each tagged with `latiprimere.printer.id`:
  - `latiprimere.outbox.attempts` (`{attempt}`), by `latiprimere.outbox.outcome`: `sent`, `retried`, `failed`, `expired`, `interrupted` or `abandoned`, with `error.type` for a failure;
  - `latiprimere.outbox.jobs.finished` (`{job}`), by `latiprimere.outbox.state`: `sent`, `failed`, `expired` or `canceled`;
  - `latiprimere.outbox.jobs` (`{job}`), an up-down count of the jobs not finished, by state: `waiting`, `sending` or `unknown`, counted in when an outbox loads or adds them and out when it stops;
  - `latiprimere.outbox.job.queue_duration` (`s`), from queued to sent.
  The catalog's metrics leave the printer's ID out; the outbox's carry it, as which printer's jobs are backing up is what they are for, and an application has as many printers as it sends to.
- **Packed now:** `IsPackable` is gone, with the condition new packages have that leaves out the validation baseline until their first release. A test pack passes package validation and carries the licence, the notices, the readme and both frameworks. The package is in `Directory.Packages.props`, the package readme, the installation page, the third-party notices and the API reference, whose pages are regenerated; the release scripts take every packable project. The installation page links to the reference until DO-6's guide.

**Tests,** red first: the public outbox (18, with the theory's cases): a document and several sent, with their status; a job added before starting; watching a job through a retry to sent, and a finished job given once; canceling; `RetryNowAsync`; listing and finding jobs; a release PIN refused; a second outbox refused until the first is disposed; adding after stopping refused; options out of range refused, and options changed after the outbox was made not used; and the spans and metrics of a retried, a sent and a failed job. Registration (3): the host starting and stopping the outbox, registering twice, and options refused when registered. All 97 of the package's tests pass on .NET 10 and .NET 11, 10 times on each and 20 more as four copies at once; the package builds with the trim and AOT analyzers' warnings as errors, packs, and the solution and the API reference's tests build and pass.

### What building found (DO-6, 2026-12-24)

Built test first where there was code to test (owner: "Start DO-6").

- **Looking jobs up didn't see the folder's jobs before starting.** The CLI's `outbox list` showed an empty outbox while another process had the folder: `GetJobAsync` and `GetJobsAsync` read only what this outbox had loaded, and jobs were loaded by `StartAsync`. Opening the folder now loads its jobs, recovering one interrupted while sending as `Unknown`, and every use opens it: starting, adding a job, looking jobs up and `RetryNowAsync`. So a lookup meets the lock, with `IOException`, and lists the jobs left by an earlier run, sending nothing until the outbox is started. An outbox opened but never started now counts its jobs out of `latiprimere.outbox.jobs` as it is disposed, which it didn't. Three tests, red first: jobs left in the folder listed before starting, with nothing sent; listing and looking up refused while another outbox has the folder; and the jobs counted in and out by an outbox never started.
- **Sent through the list overload.** The sender gives every job to `IPrinter.SubmitAsync(IReadOnlyList<PrintContent>, ...)`, one document too. That overload takes one document as the other would, on IPP, CUPS, Windows and port 9100 printers and in the interface's own default, so nothing changes; a fake printer of a test sees it there.
- **The harness:** `outbox.printer-off-then-on`, against the scripted printer, so on every runner: a job queued while the printer is off waits, with its reason and its next attempt, is on disk, is still there when a second outbox opens the folder, and is printed once, whole, after `RetryNowAsync` once the printer is back on its port, its printer job ID reaching the printer's job and its document deleted. The wait is counted from when the attempt failed, not when it began, so the check allows for the attempt. It runs natively in `tools/aot-check` too, which now publishes the CLI with the outbox, without a trimming or AOT warning.
- **The CLI:** `outbox print` queues a job and sends it, and `outbox run` sends what is waiting, each until every job has finished, writing each change, or Ctrl+C, which leaves the jobs for the next run; `outbox list` and `outbox cancel` show and cancel jobs. The folder is `LATIPRIMERE_OUTBOX`, or `Latiprimere\Outbox` in the local application data. `--paper` and `--tray`, which need the printer's capabilities, and `--hold`, `--cancel` and `--stats`, which follow the job on the printer, are refused with exit code 64. `samples.cli.outbox` checks it end to end, the printer off and then on: about 30 seconds, the first wait.
- **The demo:** an outbox in its data folder, over a catalog that forwards to whichever the print services were last built with, as the settings rebuild them. It starts once they are first built, so jobs left waiting are sent without asking. The Print tab has **Through the outbox**, which queues the job, the test page excepted; a printer that can't be reached says the outbox can queue the job. The Jobs page lists the outbox's jobs, newest first, following each while the page is open, with **Cancel** and **Try now**, and says so when another copy of the demo has the folder. Ten tests.
- **The example and the guide:** `JobsForPrintersThatAreOff.cs`, run by the Examples' `outbox` command and checked by `samples.examples.outbox`, registers the outbox in a generic host, queues a PDF, follows it to sent and finds it on the printer. The guide "Jobs for printers that are off" covers when to use it, setting it up, what is retried, following a job, `Unknown` jobs, telemetry and the CLI, and the installation page, the errors guide and the port 9100 guide link to it.

### Fixed after review (2026-12-24)

A review of the branch after DO-6 found four faults, each fixed test first (owner: "Fix them here"):

- **A job of several documents could print its first ones twice.** Sent as Create-Job and a Send-Document for each, a later document whose connection couldn't open threw `PrinterUnreachableException`, which the outbox took for a job sent nothing, so it sent the whole set again. Once the printer has taken a document of the job, that failure is now thrown as a `PrintException`, its message saying part of the job may be on the printer; one for the first document stays unreachable, as the job held none of them. Two tests in `IppPrinterSendDocumentTests`.
- **A PIN or an account given as a vendor option was kept on disk.** `job-password`, `job-account-id` and `job-accounting-user-id` after `ipp:` or `cups:` carry what `ReleasePin`, `AccountId` and `AccountingUserId` do, and are now refused in the same way, the message naming the key. Five tests in `OutboxStoreTests`.
- **Busy and not-accepting codes were trusted from any print system.** `NativeErrorCode` is an IPP status only for IPP and CUPS printers; a Windows queue's 1287 is `ERROR_UNIDENTIFIED_ERROR`. 0x0506 and 0x0507 are now retried only for `ipp:` and `cups:` printers. Six cases in `OutboxRetriesTests`.
- **The tests' clock could hang the suite.** Its `Advance` fired timers on the test's own thread, so the sender's continuations ran inside the test's call; about one run in 50 to 200 hung, four copies at once. It could also move the clock back when a timer made on another thread advanced by nothing. Timers now fire on the thread pool, as real ones do, and the clock never moves back.

### API review (DO-5)

Against the sketch above:

- **`PrintOutboxOptions` is a class with setters,** not a record with `required`, as `AppSocketOptions` and the other options are, so `AddLatiprimereOutbox(options => ...)` sets it as the other registrations do. The outbox copies it, so changing it afterwards does nothing, which a test shows. `Directory` is empty by default and refused so; `RetryFor` must be more than zero and `KeepFinishedFor` not negative, each at most `PrintOutboxOptions.MaximumTime`, a year, so a deadline can't overflow.
- **The list overload of `EnqueueAsync` has no default token,** and one document's has, as `IPrinter.SubmitAsync`'s two have (ADR 0087), for the same reason: RS0026 and RS0027.
- **`OutboxJob` gained `QueuedAt`,** beside `Id` and `PrinterId`, which a list of jobs wants without reading each status. Its constructor is internal; jobs come from the outbox.
- **`OutboxJobStatus` is a sealed record,** as `PrintJobStatus` is: the job's and printer's IDs, the state, when it was queued, the attempts, the last and next attempt, when it finished, the printer's job ID and the reason, with `IsFinished`. `Unknown` isn't finished: the application decides it, by canceling it or by restarting with `ResendUnknown`.
- **`OutboxJobState.Canceled`,** spelled as `PrintJobState.Canceled` is, with the internal state and the job file's name for it changed to match before anything shipped.
- **`PrintOutbox` is `IAsyncDisposable` and `IDisposable`,** as found above.
- **Left out, as nothing needs them yet:** a way to resend an `Unknown` job other than `ResendUnknown` at the next start; changing a waiting job; events on the outbox itself, which `WatchStatusAsync` and the metrics cover. Each can be added later without breaking anything.

### API review (DO-2)

- **The name** sits beside `PrinterNotFoundException` and `PrintSystemUnavailableException`, and says what happened to the caller, not how it was found.
- **Sealed,** with the three usual constructors and no properties of its own, as `PrintSystemUnavailableException` has. The message names the printer or server. A `PrinterUri`, as `PrintCertificateException` has, was left out: AppSocket printers have none, and an `init` property can be added later without breaking anything.
- **Derived from `PrintException`,** so every `catch` keeps working. Only code that checks for exactly `PrintException` sees a change, which the changelog says.
- **Busy isn't one,** nor a subtype: busy is an answer from a printer that was reached, which keeps `NativeErrorCode` `0x0507`, and the outbox reads it there (DO-4).
- **No other public member changes.** `PublicAPI.Unshipped.txt` gains the type and its constructors only.

## Options considered

- **Direct IPP only,** inside `IppPrinter`, as ADR 0017's retry is. Simpler, but a print spooler in the core, which ADR 0017 rejected, and nothing for AppSocket or a print server that is off. Rejected.
- **Retrying every failure.** A connection lost during an upload may already have printed, so a job could come out twice. Rejected.
- **Telling failures apart inside the outbox,** by their inner exceptions and native codes. Nothing public promises those, so an adapter's change would break it without a word. Rejected for the public exception.
- **Encrypting secrets now,** through Data Protection. A key ring to configure and a dependency for every user of the package, for a case that can wait. Left for later.
- **Several processes sharing a folder,** with a lock for each job. Web farms are better served by a queue of their own. Rejected for now.

## Consequences

- **A printer ID that is simply wrong** fails at its first attempt, with `PrinterNotFoundException` as the reason, except a DNS-SD name, which waits as long as one that is off, as the two can't be told apart (Q10). Each attempt on one logs a warning naming the printer.
- **Options a printer doesn't apply** are found only when it is first reached, not when the job is queued.
- **Documents are on disk** until sent, readable by the user the application runs as.
- **ADR 0055's note** that the outbox would live in the catalog's layer no longer holds: it is a package over the catalog.
