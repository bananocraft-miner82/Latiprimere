# 0077: Holding, releasing and restarting jobs, and job priority

- Status: Accepted
- Date: 2026-12-09

## Context

An application can submit, follow, cancel and list jobs ([ADR 0049](0049-following-printers-and-jobs.md), [ADR 0070](0070-a-printers-queue-of-jobs.md)), but it can't stop a job from printing until it's ready, put one ahead of others, or print one again. The core review of 2026-11-23 listed this as Tier 2 item 7 ([plan.md](../plan.md)), to be built now, not held for 1.0 (owner, 2026-12-01). Owner, 2026-12-09: "Let's do both the documents stage 0 and Holding and releasing jobs … Put together a plan for review first", then, to the plan's questions:

- **Print later:** "Hold indefinitely and release." There is no time to hold until; the application releases the job itself.
- **Restart:** "Yes, include restart."
- **Changing a queued job's priority:** "Yes, include it."
- Owner, 2026-12-09: "Draft ADR0077".

Who needs it:
- **Back-office applications:** print a batch held, check it, then release it; or hold a job until a person is at the printer.
- **Kiosks and shops:** put an urgent job (a receipt, a boarding pass) ahead of a long one already waiting.
- **Support and recovery:** print again a job that came out jammed or on the wrong paper, without the application having to keep the document.
- **The demo app's Jobs page:** acting on the queue it lists ([ADR 0068](0068-demo-app.md)).

What the print systems offer:
- **IPP** (RFC 8011), for network printers and CUPS:
  - **Hold-Job and Release-Job** are optional operations. A job held is `pending-held` until released. A printer lists the ones it supports in `operations-supported`, which Latiprimere already reads when it finds a printer, for Validate-Job.
  - **`job-hold-until`** holds a job from the moment it's created. Its values are in `job-hold-until-supported`: `indefinite`, held until Release-Job, and the time-of-day keywords `day-time`, `evening`, `night`, `weekend`, `second-shift` and `third-shift`. PWG 5100.11 adds `job-hold-until-time`, a date and time, which few printers take.
  - **`job-priority`** runs from 1 to 100, with 100 the highest and 50 the usual default. `job-priority-supported` gives the number of levels the printer really has.
  - **Set-Job-Attributes** (RFC 3380) changes a job that hasn't printed. `job-settable-attributes-supported` lists the attributes it can change.
  - **Restart-Job** prints a job again, under its own ID. RFC 8011 deprecates it in favour of PWG 5100.11's Resubmit-Job, which makes a new job. SharpIppNext doesn't model Resubmit-Job, and printers rarely list it.
  - **Many network printers have none of these.** An IPP Everywhere printer needn't hold, prioritise or restart. A printer that doesn't know an attribute may print the job anyway and ignore it.
- **CUPS** supports all of them for its queues:
  - Hold-Job, Release-Job and `job-hold-until`, with `indefinite` and times of day. CUPS also takes `HH:MM` in UTC, up to a day ahead.
  - `job-priority`, and Set-Job-Attributes to change it on a job that is waiting.
  - Restart-Job, for a stopped or finished job, as long as CUPS still has the job's files (`PreserveJobFiles`). The job goes back to `pending` with the same ID.
  - Only a job's owner or an administrator may act on it.
- **The Windows spooler**, through `SetJob`:
  - `JOB_CONTROL_PAUSE` and `JOB_CONTROL_RESUME` pause and resume a job, even one that is printing. A paused job already maps to `PrintJobState.Held`.
  - `JOB_CONTROL_RESTART` starts a job again from its beginning. Whether it applies to a job that has printed on a queue that keeps printed documents is to be tried (D4).
  - `JOB_INFO_1.Priority`, set with `SetJob` at level 1, runs from 1 to 99. A queue's jobs default to its `DefaultPriority`, usually 1, the lowest.
  - The job's ID is known once `StartDocPrinter` or GDI's `StartDoc` returns, before any of its data is written. So a job can be paused, or given a priority, before it can print.
  - A user may act on their own jobs; others' need the queue's "Manage documents" permission.
- **A Windows queue with `WindowsOptions.PrintPdfOverIpp` on** sends PDF jobs to its IPP printer, unless that printer can't do what the job asks, when the queue prints it ([ADR 0067](0067-reverse-orientations-and-more-colour-modes.md), `FindUnsupported`).
- **AppSocket** ([ADR 0073](0073-appsocket-print-system.md)) has no queue: a job is sent at once.

What exists:
- `PrintJobState.Held` and the reason `job-hold-until-specified`, which status already reports.
- **IPP vendor options** for `ipp:job-hold-until` (named "Hold until") and `ipp:job-priority` (a number from 1 to 100), listed in capabilities ([ADR 0032](0032-vendor-options-in-capabilities.md)).
- **SharpIppNext 5.0.3** models Hold-Job, Release-Job, Restart-Job and Set-Job-Attributes. `IIppClient` has none of them yet.
- **The Windows interop** declares `SetJob` and `JOB_INFO_1.Priority`, and uses `SetJob` only to delete a job.
- **The rules for adding these:**
  - [ADR 0044](0044-room-to-grow-after-1-0.md): new members on `IPrintJob` have default implementations.
  - [ADR 0055](0055-catalog-printers.md): a new `PrintOptions` setting gets a `PrintOptionKinds` flag, and a printer that doesn't apply it refuses it.
  - [ADR 0056](0056-typed-options-before-1-0.md): a vendor key is refused when the typed option that sends the same attribute is set.

## Decision

Owner, 2026-12-09: "Accept ADR 0077": D1 to D9 as recommended.

**D1. Acting on a job.** Recommended: four new `IPrintJob` members, each with a default implementation that throws `NotSupportedException`:

```csharp
Task<bool> HoldAsync(CancellationToken cancellationToken = default)
Task<bool> ReleaseAsync(CancellationToken cancellationToken = default)
Task<bool> RestartAsync(CancellationToken cancellationToken = default)
Task<bool> SetPriorityAsync(int priority, CancellationToken cancellationToken = default)
```

- **`bool`, as `CancelAsync` gives:** `true` when the print system did it. `false` when the job is in a state where it can't apply, as when it has finished or is no longer held, which can happen between reading its status and asking. IPP's `client-error-not-possible` and `client-error-not-found` give `false`, as for Cancel-Job.
- **`NotSupportedException`** when the print system or the printer can't do it at all, before anything is sent. For IPP, that's when the operation isn't in `operations-supported`. An IPP printer that answers `server-error-operation-not-supported` gives the same exception.
- **`PrintException`** when it's refused for another reason, such as a job that belongs to someone else. Whose jobs a user may act on is the print system's decision, as for cancelling ([ADR 0070](0070-a-printers-queue-of-jobs.md), D3).
- **Holding follows the print system** for a job that is already printing:
  - IPP holds only jobs that haven't started, so `HoldAsync` gives `false` for the rest.
  - Windows pauses a printing job where it is, as its own queue window does, and the printer may finish the pages it has already received.

  The documentation says so, rather than Latiprimere reading the status first to make them alike, which would still race the printer.
- **Jobs found again** with `GetJobAsync`, or from `GetJobsAsync`, have the members too, so an application can hold or release jobs it didn't submit, where the print system lets it.
- *Alternatives:*
  - Members that return nothing and throw when the job can't be held, which would make a common race an exception.
  - One `ControlAsync(JobControl)` member with an enum, which would need ADR 0044's rules for enums that may grow, and would hide which print systems do what.

**D2. Holding a job when it's submitted.** Recommended: `PrintOptions.Hold`, a `bool`, `false` by default. When `true`, the job is held until `ReleaseAsync` is called. There is no time to hold until (owner, above).

- **IPP and CUPS** send `job-hold-until=indefinite`.
- **Refused unless the printer can release it:** the job is refused with `NotSupportedException` unless `job-hold-until-supported` lists `indefinite` and `operations-supported` lists Release-Job. A printer that ignored the attribute would print at once, which is the harm a hold is there to stop. A printer that held a job it couldn't release would keep it for good.
- **Windows** pauses the job as soon as its ID is known, after `StartDocPrinter` or `StartDoc` and before its first byte is written. A spike checks this first (D9): on a queue set to start printing immediately, the paused job's data must reach neither the port nor the file.
- **A Windows queue sending PDFs over IPP** sends a held job to its IPP printer only if that printer can hold it, by D2's own check. Otherwise the queue prints it, as for other options that printer lacks.
- **AppSocket** doesn't list it in `AppliedOptions`, so the catalog refuses it.
- **`PrintOptionKinds.Hold`** is its flag.
- *Alternatives:*
  - A `DateTimeOffset` to hold until. Owner: hold indefinitely only, as CUPS takes a time only within a day, Windows only a daily start time, and most printers neither.
  - A `JobHold` type with room for times later. A `bool` can be joined by a later property without breaking anything.

**D3. Priority.** Recommended: `PrintOptions.Priority`, an `int?` from 1 to 100 with 100 the highest, `null` by default for the print system's own default. `SetPriorityAsync` changes it on a job that hasn't printed.

- **IPP's scale,** as two of the three print systems use it. On Windows, 100 becomes 99; every other value is the same, so the order holds.
- **The defaults differ, and the documentation says so:**
  - IPP's and CUPS's is usually 50;
  - a Windows queue's is its `DefaultPriority`, usually 1, so on Windows any priority set puts the job ahead of ones that set none.
- **Values outside 1 to 100** are refused with `ArgumentOutOfRangeException`: by `PrintOptions.Priority`'s setter, as `PrintJobQuery.Limit` does, and by `SetPriorityAsync`.
- **At submission:**
  - IPP and CUPS send `job-priority`, refused with `NotSupportedException` unless the printer's `job-priority-supported` gives more than one level.
  - Windows sets `JOB_INFO_1.Priority` with `SetJob` when the job's ID is known, as for a hold.
- **Afterwards:**
  - IPP uses Set-Job-Attributes, only when `operations-supported` lists it and `job-settable-attributes-supported` lists `job-priority`. Otherwise `NotSupportedException`.
  - Windows uses `SetJob` at level 1, with the position left unchanged.
- **The priority is read back** as `PrintJobInfo.Priority`, an `int?` from `job-priority` or `JOB_INFO_1.Priority`, as ADR 0070's D2 left for this item. It isn't added to `PrintJobStatus`: a status is reported again when it changes ([ADR 0049](0049-following-printers-and-jobs.md)), and a change of priority isn't a change in the job's progress.
- **`PrintOptionKinds.Priority`** is its flag.
- *Alternatives:*
  - An enum (`Low`, `Normal`, `High`, `Urgent`), simpler to read, but it can't say where a job stands against other applications' jobs, and would need the enum rules.
  - The spooler's 1 to 99, which IPP would have to scale.

**D4. Restarting a job.** Recommended (owner: "Yes, include restart"): `RestartAsync` prints the job again from the start, under the same ID, where the print system still has its document.

- **CUPS:** Restart-Job, for a stopped, cancelled, aborted or finished job, while CUPS keeps its files.
- **Network printers:** Restart-Job, where `operations-supported` lists it, which is rare. Resubmit-Job isn't used: SharpIppNext lacks it, few printers have it, and it makes a new job, which `IPrintJob` can't become.
- **Windows:** `JOB_CONTROL_RESTART`. Building tries it on the test queues in every state: queued, printing, paused, and printed on a queue that keeps printed documents. The documentation lists what the spooler takes.
- **`false`** when the print system no longer has the document, or no longer has the job.
- **The same `IPrintJob` follows the job again.** A watch that ended when the job first finished has ended, so a new `WatchStatusAsync` follows the restart. A job object that remembers it was cancelled (the IPP and Windows jobs do, to report `Canceled`) forgets that when the restart is accepted.
- **Not counted again as a submission** by the metrics ([ADR 0065](0065-tracing-and-metrics.md)). Its new end is recorded when it is followed, as any job's is.
- *Alternative:* left to an ADR of its own, as its meaning differs between print systems. Owner: include it.

**D5. Saying beforehand what a printer can do.** Recommended: three new `PrinterCapabilities` properties, `bool?` like `SupportsPageRanges`, with `null` for not known:

| Property | IPP and CUPS | Windows |
|---|---|---|
| `SupportsHoldingJobs` | `job-hold-until-supported` lists `indefinite`, and `operations-supported` lists Hold-Job and Release-Job | `true` |
| `SupportsJobPriority` | `job-priority-supported` gives more than one level | `true` |
| `SupportsRestartingJobs` | `operations-supported` lists Restart-Job | `true` |

- **Each member still checks its own operation** when called, so a printer that lists Release-Job but not Hold-Job can still release a job held at submission.
- **Changing priority afterwards** isn't a property of its own. `SetPriorityAsync` gives `NotSupportedException` where it can't, which the guide says is mostly network printers.
- **AppSocket** gives `false` for all three.
- *Alternative:* a flags enum of job operations, which a UI could test at once, but which would need ADR 0044's rules for enums.

**D6. The vendor options these replace.** Recommended, as ADR 0056 did:
- **`ipp:job-priority`** is no longer listed among vendor options, as `Priority` covers it all. It's refused, as a vendor key, alongside `Priority`.
- **`ipp:job-hold-until` stays listed:** its times of day aren't covered by `Hold`, so it stays the way to reach them. It's refused alongside `Hold`, and works alone as before.
- The changelog says so for preview users.

**D7. The catalog.** Recommended: `CatalogPrintJob` forwards each member, with a span for each, as for cancelling ([ADR 0065](0065-tracing-and-metrics.md)):
- `latiprimere.job.hold`, `latiprimere.job.release`, `latiprimere.job.restart` and `latiprimere.job.set_priority`;
- each with the printer and job IDs, as `latiprimere.job.cancel` has;
- no new metrics.

`CatalogPrinter` refuses `Hold` and `Priority` for printers that don't apply them, by the rule it already has. `IPrinter.AppliedOptions`'s default implementation doesn't list the two new flags, as an `IPrinter` written for an older version wouldn't apply them.

**D8. Following, testing and showing it.** Recommended:
- **The fake IPP printer** (`Latiprimere.FakeIppPrinter`) learns:
  - Hold-Job, Release-Job, Restart-Job and Set-Job-Attributes;
  - `job-hold-until` and `job-priority`;
  - a profile that lists none of them, and one that ignores `job-hold-until`, for D2's refusal.
- **Tests:**
  - **Abstractions:** the defaults throw; `Priority`'s range.
  - **IPP, with the scripted printer:** each operation and its `false` cases; refusals from `operations-supported` and the `-supported` attributes; the vendor keys refused alongside.
  - **CUPS, in CI:** a job held at submission, listed as held, then released; a job's priority changed while the queue is stopped; a cancelled job restarted.
  - **`ippeveprinter`, in CI:** what it lists, and that it is used or refused accordingly.
  - **Windows:**
    - `SetJob` mapped, through fakes;
    - on the test queues, a job held at submission whose data doesn't reach the port's file until released;
    - priority set and read back;
    - restart in each state (D4).
  - **The catalog:** forwarding, spans and refusals.
- **End-to-end:**
  - an `ipp.jobs.hold-release` scenario;
  - an `ipp.jobs.priority` scenario;
  - the Examples sample's new example.
- **Samples:**
  - **The CLI:**
    - `hold`, `release` and `restart <printer-id> <job-id>`;
    - `priority <printer-id> <job-id> <1-100>`;
    - `--hold` and `--priority` on `print`;
    - the priority in `jobs`.
  - **The Examples sample:** a job printed held, its status shown, then released.
  - **The demo:**
    - the Print tab gets hold and priority;
    - the Jobs page gets Hold, Release, Restart and a priority for each job;
    - the capabilities view shows D5's properties;
    - ADR 0068's coverage table is updated.
- **Docs:**
  - the "Print options and jobs" guide gains a section on holding, releasing and restarting a job and its priority, with a table of what each print system does;
  - the changelog, the API reference and plan.md.

**D9. When, and in what order.** Recommended: built now, on `feature/hold-and-release-jobs`, released in the next preview, with its public API reviewed in the pull request, as ADR 0070's was.
- **The Windows spike comes first.** It has to show that a job paused straight after it's started never reaches the printer until released.
- **If the spike fails,** Windows leaves `Hold` out of `AppliedOptions`, so the catalog refuses it there, and `HoldAsync` and `ReleaseAsync` still work. This ADR's "What building found" would then say so.

### Public API (additive)

- **`IPrintJob`:** `HoldAsync`, `ReleaseAsync`, `RestartAsync` and `SetPriorityAsync`, each with a default implementation that throws `NotSupportedException`.
- **`PrintOptions`:** `Hold` (`bool`, `false`) and `Priority` (`int?`, `null`, 1 to 100).
- **`PrintOptionKinds`:** `Hold` and `Priority`.
- **`PrinterCapabilities`:** `SupportsHoldingJobs`, `SupportsJobPriority` and `SupportsRestartingJobs`, each `bool?`.
- **`PrintJobInfo`:** `Priority` (`int?`).

### What it touches

- **Abstractions:** the members, properties and flags, their documentation, and messages for the defaults' `NotSupportedException`.
- **IPP:**
  - `IIppClient`'s four new operations and their SharpIppNext adapter;
  - `IppPrintJob`'s members, which need the printer's operations, passed in as `IppPrinter` already holds them;
  - `job-hold-until` and `job-priority` in `IppJobTemplateMapper`, with D2's and D3's checks;
  - the capabilities and `PrintJobInfo` mapping;
  - `IppVendorOptionMapper`'s exclusions.

  CUPS queues are `IppPrinter`s, so CUPS gets it with no code of its own, and is tested on its own.
- **Windows:**
  - `IWinSpool`'s pause, resume, restart and priority calls, and their `UnavailableWinSpool` refusals;
  - the pause and priority set between starting a job and writing to it, on the raw and GDI routes;
  - `WindowsIppMatch.FindUnsupported` for `Hold` and `Priority`;
  - `JOB_INFO_1.Priority` into `PrintJobInfo`.
- **AppSocket:** `false` for D5's capabilities. Its jobs keep the defaults' `NotSupportedException`.
- **The catalog:** `CatalogPrintJob`'s members and spans, and the two new flags.

## Consequences

- **An application can hold, release, restart and reorder jobs** where the print system can, and ask beforehand whether it can.
- **Most network printers reached directly can do none of it.** CUPS and the Windows spooler can, so an application that needs holding should print through a queue. The guide says so.
- **Behaviour differs at the edges:**
  - holding a printing job (D1);
  - the default priority (D3);
  - what can be restarted (D4).

  Each is documented rather than evened out, as evening it out would need status reads that still race the printer.
- **A held job stays held** until something releases it. An application that holds jobs and then forgets them leaves them in the queue; `GetJobsAsync` finds them again.
- **`ipp:job-priority` stops being listed** among vendor options, which a preview caller reading it would notice (D6).
- **An `IPrinter` or `IPrintJob` class of an application's own** keeps compiling, and throws for the new members until it implements them, as ADR 0044 allows.

## What the spike found (2026-12-09)

Owner, 2026-12-09: "Start the spike". It used a throwaway program outside the repository, calling `StartDocPrinter`, GDI's `StartDoc` and `SetJob` directly. It ran on the local test queues and on the Microsoft, XPS and ZDesigner drivers, printing to files.

**The hold works when the job goes to the queue's own port:**
- **Raw route:** a job paused 1.5 ms after `StartDocPrinter` on "Latiprimere Raw" stayed paused. The queue's port is a file, and its settings are to start printing immediately. Nothing reached the port:
  - while the first bytes were written;
  - while 2 MiB more were written;
  - across a page boundary;
  - in the 10 seconds after `EndDocPrinter`.

  It printed in full once resumed. Twenty more jobs, each paused, written, ended, watched for 2 seconds and resumed, gave the same: none reached the port while paused, and all printed.
- **GDI route:** the same on "Latiprimere Raw", with two pages. `EndDoc` returned at once and the job stayed paused until resumed.
- **Priority set before any data was written** (D3) read back as set: 77.

**With an output file, submitting blocks until the job is released.** This is on both routes and every driver tried:
- the routes: GDI's `lpszOutput` and `DOC_INFO_1.pOutputFile`, which `PrintOptions.OutputFile` uses;
- the drivers: Generic / Text Only and ZDesigner (v3), and Microsoft Print to PDF and the XPS Document Writer (v4).

In each case `EndDoc` or `EndDocPrinter` waited until the job was resumed: 15 seconds when a watchdog resumed it, and six minutes in the first run, until it was resumed by hand. Nothing was written before the resume, and the output was written as soon as it came. Without a paused job, the same calls took 50 to 530 ms. So the spooler waits for a job printed to a file to finish before `EndDoc` returns, and a held job never finishes.

**So D2 needs one addition:** on Windows, `Hold` with `OutputFile` is refused with `NotSupportedException` before anything is spooled, as raw data with page ranges is ([ADR 0056](0056-typed-options-before-1-0.md)). Otherwise `SubmitAsync` would wait until something else released the job, and nothing could, as the caller wouldn't yet have the job. D9's fallback, leaving `Hold` out of `AppliedOptions` on Windows, isn't needed.

**Not shown:**
- **The race the spike was for didn't appear.** "Latiprimere Raw" is set to print while spooling, but an unpaused job's data didn't reach the port before `EndDocPrinter` either, even after 2 MiB and a page boundary. So the spike shows that a job paused before its first byte stays held, not that pausing beats a spooler that has already started sending.
- **A v4 driver printing to its own port without an output file wasn't tried.** Every v4 queue on hand is either a real printer (the HP's class driver) or prompts for a file name (Microsoft Print to PDF, the XPS writer). One sheet on the HP's queue, held and then released, would show it.

**Also learned:**
- PowerShell's `Resume-PrintJob` was refused with "Access was denied" for the spike's own paused job, while `SetJob` through a handle opened with `PRINTER_ACCESS_USE` resumed it. A user's own jobs need no more access than printing does.
- Generic / Text Only drops text drawn with `TextOut`: a GDI job to it is only form feeds. The integration tests must judge a GDI job's output by the port file's size and time, not by its text.

## What building found (2026-12-09)

Owner, 2026-12-09: "Yes, build", which also accepted the spike's addition to D2. Built on `feature/hold-and-release-jobs` as decided, with these differences and findings:

- **Set-Job-Attributes is sent without reading `job-settable-attributes-supported` first.** D3 had `SetPriorityAsync` check that `job-settable-attributes-supported` lists `job-priority`. Reading it would take a Get-Printer-Attributes request the job doesn't otherwise make, and CUPS doesn't list it. So the job checks only that `operations-supported` lists Set-Job-Attributes. A printer that then answers `client-error-attributes-not-settable` or `client-error-attributes-or-values-not-supported` gives the same `NotSupportedException` D3 asked for, naming the printer.
- **SharpIppNext doesn't read `job-priority` from a job's attributes.** The client adapter copies it into `job-priority-actual` (PWG 5100.8) where the printer gives no actual priority, and `PrintJobInfo.Priority` is read from that. A printer that gives `job-priority-actual` has it used, as the priority it is printing with.
- **`IppPrinter` needed its own `AppliedOptions`.** It had used the interface's default, which by D7 leaves out `Hold` and `Priority`, so the catalog refused both for every network printer and CUPS queue. The end-to-end scenarios found it. `IppPrinter` now lists every flag, as `WindowsPrinter` does; a test keeps it so.
- **Windows sets the hold and priority on both routes in one place** (`WinSpoolApi.ApplyJobStart`), straight after `StartDocPrinter` or `StartDoc`, before anything is written. On the test queues, a job held at submission wrote nothing to the port's file until released, and a priority set at submission and changed afterwards read back as set, 100 as 99.
- **Windows restarts:**
  - on the test queues, `JOB_CONTROL_RESTART` was accepted for a job held while waiting in a paused queue;
  - it was accepted for a printed job kept by "Keep printed documents", which printed again under the same ID;
  - for a job the spooler no longer has, it fails with `ERROR_INVALID_PARAMETER`, which gives `false`.

  The guide's table says so.
- **`HoldAsync` on Windows reads the job first,** and gives `false` for one that has finished, as pausing a printed job kept in the queue would otherwise succeed and mean nothing. `ReleaseAsync` gives `false` for a job that isn't paused, as IPP does for one that isn't held.
- **One priority level doesn't order jobs.** D3 and D5 first read any `job-priority-supported` as ordering jobs. It is the number of levels, and `ippeveprinter` and many IPP Everywhere printers give 1, so every job has the same priority. An audit of the branch found it; a printer now orders jobs only when it gives more than one level, on IPP, CUPS and the Windows route alike.
- **`ipp:job-hold-until` is checked as `Hold` is.** D6 kept the key for times of day, but D2's harm applies to it too: a value the printer doesn't list is ignored and the job printed at once, and `indefinite` on a printer without Release-Job holds the job for good. The audit found the key bypassed D2's check. A job with it, or CUPS's `cups:job-hold-until`, is now refused with `NotSupportedException` before anything is sent unless `job-hold-until-supported` lists the value, and, for `indefinite`, `operations-supported` lists Release-Job. A time of day doesn't need Release-Job, as the printer releases the job itself. The fake printer's `SupportsReleasingJobs` gives a printer that holds such a job but can't release it. On Windows, a PDF sent over IPP whose printer refuses the key isn't left to the queue, which ignores `ipp:` keys and would print it at once: the refusal has its own type, as text with a character no layout can show does (ADR 0048), which the route's fallback doesn't catch.
- **The fake's profile that ignores `job-hold-until`** (D8) is `SupportsJobControl` turned off. It first held such a job anyway, so no test would have seen D2's refusal fail. It now prints the job at once, as a printer that doesn't know the attribute does.
- **The CLI's capability labels** are "Holding:", "Priority:" and "Restarting:", to fit its 14-character column.
- **D2's check is kept five minutes.** It first asked the printer before every held or prioritised job, so a batch of fifty asked fifty times. What the printer lists is now kept as its default paper is, and taken from a capabilities read, or the Windows route's own question, when there was one. A printer changed meanwhile is seen within five minutes; until then, a job it can no longer hold is refused by the printer, as before D2.
- **A restart clears only the cancel before it.** The IPP and Windows jobs report a job that leaves after a cancel as cancelled, and a restart clears that. A cancel accepted while the restart was on its way was cleared too, so the job was reported completed. The catalog likewise counts one end for each print, so a final state read before a restart and answered after it isn't taken as the restart's end.
- **"Nothing is sent" holds only where the refusal is known beforehand.** For a CUPS queue, whose operations aren't read first, and for a priority change, sent without `job-settable-attributes-supported` as CUPS doesn't list it, the `NotSupportedException` comes from the printer's refusal. `IPrintJob`'s docs say so.
- **A queue that prints directly can't hold a job either.** The audit suspected it, and a throwaway queue with "Print directly to the printer", on a file port, confirmed it: a held raw job's `SubmitAsync` was still waiting after 30 seconds, while the same job unheld returned in a tenth of a second. A queue on `FILE:` held and released a raw job normally. So D2's Windows addition covers `PRINTER_ATTRIBUTE_DIRECT` too: `Hold` is refused before anything is spooled, and the queue's `SupportsHoldingJobs` is `false`. A held PDF that goes over the queue's IPP printer is unaffected.
- **CUPS holds a printing job.** D1 took IPP's rule, that only a job that hasn't started can be held, for CUPS too. The audit suspected otherwise, and the test container confirmed it: CUPS 2.4.2 accepts Hold-Job for a job that is printing, stops its backend, and on Release-Job prints it again from the first page, so a 12-line job came out as 3 + 12 lines. `HoldAsync` on IPP and CUPS now reads the job's state first, and gives `false` without sending Hold-Job when it is printing or stopped part way through. That's the status read the Consequences call racy: a job that starts in the moment between the two requests is still held and printed again, but the window is two requests long rather than the whole job.
- **The test container crashed on job control.** Its `cupsd.conf` exempts Cancel-Job from "Require user @OWNER @SYSTEM", as Debian's 2.4.2-3+deb12u10 crashes when it checks that rule for a user with no account in the container. Hold-Job, Release-Job, Restart-Job and Set-Job-Attributes weren't exempted, so the first CUPS integration test to use one stopped cupsd and every test after it failed: 23 of 100. They're exempted too now. Later (2026-12-24, ADR 0087): 2.4.2-3+deb12u11 doesn't crash, so the exemption is gone and the stock rule is back.
- **The fake printer prints one job at a time,** the one with the highest priority first, so a scenario shows ordering rather than only the attribute being sent.
- **Not tried here:** CUPS and `ippeveprinter` need Docker, which wasn't running, so their integration tests and the Examples sample's `held` run in CI only. One sheet on the HP's queue, held then released, is still to do when the owner says (D9).
