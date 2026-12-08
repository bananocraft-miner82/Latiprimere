# 0073: A print system for printers on port 9100 (AppSocket)

- Status: Accepted
- Date: 2026-12-08

## Context

Many label and receipt printers are reached over the network only through a raw TCP connection, usually on port 9100. The connection has no protocol: the client connects, sends the printer's own language (ZPL, ESC/POS, PCL, PostScript), and closes. This is called AppSocket, or JetDirect after HP's print servers. Latiprimere can reach such a printer only through a print system that already knows it: a Windows queue on a Standard TCP/IP port in RAW mode, or a CUPS queue with a `socket://` device URI. A server or container with neither, such as a Linux container in a warehouse, can't print to it.

The capability review of 2026-11-23 listed this as a gap ([plan.md](../plan.md), "Raw connections without IPP"). It is to be built now, not held for 1.0 (owner, 2026-12-01). The ZPL and ESC/POS builders ([ADR 0072](0072-zpl-and-esc-pos-builders.md)) make raw content easy to produce, and the printers they target are the ones most often reached this way. Owner, 2026-12-08: "Draft the ADR".

What the protocol gives, and doesn't:
- **No job status, no queue and no way to cancel.** Once the bytes are sent, the client knows only that the TCP stack accepted them. Whether the printer printed is unknown.
- **No capabilities.** Nothing on the connection says what the printer is or what it takes.
- **One connection at a time, on many printers.** A second client is refused, or accepted and not read until the first closes. Multi-port print servers use 9100, 9101 and 9102 for their ports.
- **Some printers talk back.** An ESC/POS printer may send status bytes unasked (automatic status back), and Zebra printers answer status commands such as `~HS` on the same connection. A client that doesn't read can fill the printer's send buffer. That doesn't block the printer on any model known, but reading keeps the connection clean.
- **Closing matters.** A client that resets the connection, rather than closing it, can lose bytes the printer hasn't read yet. CUPS's `socket` backend shuts down sending, then waits for the printer to close or for a timeout before closing itself.
- **Discovery:** printers that offer port 9100 may announce `_pdl-datastream._tcp` over mDNS. Most that do also announce `_ipp._tcp`, which direct IPP already lists, and many label and receipt printers announce nothing.

What exists:
- **Direct IPP** ([ADR 0010](0010-direct-ipp-adapter-design.md)) has printers configured by URI (`IppNetworkOptions.PrinterUris`), identifiers that are the URI with a prefix, `AllowAnyPrinterUri` against server-side request forgery, a 10-second connect timeout and Happy Eyeballs connections (`HappyEyeballsConnector`, internal to `Latiprimere.Ipp`). It resends jobs a busy printer turns away, for up to 2 minutes ([ADR 0017](0017-retry-busy-ipp-printers.md)).
- **The catalog** ([ADR 0055](0055-catalog-printers.md)) refuses options a printer doesn't list in `AppliedOptions`, and records spans for every operation ([ADR 0065](0065-tracing-and-metrics.md)).
- **The health check** (`Latiprimere.HealthChecks`) reports a printer as healthy only when `GetStatusAsync` gives `Idle` or `Processing`.
- **`Latiprimere.Documents.Commands`** shares the PNG decoder's source with `Latiprimere.Ipp` by compiling the same files, rather than referencing the package ([ADR 0072](0072-zpl-and-esc-pos-builders.md), "What building found").

## Decision

Owner, 2026-12-08: "Accept ADR 0073": D1 to D11 as recommended.

**D1. A new package, `Latiprimere.AppSocket`.** Recommended: a print system of its own, `AppSocketPrintSystem`, named "AppSocket", in a new package that references only `Latiprimere.Abstractions` and the logging and dependency injection abstractions.
- **Its own package,** as plan.md set out: an application that doesn't need it carries nothing, and it adds no dependency to the others.
- **Not a reference to `Latiprimere.Ipp`,** which would bring SharpIppNext and Tmds.MDns for nothing. The connection pieces it needs, `HappyEyeballsConnector`, `TcpSocketConnector`, `DnsHostResolver` and their interfaces, are compiled into it from `Latiprimere.Ipp`'s source, as ADR 0072 did for the PNG decoder.
- **The name "AppSocket",** the protocol's neutral name and the one CUPS and IPP's printer attributes use (`socket`), not "JetDirect", which is HP's mark. The guides mention that some makers call it JetDirect or raw port 9100, so it can be found.
- **Registered like the others:** `AddLatiprimereAppSocket(options => …)` and `AppSocketPrintSystemFactory.Create(options, loggerFactory)`. The catalog lists its printers beside the rest.
- **`IsSupported` is true wherever .NET has sockets,** which is every platform Latiprimere targets.
- *Alternatives:* in `Latiprimere.Ipp`, as another print system there, which ties a raw-only package to IPP's dependencies; or named `Latiprimere.Raw` or `Latiprimere.Socket`, which say less about what it is.

**D2. Printers configured by address.** Recommended: `AppSocketOptions.Printers`, a list of `AppSocketPrinterSettings`, each a printer the application knows:

```csharp
services.AddLatiprimereAppSocket(options =>
{
	options.Printers.Add(new AppSocketPrinterSettings
	{
		Address = new Uri("socket://192.168.1.30"),     // port 9100 unless given
		Name    = "Dock 3 labels",
		Location = "Warehouse, dock 3",
		MakeAndModel = "Zebra ZD421"
	});
});
```

- **The address is a `socket://host[:port]` URI,** as CUPS writes it, with port 9100 when none is given. Anything else in it, a path, a query or credentials, is refused when the settings are checked.
- **The printer's identifier is the address itself,** with the port written out, such as `socket://192.168.1.30:9100`. It starts with `socket:`, so it can't clash with `cups:`, `ipp:` or `windows:`, and it reads as what it is.
- **`Name` is shown to people;** without one, it is the host and port. `Location` and `MakeAndModel` fill `PrinterInfo`, as nothing else can.
- **Looking up an address that isn't configured finds nothing,** without connecting, unless `AllowAnyPrinterAddress` is on. Sending raw bytes to any host and port an identifier names is worse than IPP's case: the bytes reach whatever listens there. The option's documentation says so, as `AllowAnyPrinterUri`'s does.
- **No default printer:** `FindDefaultPrinterAsync` gives `null`, unless `AppSocketOptions.DefaultPrinterAddress` names one of the configured printers.
- **No discovery now.** `_pdl-datastream._tcp` would mostly list again printers that direct IPP already lists, and miss the label and receipt printers this is for. It can be added later behind an option, off by default, using direct IPP's address rules ([ADR 0058](0058-hardening-after-security-review.md)).
- *Alternatives:* a list of URIs alone, as `IppNetworkOptions.PrinterUris`, which leaves the printer with no name a person would know; or host and port as separate properties, which can't be written in one configuration value.

**D3. Raw content only.** Recommended: the printer takes `PrintContent.FromRaw` and nothing else. PDFs, images and text are refused with `NotSupportedException`, saying the printer takes only its own language.
- **Latiprimere can't know the printer's language,** so it can't turn a PDF into ZPL or PCL. A PDF to a label printer is for its Windows driver or CUPS, or for the Documents companion's stage 3, which renders documents as ZPL or ESC/POS.
- **Text isn't sent as bytes either,** though a receipt printer would print it, as `FromText` promises a laid-out page in Courier ([ADR 0048](0048-printing-plain-text.md)) and the bytes would depend on the printer's code page. The guide shows `EscPosReceipt` instead.
- **`PrinterCapabilities.DocumentFormats` lists `application/octet-stream` alone,** and the rest of the capabilities are empty, as the protocol says nothing about the printer.

**D4. Which options it applies.** Recommended: `AppliedOptions` is `JobName` alone. The catalog refuses a job that sets any other option.
- **`JobName` is used in the job's description, logs and traces,** as there is nowhere to send it.
- **`Copies` is refused, not done by sending the data again.** Resending a raw stream needs it buffered or seekable, and a label printer's own count is better: `ZplLabel.ToPrintContent(copies: n)` writes `^PQ`. The refusal's message says so.
- **`VendorOptions` are refused:** there is nothing to send them to.
- *Alternative:* `Copies` done by sending the stream n times on one connection, buffering it when it can't seek.

**D5. Sending a job.** Recommended: `SubmitAsync` connects, sends the whole stream, and closes cleanly, before it returns.
- **Connecting:** Happy Eyeballs over IPv4 and IPv6, with `AppSocketOptions.ConnectTimeout`, 10 seconds by default, as for IPP.
- **One connection to a printer at a time, within the print system:** a second job to the same printer waits for the first to finish, as `Pending`. Many printers allow only one connection, and two interleaved jobs would print as garbage on any printer.
- **A refused connection is tried again,** every second for up to `AppSocketOptions.BusyRetryDuration`, 2 minutes by default, as a printer serving another computer refuses the second. A connection reset while the first 64 KiB of the job is sent is tried again the same way, as a busy printer may take the connection and reset it at once; the first 64 KiB is read before connecting so it can be sent again. Once more than that is sent, nothing is resent, as that could print twice. (As built: the first proposal retried a reset only before any byte was sent, which can't be told apart; see "What building found".)
- **A stall fails the job:** no progress writing for `AppSocketOptions.UploadStallTimeout`, 5 minutes by default, as for IPP, as a printer out of paper may stop reading until someone sees to it; `Timeout.InfiniteTimeSpan` waits as long as it takes. The error says how many bytes were sent. (As built: first proposed as `StallTimeout`, 30 seconds.)
- **Closing:** after the last byte, the connection's sending side is shut down, and anything the printer sends is read and discarded until it closes the connection or `AppSocketOptions.CloseTimeout` passes, 10 seconds by default. Either ends the job well, as many printers never close. A reset in that time fails the job, as bytes may be lost. This is CUPS's `socket` backend's behaviour.
- **Cancelling `SubmitAsync`'s token** while sending aborts the connection. The printer may already have printed part of the job; the documentation says so.
- **Errors are `PrintException`s,** with the codes the other print systems use for an unreachable printer, a refusal and a timeout.
- *Alternatives:* returning once the job is queued, sending in the background, which needs the stream copied as the caller may dispose it, and can't report a failure to the caller; or closing straight after the last byte, which loses data on some printers.

**D6. Jobs, and what their status says.** Recommended: an `AppSocketPrintJob` for each job, `Completed` once its bytes are sent and the connection closed, with a message saying the printer reports nothing further.
- **`Completed`, not `Unknown`:** from Latiprimere's side the job is finished, and code that waits for a final state, such as `WatchStatusAsync`, ends. `StateMessage` says "Sent to the printer. AppSocket printers don't report whether a job printed.", and the guide says the same.
- **Job identifiers** are a number counted within the print system, as `1`, `2`, and so on.
- **The print system remembers its last 100 jobs for each printer, in memory,** so `GetJobAsync` finds them and `GetJobsAsync` lists them: unfinished, those waiting for the connection or sending, in the order they'll be sent; finished, with `IncludeFinished`, newest first. Jobs from other processes and computers can't be seen, which the documentation says.
- **`CancelAsync`** stops a job that is waiting (it is never sent, and its `SubmitAsync` throws `OperationCanceledException`) or sending (the connection is aborted, as in D5), and gives `false` for a finished job.
- *Alternatives:* no memory of jobs, so `GetJobAsync` gives `null` and `GetJobsAsync` throws `NotSupportedException`, which leaves the demo's Jobs page and a queue's waiting jobs unseen; or a job whose status stays `Unknown`.

**D7. The printer's status.** Recommended: `GetStatusAsync` opens a connection and closes it without sending anything, by default.
- **Answered:** `Idle`, or `Processing` while this print system is sending to it. **No answer, or refused:** `Unknown`, with why as the message. A refusal is shown as such, as it can mean a printer busy with another computer rather than one that is off.
- **So the health check works,** as it needs `Idle` or `Processing`, and `WatchStatusAsync`'s polling shows a printer going off and coming back.
- **`AppSocketOptions.CheckConnectionForStatus`,** on by default, turns it off for a printer that reacts badly to empty connections; status is then always `Unknown`. None is known, but the protocol doesn't promise.
- **Listing printers doesn't connect:** their state is `Unknown`, so a list of many printers is quick.
- **Not now: asking the printer in its language,** such as ZPL's `~HS` for paper out and head open, or ESC/POS's `DLE EOT` for the cover and paper sensors. That needs the printer's language in its settings, and is a later ADR, perhaps with the label printer settings (plan.md item 14).
- *Alternative:* never connecting, so status is always `Unknown` and the health check always degraded.

**D8. Tracing, logging and Native AOT.** Recommended: the catalog's existing spans and metrics cover it, as they do every print system. The package logs connections, retries and closes at the levels the IPP package uses. It uses no reflection, so it is added to the Native AOT check.

**D9. Tests.** Recommended: a scripted socket printer, a TCP listener that records what it receives, in `Latiprimere.Testing`, used by the package's tests and the end-to-end harness as the scripted IPP printer is.
- **It can:** record the bytes; refuse a second connection; stop reading for a while; reset the connection; close at once or never; send status bytes unasked.
- **Unit and integration tests** cover D2 to D7 against it, on all three CI runners, as it needs nothing installed.
- **End-to-end scenarios:** a built label and a built receipt sent and compared byte for byte; a printer that refuses then accepts; two jobs to one printer sent one after another.
- **On paper** when a Zebra and a receipt printer on the network are on hand, with the builders' own check.

**D10. Docs and samples.**
- **Docs:** a "Printers on port 9100" page in the guides, with when to use it rather than a Windows or CUPS queue, what its status means, and the security note for `AllowAnyPrinterAddress`; the labels and receipts guide's examples sent through it; the installation page; the package readme; the API reference; the changelog; plan.md.
- **Samples:** the CLI sample's `--socket <address>` option to add a printer; the Examples sample's label and receipt sent to one; the demo app's Settings page, where AppSocket printers can be added by address, and its coverage table ([ADR 0068](0068-demo-app.md)).

**D11. When.** Recommended: built now, on a branch the owner creates, and released with the core in the next preview. Its public API is reviewed in its pull request, as ADR 0070's and ADR 0072's were.

### Public API (additive, new package)

As built; "What building found" says where it differs from what was first proposed.

- `AppSocketPrintSystemFactory.Create(AppSocketOptions? options = null, ILoggerFactory? loggerFactory = null)`, one method.
- `LatiprimereAppSocketServiceCollectionExtensions.AddLatiprimereAppSocket(this IServiceCollection, Action<AppSocketOptions>? configure = null)`.
- `AppSocketOptions`, a sealed class: `Printers`, `DefaultPrinterAddress`, `AllowAnyPrinterAddress`, `ConnectTimeout`, `BusyRetryDuration`, `UploadStallTimeout`, `CloseTimeout`, `CheckConnectionForStatus`; `DefaultPort` (9100) as a constant; and `DefaultConnectTimeout` (10 seconds), `DefaultBusyRetryDuration` (2 minutes), `DefaultUploadStallTimeout` (5 minutes) and `DefaultCloseTimeout` (10 seconds) as static fields, as `IppNetworkOptions` has its defaults.
- `AppSocketPrinterSettings`, a sealed record: `Address` (required), `Name`, `Location`, `MakeAndModel`.

The print system, printers and jobs are internal, reached through `IPrintSystem`, `IPrinter` and `IPrintJob`, as the other adapters' are.

### What it touches

- **New:** `src/Latiprimere.AppSocket`, its PublicAPI files, its tests, and the scripted socket printer.
- **`Latiprimere.Ipp`:** nothing, beyond its connection files being compiled into the new package too.
- **The solution and build:** the solution, the packaged-mode versions, CONTRIBUTING.md's package list, the Native AOT check.
- **Samples, docs and the demo,** as D10.

## Consequences

- **A label or receipt printer on the network can be printed to from anywhere .NET runs,** with no queue set up on the machine, and the builders' output sent straight to it.
- **Latiprimere says less about these jobs than about any other:** `Completed` means sent. The guide is clear that a Windows or CUPS queue, where there is one, reports more.
- **A status check opens a connection,** which a printer serving one client at a time may briefly refuse to another; the option turns it off.
- **Jobs are remembered only in memory,** for the print system's life.
- **The connection code is compiled into two packages,** so a fix to it reaches both, as for the PNG decoder.

## What building found (2026-12-08)

Built the same day, on `feature/app-socket`, as decided. What the code showed:

- **The options take the IPP package's names and defaults:** `BusyRetryDuration` and `UploadStallTimeout`, not `BusyRetryTimeout` and `StallTimeout`, with the stall at 5 minutes, as `IppNetworkOptions` has them, so the two read alike and a setting means the same in both: `UploadStallTimeout` takes `Timeout.InfiniteTimeSpan` for no limit, as IPP's does.
- **The factory has one `Create(options = null, loggerFactory = null)`,** not two overloads: a new package has no shipped `Create(options)` to keep, which is all IPP's second overload is for.
- **A printer that can't be reached throws `PrintException` from `GetStatusAsync`,** rather than giving `Unknown` (D7). That is what IPP and CUPS printers do, and what D7 wanted follows from it: the default `WatchStatusAsync` reports a read that fails as `Unknown` with why, and goes on; and the health check reports the printer unhealthy, which suits a printer that can't be reached. **A refusal is `Unknown`, as D7 decided,** with a message saying the printer may be busy with another computer's job, so the health check says degraded, not unhealthy, for a printer that is only busy. With `CheckConnectionForStatus` off, the status is `Unknown`, or `Processing` while a job is sent.
- **The status check waits its turn like a job.** It takes the connection a job would, so it is made only while no job of this print system holds it, and is `Processing` otherwise; a job submitted during a check waits for it to finish. Before the review, a job that started during a check could be refused by a printer that takes one connection at a time, and with `BusyRetryDuration` at zero, fail.
- **A printer looked up by an address not configured** is kept, so its jobs can be listed, but at most 256 of them, the idle ones dropped first, so `AllowAnyPrinterAddress` can't be used to fill memory.
- **A refused connection is retried, and so is one reset while the first 64 KiB is sent, never once more has gone.** A printer that took part of that first part before resetting gets it again, so the guide doesn't promise a job is never printed twice. With a small job, a printer that accepts and at once resets can't be told from one that took the data and closed, as the first write succeeds into the socket's buffer: it fails as "reset after sending", not retried. So the busy-printer tests use a true refusal, a port with nothing listening that a printer then starts on, and the fake has no "reset the first connections".
- **The first chunk is read before connecting,** so it can be sent again on a retry, and the stream needn't be seekable: a busy printer refuses before any data goes. The labels guide says so.
- **Whether a cancelled job's connection ends in a reset or a close depends on the platform,** so the tests check the job is cancelled and the printer stops receiving, not how the connection ended.
- **The scripted printer can't tell a half-closed connection from a closed one** when told never to close, so it sends a zero byte every 50 ms until sending fails. It records each connection's bytes, pauses reading, sends a greeting unasked, and closes, resets or never closes; it serves one connection at a time, the others waiting in the listen queue, as a printer's do.
- **The CLI sample takes printers from `LATIPRIMERE_SOCKET_PRINTERS`,** comma-separated addresses, rather than a `--socket` option (D10), as it takes IPP printers from `LATIPRIMERE_IPP_PRINTERS`: the print systems are registered before the command is read.
- **The Examples sample's `socket-label`** configures a label and a receipt printer and sends a ZPL label, checking the printer first; the receipt is the labels guide's, sent the same way. An end-to-end scenario runs it against two scripted printers.
- **The demo's Settings page** has a section for AppSocket, with every option and the printers as address and name, and a check box to turn it off; an address that isn't `socket://` is refused beside its row, and one the library refuses, such as one with a path, at the top of the section. ADR 0068's coverage table has the row.
- **Tests:** 154 in `Latiprimere.AppSocket.Tests`, 77 on each of .NET 10 and 11; four end-to-end scenarios, `appsocket.*` and `samples.examples.printers-on-port-9100`, all passing on Windows; the demo's tests, 339. Not yet tried on a Zebra or receipt printer, as D9 allows.
