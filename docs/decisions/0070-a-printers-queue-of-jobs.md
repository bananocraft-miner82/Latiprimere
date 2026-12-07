# 0070: A printer's queue of jobs

- Status: Accepted
- Date: 2026-12-07

## Context

An application can follow the jobs it submitted, and find one again by its ID after a restart (`IPrinter.GetJobAsync`), but it can't ask a printer what is waiting at it. The capability review of 2026-11-23 listed this as a gap ([plan.md](../plan.md), "A printer's queue of jobs"), to be built now, not held for 1.0 (owner, 2026-12-01). Owner, 2026-12-07: "Draft the ADR".

Who needs it:
- **Back-office and kiosk applications:** "what's ahead of my invoice?", "is anything stuck?", and clearing out jobs left behind by a crash, whose IDs were never saved.
- **The demo app:** its Jobs page lists only jobs it printed or was given the ID of ([ADR 0068](0068-demo-app.md), DA-4), and can't show what a queue holds.
- **Holding, releasing and restarting jobs** (Tier 2 item 7), which act on jobs an application finds this way.

What the print systems offer:
- **IPP, for CUPS queues and network printers:** Get-Jobs, required of every IPP printer (RFC 8011, section 4.2.6). It takes `which-jobs` (`not-completed`, the default, or `completed`), `my-jobs` (only the requesting user's), `limit`, and `requested-attributes`. Each job comes back with the attributes asked for, such as `job-id`, `job-name`, `job-originating-user-name`, `job-state`, `job-state-reasons` and `date-time-at-creation`. SharpIppNext 5.0.3 models it (`GetJobsRequest`, with `WhichJobs`, `MyJobs` and `FirstIndex`); `IIppClient` doesn't have it yet.
- **CUPS keeps others' details private.** By default, its `JobPrivateAccess` and `JobPrivateValues` hide a job's name, its user and the host it came from from everyone but its owner and administrators. The jobs are still listed, without those values. CUPS also keeps finished jobs for a while (`PreserveJobHistory`), up to `MaxJobs`, 500 by default.
- **Network printers** list their own jobs from every computer that printed to them. Some keep a short history of finished jobs; some keep none. A printer may hide others' details too (PWG 5100.13's `job-privacy-attributes` and `job-privacy-scope`). `requesting-user-name` is only what Latiprimere says, so `my-jobs` is a filter, not a guarantee.
- **The Windows spooler:** `EnumJobs` gives each job's `JOB_INFO_1`, which Latiprimere already reads for one job (`GetJob`): its owner (`pUserName`), document name (`pDocument`), when it was submitted, its position, its status flags and pages printed. Any user who can print to a queue can list its jobs, everyone's, with their document names. The spooler forgets a job once it has printed, unless the queue keeps printed documents.
- **A Windows queue with `WindowsOptions.PrintPdfOverIpp` on** sends PDF jobs straight to its IPP printer, never through the spooler ([ADR 0027](0027-direct-ipp-for-windows-queues.md), [ADR 0036](0036-wsd-queues-over-ipp.md)). They have IDs with a prefix, which `GetJobAsync` already sends to that printer. The spooler doesn't list them.

What exists: each print system can already map a job's attributes or `JOB_INFO_1` to a `PrintJobStatus` (`IppJobStatusMapper`, `WindowsJobStatusMapper`), and make an `IPrintJob` from an ID. The catalog wraps jobs in `CatalogPrintJob` ([ADR 0055](0055-catalog-printers.md)). [ADR 0044](0044-room-to-grow-after-1-0.md) sets the route for a member like this: on `IPrinter`, with a default implementation, so other `IPrinter` classes keep compiling.

## Decision

Owner, 2026-12-07: "Accept ADR 0070": D1 to D8 as recommended.

**D1. The member, and what it gives.** Recommended: `IPrinter.GetJobsAsync`, giving a description of each job rather than the job objects:

```csharp
Task<IReadOnlyList<PrintJobInfo>> GetJobsAsync(PrintJobQuery? query = null, CancellationToken cancellationToken = default)
```

- **Descriptions, as a listing of printers gives `PrinterInfo`,** and `GetJobAsync(info.JobId)` gives the job to follow or cancel. A list of `IPrintJob`s would need a status read for each job to show anything, one request per job, when Get-Jobs and `EnumJobs` give it all in one.
- **The default implementation throws `NotSupportedException`,** as `IdentifyAsync` does, so an `IPrinter` class of an application's own keeps compiling, and says it can't rather than giving an empty queue.
- **A list, not `IAsyncEnumerable`:** a queue is small, and D5 limits it. A list can be counted and shown at once.
- *Alternatives:* `IReadOnlyList<IPrintJob>`, with the status read for each; or a member on `IPrinterCatalog` listing every printer's jobs, which an application can build from this one, and which would ask every printer even to show one.

**D2. What a description holds.** Recommended: a new record, `PrintJobInfo`:

| Property | Type | From IPP | From the spooler |
|---|---|---|---|
| `JobId` | `string`, required | `job-id`, as `IPrintJob.Id` gives it | `JobId` |
| `PrinterId` | `string`, required | the printer's ID | the printer's ID |
| `Name` | `string?` | `job-name` | `pDocument` |
| `UserName` | `string?` | `job-originating-user-name` | `pUserName` |
| `SubmittedAt` | `DateTimeOffset?` | `date-time-at-creation` | `Submitted`, which is UTC |
| `Status` | `PrintJobStatus`, required | as `IPrintJob.GetStatusAsync` reads it | as `IPrintJob.GetStatusAsync` reads it |

- **`Status` is the same record a job's own status read gives,** mapped by the same code, so a listed job and a followed one never disagree, and a UI draws both the same way.
- **Name, user and time are nullable:** a print system or printer that hides them, or doesn't give them, leaves them `null`. `time-at-creation` alone, seconds since the printer started, isn't turned into a time, as that needs another request for `printer-up-time`.
- **Not now:** the job's size, document format, total pages and priority. Total pages and sheets are Tier 3 item 15, job accounting, which adds them to `PrintJobStatus` and so to this; priority comes with item 7.
- *Alternative:* flat properties copying `PrintJobStatus`'s, which would grow apart from it.

**D3. Whose jobs.** Recommended: every job the print system shows, everyone's, by default, with `PrintJobQuery.OnlyOwnJobs` to ask for the requesting user's alone.
- **Everyone's by default,** as "what's ahead of me?" needs the jobs ahead, whoever sent them, and as each print system's own queue window shows them.
- **Nothing beyond what the print system gives.** What CUPS or a printer hides is `null`, not guessed. On Windows a user sees what the spooler shows them, which for a local queue is every job's owner and document name.
- **`OnlyOwnJobs`:** IPP's `my-jobs`, with the requesting user name Latiprimere already sends (`CupsOptions` and `IppNetworkOptions.UserName`, else the signed-in user). On Windows, the jobs whose `pUserName` is the signed-in user's, compared without case, as the spooler has no such filter. The documentation says that for a network printer this is the name Latiprimere gives, not one the printer checked.
- **Acting on another user's job** is the print system's decision: `GetJobAsync` finds it, and cancelling it fails with a `PrintException` unless the user may, such as a CUPS or Windows administrator.
- *Alternatives:* only the user's own jobs, always, which can't show what's ahead; or a choice with no default, which every caller would have to make.

**D4. Finished jobs, and the order.** Recommended: unfinished jobs only, by default, with `PrintJobQuery.IncludeFinished` adding the finished jobs the print system still remembers.
- **Unfinished first, in the order they'll print,** as the print system gives them: Get-Jobs' `not-completed` order, and the spooler's `Position`. **Then the finished, newest first,** as `completed` gives them, and as the spooler lists the printed documents it keeps.
- **Finished jobs are whatever the print system remembers,** which the documentation says: CUPS's history, a printer's short one or none, and on Windows only on queues that keep printed documents.
- **IPP asks twice when both are wanted,** `not-completed` and then `completed`, as `which-jobs` takes one value. PWG 5100.7's `all` and the finer values aren't used: CUPS and the printers tested may not take them.
- *Alternative:* an enum for which jobs (`Unfinished`, `Finished`, `All`), which would need the rules for enums that may grow ([ADR 0044](0044-room-to-grow-after-1-0.md)); a record of query settings can grow without them.

**D5. How many.** Recommended: `PrintJobQuery.Limit`, 100 by default, from 1 to 1,000, with anything else refused with `ArgumentOutOfRangeException`.
- **Always bounded,** as memory is elsewhere ([ADR 0063](0063-audit-follow-ups.md)): a CUPS server keeps up to 500 finished jobs by default, and a print server's queue can hold thousands.
- **Unfinished jobs fill the limit first,** then finished ones, so a short limit still shows what's waiting.
- **IPP sends it as `limit`,** and Latiprimere stops reading past it too, for printers that ignore `limit`. The spooler is asked for that many with `EnumJobs`' own count.
- *Alternatives:* no limit, leaving it to the print system; or a page at a time, with `first-index`, which few printers take and a queue doesn't need.

**D6. A Windows queue that sends PDFs over IPP.** Recommended: with `WindowsOptions.PrintPdfOverIpp` on, the queue's jobs are the spooler's and its IPP printer's together, the IPP printer's with the prefixed IDs `GetJobAsync` already takes.
- **Otherwise the PDFs Latiprimere sent wouldn't be in the listing** of the queue they were sent to, though `GetJobAsync` finds them there.
- **Unfinished ones are put in the order they'll print:** the spooler's first, then the printer's, as the spooler's are still to be sent. Finished ones are merged newest first.
- **The printer's jobs include other computers'** and, briefly, a spooler job being sent to it, which then shows twice, once from each. The documentation says so.
- **A printer that can't be reached** leaves its jobs out, with a warning logged, rather than failing the spooler's, as the queue's own jobs are still worth showing. Supplies are read the same way ([ADR 0066](0066-supplies-and-alerts.md)).
- *Alternatives:* the spooler's jobs only, so the queue's PDFs are missing; or the printer's failure failing the whole listing.

**D7. The catalog's printers.** Recommended: `CatalogPrinter` checks the query (D5), then forwards it, and makes no `CatalogPrintJob`s, as it gives descriptions, not jobs.
- **A span, `latiprimere.printer.get_jobs`,** as for the other operations an application starts ([ADR 0065](0065-tracing-and-metrics.md)), with the number of jobs given as `latiprimere.job.count`. Never the jobs' names or users, which a trace mustn't record, as it doesn't record `PrintOptions.JobName` now.
- **No metric:** listing isn't submitting, and the job metrics count jobs this application printed.
- **`PrinterId` is the catalog printer's,** as a job's `PrinterId` already is, so a listed job and the printer it came from match.

**D8. When.** Recommended: built now, released in the next preview, and its public API reviewed in the same pull request, as ADR 0069's was, rather than in a separate review.

### Public API (additive)

- `IPrinter.GetJobsAsync(PrintJobQuery? query = null, CancellationToken cancellationToken = default)`, with a default implementation that throws `NotSupportedException`.
- `PrintJobInfo`, a sealed record: `JobId`, `PrinterId`, `Name`, `UserName`, `SubmittedAt`, `Status`.
- `PrintJobQuery`, a sealed record: `IncludeFinished` (`false`), `OnlyOwnJobs` (`false`), `Limit` (`100`), and `PrintJobQuery.Default`.

### What it touches

- **Abstractions:** the member, the two records, their documentation, and a message for the default's `NotSupportedException`.
- **IPP:** `IIppClient.GetJobsAsync` and its SharpIppNext adapter; Get-Jobs in `IppPrinter`, once or twice (D4), with the attributes D2 needs; `IppJobStatusMapper` reused for each job. CUPS queues are `IppPrinter`s, so CUPS gets it with no code of its own, but it is tested on its own (below).
- **Windows:** `IWinSpool.EnumJobs` at level 1, its `UnavailableWinSpool` refusal, and the merge of D6.
- **The catalog:** `CatalogPrinter.GetJobsAsync`, its check and its span.
- **Tests:**
  - **Abstractions:** the default throws; the query's limits.
  - **IPP, with the scripted printer:** the order; both lists asked for and limited; `my-jobs` sent; hidden values left `null`; a printer that ignores `limit`; a printer that refuses `completed`.
  - **CUPS, in CI:** a stopped queue (`cupsdisable`) keeps jobs pending, so they can be listed, in order, then cancelled; the history once they're cancelled.
  - **`ippeveprinter`, in CI:** its own jobs and its history.
  - **Windows:** `EnumJobs` mapped, and the merge with an IPP printer's jobs, through fakes; and by hand on a paused "Latiprimere Raw" queue.
  - **The catalog:** the check, the forwarding, and the span with its count and without names.
- **Samples:**
  - **The CLI:** a `jobs <printer>` command, with `--all` for finished jobs and `--mine`.
  - **The demo's Jobs page:** a printer's queue, listed with "Find a job"'s printer, each row openable as a found job is, and added to the coverage table's Jobs row ([ADR 0068](0068-demo-app.md)).
- **Docs:** the "Print options and jobs" guide gains a section on a printer's queue, after "Find a job again", with whose jobs it shows on each print system; the changelog; the regenerated API reference; plan.md.

## Consequences

- **An application can see what's waiting at a printer,** and act on jobs it never saved the IDs of, on every print system, with one request in most cases.
- **Holding and releasing jobs (item 7) has its way in:** find a job here, then act on it.
- **Other users' job names may be shown** where the print system shows them, as on a Windows queue. Latiprimere reveals nothing the print system doesn't, but an application that displays a queue should think about who sees its screen; the guide says so.
- **A Windows queue's listing can show one job twice,** briefly, with `PrintPdfOverIpp` on (D6).
- **An `IPrinter` class of an application's own** gets a member that throws until it implements it, which ADR 0044 allows.

## What building found (2026-12-07)

Built the same day, as decided. What the code and the test queues on hand showed:

- **`PrintJobQuery` checks its own limit,** in `Limit`'s setter, so a query out of range can't be made and no print system or catalog checks it again.
- **IPP's `limit` doesn't give the newest finished jobs.** Printers and CUPS give finished jobs in their own order, which RFC 8011 doesn't fix, so a limit applied by the printer can drop the newest. Latiprimere reads up to 1,000 finished jobs, sorts them newest first by `date-time-at-completed`, then `time-at-completed`, then job ID, and takes what the query's limit leaves after the unfinished ones. Unfinished jobs are read with the query's limit, as a printer gives them in print order.
- **Some printers ignore `limit`,** so the list is cut to it after reading too: the unfinished jobs as the printer gives them, the finished ones only once they are sorted newest first, so a printer that ignores `limit` and lists oldest first doesn't lose its newest.
- **A printer that refuses `my-jobs`** (`client-error-attributes-or-values-not-supported`) is asked again without it, for up to 1,000 jobs, and the jobs are kept whose `job-originating-user-name` is the requesting user name, ignoring case. The finished jobs are then asked for without it, rather than refused again.
- **A job can finish between the two requests,** and so be in both answers. It is listed once, as unfinished, as it was when first asked about.
- **A printer that refuses `which-jobs=completed`** is taken to keep no finished jobs, so `IncludeFinished` lists the unfinished ones without an error. A printer that refuses Get-Jobs itself gives `NotSupportedException`.
- **SharpIppNext's Get-Jobs response** has no `printer-state-message` fallback for a job's message, as Get-Job-Attributes's hadn't; the adapter applies the same fallback to each job from the raw attributes.
- **Windows finished jobs come from two places** with `PrintPdfOverIpp` on: the spooler's kept jobs and the IPP printer's history. Both are put together and ordered by `SubmittedAt`, newest first, as their completion times can't be compared: the spooler gives none.
- **`JOB_INFO_1`'s `Submitted` is in UTC,** and one that can't be a date, such as all zeros, becomes `null`.
- **On the local Windows test queues,** the paused queue listed a held job with its name and owner, and the retained queue listed printed jobs as finished, through the library, the CLI sample's new `jobs` command and the demo. CUPS and the IPP Everywhere printer are tried by the integration tests in CI only, as the containers can't run here.
- **The API reference generator writes LF,** so on a Windows checkout every page shows as changed after regenerating, though only the pages with new members differ. Rewriting them with CRLF clears it.
