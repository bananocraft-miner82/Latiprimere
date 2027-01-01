# 0094: Cloud printing

- Status: Accepted (owner, 2026-12-28: "Accept, no tenant yet"). CP-8 waits for a tenant
- Date: 2026-12-28

## Context

[plan.md](../plan.md)'s item 19: printing through the cloud, "so a service in the cloud prints to an office's printer without a VPN". Owner, 2026-12-28: "let's look at cloud printing next. Put together a plan for implementing this feature, making any suggestions you deem appropriate."

[ADR 0091](0091-scanning-fax-and-cloud-printing.md) proposed an outline (C1 to C4) and asked for the part with a server to have an ADR of its own, starting with its threats. This is that ADR, and it replaces ADR 0091's cloud section.

**There are two needs, and no one feature meets both:**

| Need | Met by |
|---|---|
| A web application or service, with nobody signed in, prints to a printer in an office | An office connector (D2 to D7) |
| A person signed in to Microsoft 365 prints to their organisation's printers | Microsoft Universal Print (D8) |

**What the research found (2026-12-28):**
- **The office can call out, so nothing in it is opened to the internet.** [PWG 5100.18-2025](https://ftp.pwg.org/pub/pwg/candidates/cs-ippinfra11-20250502-5100.18.pdf) standardises this. A *proxy* in the office connects to a printer in the cloud, the *infrastructure printer*. It says what the office's printer can do, waits to be told of a job, fetches it, prints it and reports back.
- **There is nothing ready to connect to.** The only implementation found is the PWG's own sample, [ippsample](https://github.com/istopwg/ippsample) (Apache 2.0, last released April 2026), "not intended for use or supported as a production solution". Whether CUPS can take either part wasn't settled. So we would build both halves, and can test each against the sample's other half.
- **SharpIppNext covers most of the protocol, not all.** 5.0.3 has the proxy's operations and a server that reads requests and writes answers. It lacks the attributes for waiting on notifications (`notify-wait`, `notify-subscription-ids`) and those for OAuth, so ADR 0091 was wrong that nothing needs writing by hand. None of it has been tried yet.
- **Universal Print still can't be used by a service on its own.** Creating a job, starting it and listing shares each need a signed-in user; for an application Microsoft says "Not supported" ([create](https://learn.microsoft.com/en-us/graph/api/printershare-post-jobs?view=graph-rest-1.0), [start](https://learn.microsoft.com/en-us/graph/api/printjob-start?view=graph-rest-1.0), [list](https://learn.microsoft.com/en-us/graph/api/print-list-shares?view=graph-rest-1.0)).
- **Universal Print counts jobs.** Microsoft 365 E3, E5 and Business Premium add 100 jobs a month each to the organisation's pool, and other licences 5 ([licences](https://learn.microsoft.com/en-us/universal-print/get-access-to-universal-print)).
- **Trying it needs more than an account.** Microsoft's free developer subscription is now for Visual Studio subscribers, partners and some support customers ([FAQ](https://learn.microsoft.com/en-us/office/developer-program/microsoft-365-developer-program-faq)). A printer without Universal Print built in needs the connector, for which Microsoft names Windows Pro, Enterprise or Server ([connector](https://learn.microsoft.com/en-us/universal-print/fundamentals/universal-print-connector-installation)). The owner's PC has Windows Home.
- **OAuth for IPP** ([PWG 5100.23-2025](https://ftp.pwg.org/pub/pwg/candidates/cs-ippoauth10-20251017-5100.23.pdf)) sends a bearer token over TLS, only to servers on an allow list, and doesn't allow self-signed certificates.

## Decision

Accepted 2026-12-28, every decision as recommended (owner: "Accept, no tenant yet").

### D1. Access tokens for network printers

`IppNetworkOptions.AccessTokenProvider`: a callback the application implements to give a token for a printer. It lets Latiprimere print to `ipps://` printers and print servers that ask for OAuth, and the office connector signs in the same way.
- **Sent only over TLS, only to printers in `PrinterUris`,** never to one found by searching, and never logged.
- **Asked for again once if a printer answers 401,** before any document is sent.
- **Latiprimere signs nobody in and keeps no tokens.** The application does, with a library such as MSAL.

### D2. Two packages, one for each end

- **`Latiprimere.CloudPrinting.Server`** goes in the customer's own ASP.NET Core application. It holds jobs until an office fetches them.
- **`Latiprimere.CloudPrinting.Proxy`** runs in the office, in a Windows service, a container or any .NET host. It connects out over HTTPS and prints through `IPrinterCatalog`. So it reaches **every printer Latiprimere does:** Windows queues, CUPS, network, label and receipt printers.

Applications that don't use them carry none of it.

### D3. In the application, an office's printer is an ordinary printer

The server package adds a print system, `cloud:`, to the catalog. `catalog.GetPrinterAsync("cloud:amsterdam/labels")` gives an `IPrinter` whose capabilities, status, `SubmitAsync`, job status and cancelling work as for any other, so existing code prints to an office by changing the printer's ID.

A printer whose office isn't connected is shown as offline, and still takes jobs. They wait up to 24 hours by default, then expire, as in the outbox ([ADR 0088](0088-durable-outbox.md)).

### D4. The standard's protocol, not one of our own

A private protocol over SignalR or WebSockets would be less work. The standard is recommended because either half can be tested against software we didn't write, either works with other makers', and any IPP client can later print to the server (CP-6).

Each printer in an office is one printer in the cloud. Sharing jobs out over several printers is left out.

### D5. A job is never silently lost or printed twice

- **On disk before it is accepted,** at both ends. The proxy uses `Latiprimere.Outbox`, so an office printer that is off is retried, in order.
- **After a crash part way through printing, the job is `Unknown` and isn't printed again,** as in the outbox.
- **The document stays in the cloud until the job finishes,** then is deleted.
- **Jobs with a PIN or a document password are refused at first,** as the outbox refuses them.

### D6. Storage

An interface, with a store in files for an application on one server. An application on several servers implements the interface over its own database or blob storage. A store for a particular cloud isn't included: it would bring that cloud's SDK.

### D7. Security: the threats, and what answers each

| Threat | Answer |
|---|---|
| Someone poses as an office to collect its documents | Each office has a credential of its own, issued and revoked by the application. The endpoints refuse to start without an authorisation policy |
| One customer's office reaches another's jobs | Every read and write is scoped to the signed-in office. Another office's job answers "not found", and tests cover every operation |
| Someone poses as the cloud to print in an office | The proxy connects over HTTPS only and checks the certificate, with pinning for a private one |
| A taken-over cloud attacks the office | It can only print to the printers that office chose to share. It can't name an address, a file path or an output file, and documents by link are refused. Raw documents, which can hold any command to a printer, are taken only for printers the office names (added in CP-5) |
| A program that may print reaches more than its own (added in CP-6) | Off unless the application maps it. Each program has a credential of its own and a list of the printers it can use; any other printer, and another program's job, answers "not found". It has limits of its own on jobs and uploads |
| Documents read from the server's disk | Encrypted at rest, as the standard requires, with keys from ASP.NET Core Data Protection |
| Hostile or huge requests | Limits on size and on the number of printers, jobs, waits and documents at once, for each office |
| Documents or credentials in logs | Neither is logged, nor are document names by default |

- **Personal data:** the customer runs both ends, so documents never pass through anything of ours (Q2).
- **The Cyber Resilience Act:** both packages join the product already covered ([cyber-resilience-act.md](../cyber-resilience-act.md)). They are its most exposed part, so CP-5 is a security review of its own.

### D8. Universal Print, once there is a tenant

`Latiprimere.UniversalPrint`: a print system over Microsoft's Graph API, for signed-in users only, taking the token from the application as in D1. `HttpClient` and generated JSON rather than Microsoft's SDK, to stay small and safe for Native AOT. One PDF per job; a printer share that doesn't take PDF is refused with a message saying so.

It isn't started without a tenant to test against (Q4), as the tests would only check our reading of the documentation.

### Left out

- **A cloud service run by us.** See Q2.
- **Other companies' services,** such as PrintNode, HP's and Epson's, each with its own API and terms.
- **Scanning through the cloud.** The connector could carry it later.

### Work packages

Each is shown to the owner before the next starts. Sizes are relative: S, M or L.

| | What | Size |
|---|---|---|
| **CP-1** | Access tokens for network printers (D1). Useful on its own | S |
| **CP-2** | A trial, thrown away afterwards: SharpIppNext's server inside ASP.NET Core, a large document streamed through it, waiting for jobs through a reverse proxy, Native AOT, and both of ippsample's halves in containers | M |
| **CP-3** | The server: storage, offices' sign-in, the proxy's operations and the `cloud:` print system | L |
| **CP-4** | The proxy: sharing printers, fetching, printing through the outbox, reporting back, cancelling | L |
| **CP-5** | Failures and attacks: either end stopped at every step, lost connections, two offices kept apart, and D7's table tested line by line | M |
| **CP-6** | The standard's client side, so any IPP client can print to the server, and a print service can be separate from the web application | M |
| **CP-7** | A sample web application and office service, the harness, guides, the API review, and a trial across the internet to the owner's HP and Canon | M |
| **CP-8** | Universal Print (D8), when there is a tenant | L |

**If CP-2 shows SharpIppNext's server isn't fit for this,** the choice between fixing it, writing the few operations ourselves and a private protocol comes back to the owner before CP-3.

## What building found (CP-1)

- **The callback is given a request, not only the printer's URI.** It also says whether the printer refused the last token, so a cache knows to fetch a new one.
- **A refused request is sent once more with a new token, unless it had a document,** whose stream has been read by then. Asking the printer to check a job, which is on by default, comes before the document and so replaces an expired token first. With it off, that job fails with nothing printed, and the next gets a new token.
- **The allow list is `PrinterUris`,** by host and port. A printer only found on the network gets no token, even one that asks. One with an entry in `PrinterCredentials` or `PrinterKerberos` gets that instead. When the callback gives `null`, what is shared by every printer is sent, if anything is.
- **Self-signed certificates:** the OAuth standard for IPP doesn't allow them. A certificate the application pinned by its fingerprint is accepted here, as it trusted that one explicitly; any other self-signed certificate ends the connection before the token is sent.
- **A printer that asks only for a token is told apart** by its `WWW-Authenticate` header or its `uri-authentication-supported`, so the error names the option rather than asking for a password.
- **Tokens appear in no log or message.** One with characters a bearer token can't have is refused without being shown, so it can't add to a request's headers.
- **Not for CUPS servers or Windows queues,** and tried only on the scripted printer: we have no real printer that asks for OAuth.

## What the trial found (CP-2)

**SharpIppNext's server is fit for this, so D4 stands.** A throwaway server in ASP.NET Core and a throwaway proxy, both on SharpIppNext 5.0.3, passed jobs to each other and to both halves of ippsample (v2026.04). The trial's code isn't kept.

| Tried | Result |
|---|---|
| ippsample's proxy against our server | Signed in with a password, registered its printer, was told of a job, fetched it and printed all of it |
| Our proxy against ippsample's server | The same, for two jobs, told of each as it arrived |
| A 600 MB document, in and out | The server's memory peaked at 62 MB, and the proxy's at 45 MB |
| 1,000 offices waiting at once | 87 MB in all |
| Through nginx | Waits, a 300 MB document and clients that vanish all work, within the limits below |
| Malformed and oversized requests | Refused with HTTP 400, at little cost |
| Native AOT, on Windows | No warnings; both ends worked, with ippsample too |

**What CP-3 and CP-4 have to do because of it:**

- **Read and write SharpIppNext's raw messages, not its typed ones.** The raw ones carry the attributes it doesn't model. Its typed checks also refuse two valid requests: `Get-Notifications` without `notify-pull-method`, and a printer described with `media-col-default` as `no-value`.
- **Turn `ReadDocumentStream` off** and copy the document from the request's body. Otherwise each document is read into memory first, and refused over 128 MB. `Fetch-Document` sends its document after the message, straight from the file.
- **Blank the names inside collections before writing back what was read.** SharpIppNext fills them in when it reads and writes them out as they are, which isn't valid IPP, and ippsample's `ipptool` couldn't read it. A printer's paper sizes are collections, so every office's printer would be affected. With them blanked, all 37 values passed on from ippsample's printer came back exactly.
- **Answer a wait before any reverse proxy gives up.** 30 seconds by default, as ippsample does, and an option. nginx gives up after 60 seconds. The proxy treats HTTP 504 as nothing new, and asks again.
- **Slow down repeated failed sign-ins.** ippsample's proxy, given the wrong name, tried again dozens of times a second for as long as it ran.
- **Limit attributes to less than SharpIppNext's 10 MB** for each request. 1 MB was plenty here.
- **Testing against ippsample:** its proxy signs in to fetch jobs with the name of the Linux user it runs as, not the one given with `-u`, so the test container runs it as a user of the right name.

**For CP-6:** nginx refuses uploads over 1 MB by default, and the trial's client still hadn't reported it after 25 seconds. Until CP-6, documents reach the server inside the application, so nothing before that is affected.

**Not tried yet:** TLS, the internet, Native AOT on Linux, and either end stopping part way (CP-5).

## What building found (CP-3)

`Latiprimere.CloudPrinting.Server` is built, and ippsample's proxy prints from it. The package isn't published until its API review (CP-7).

- **An application needs three calls:** `AddLatiprimereCloudPrintServer`, `AddLatiprimereOfficeSignIn` with a class that looks up each office's secret, and `MapLatiprimereCloudPrinting`. Without the sign-in or a policy of the application's own, the last one refuses to start.
- **Offices sign in with HTTP Basic over HTTPS,** which any IPP proxy can do. The application stores only a hash of each secret. A wrong one is answered after 3 seconds, and at most 100 wait at once, so a proxy that keeps retrying is slowed down (CP-2).
- **The `cloud:` print system is `Latiprimere.Ipp`'s own printer,** asking the server inside the same process. Settings, capabilities and errors are therefore those of any IPP printer.
- **An office that stops sharing a printer keeps its jobs.** ippsample's proxy says it no longer shares its printer each time it stops, so treating that as removal would lose jobs on every restart. The application removes printers and offices itself, with `CloudPrintServer`.
- **An office is told a job is cancelled as soon as the application asks,** as ippsample's proxy only stops printing then. The application sees the job as stopping until the office confirms.
- **A job the office loses:** if it hadn't collected the document, the job waits again. If it had, the job is `Unknown` and isn't printed again.
- **No subscriptions are stored.** Every office has the same one, and events are worked out from the jobs, so nothing is missed over a restart.
- **One printer described with nonsense made the whole list fail,** in testing. It is now listed without details, and logged.

| Limit, all options | Default |
|---|---|
| An uncollected job expires after | 24 hours |
| A finished job is forgotten after | 7 days |
| A printer is shown as stopped when its office hasn't been heard of for | 2 minutes |
| Longest wait for a job | 30 seconds |
| Largest document | 512 MB |
| Unfinished jobs, printers and waits for each office | 1,000, 100 and 200 |

**For the application's developer to know, and CP-7's guide to say:**

- **Data Protection's keys have to be kept,** and shared between servers. Without them, waiting jobs can't be read.
- **Behind a reverse proxy, ASP.NET Core's forwarded headers have to be on,** or requests are refused as unencrypted.
- **The file store is for one server.** A second application on the same folder is refused.

**For CP-7's API review:** `PrintJobState.Unknown` doesn't end a job in Latiprimere, so `WatchStatusAsync` on a job the office lost never ends by itself; the application has to stop it.

## What building found (CP-4)

`Latiprimere.CloudPrinting.Proxy` is built, and prints from our server and from ippsample's. The package isn't published until its API review (CP-7).

- **An office needs one call:** `AddLatiprimereCloudPrintProxy`, with the server's address, how to sign in, a folder, and which printers to share under which names. It signs in with a name and secret, or with access tokens from the application. A private certificate can be trusted by its fingerprint.
- **It only connects outwards, over HTTPS.** Plain HTTP is taken only for the same computer.
- **Printers are shared one by one.** Each has its own connection state, which `GetPrinters` gives, and one that fails doesn't hold up the others.
- **A job is on disk in the office before the server is told it was collected.** The connection was broken before and after every step, with and without restarting the office end, and each job printed exactly once.
- **A job is known by the printer's address, its number and when it was made.** So a server that lost its data can use the same numbers again, and one put back from a backup can't have a job printed twice. The office remembers finished jobs for 7 days.
- **A setting that can't be applied refuses the job, naming it,** rather than printing it another way. That includes PINs, passwords, holding, accounts and documents by link.
- **Trays, kinds of paper and output bins get a readable keyword** where the print system has only a number, as Windows does: "Lade één" becomes `lade-een`. SharpIppNext can't send other characters in them.
- **The office's network stays private.** Printers' addresses, IDs and error texts aren't sent; the office's log has them.
- **A printer that was off gets its waiting jobs as soon as it answers,** checked every 30 seconds while the office is connected.
- **A job its printer no longer lists** counts as printed if it was sent in the last minute, since the Windows spooler forgets jobs at once. After that, how it ended is `Unknown`.
- **ippsample announces a cancelled job only as `job-completed`,** so the proxy asks for that event as well.

| Limit | Default |
|---|---|
| Trying a printer that is off, `RetryFor` | 24 hours |
| Largest document, `MaxDocumentBytes` | 512 MB |
| Jobs waiting in the office for each printer; the rest wait in the cloud | 10 |
| Connecting again after a failure | 2 seconds, doubling to 2 minutes |
| Giving up on a printed job its printer says nothing of | 1 hour |

**For CP-7's guide to say:**

- **Documents wait unencrypted in the office's folder,** which only the account the proxy runs as can read. The server's are encrypted.
- **The folder has to be kept, and not copied to a second computer.** It says which device the office is, and which jobs it has.
- **A server put back from a backup** can take up to 5 minutes to have its waiting jobs collected, as its events are numbered from before.

## What testing found (CP-5)

Both ends were attacked, line by line of D7's table, as an office that has signed in and as a cloud end that was taken over. Then both were killed, cut off, stalled and left without disk space while jobs went through.

**A job is never lost or printed twice.** The two ends ran as real programs, with a printer that records what it prints:

| Trial | Jobs printed | How it ended |
|---|---|---|
| One end, both, or only the connection cut before, during and after each of 11 steps: 136 cases | 269 | Each printed at most once. 9 ended `Unknown` and 4 `Aborted` |
| Either end killed at random, 172 times | 286 | Each printed at most once. 10 ended `Unknown` |
| A connection that stays open and says nothing, at 5 steps | 25 | Each printed once, after 1 to 2 minutes, when the office end gives up waiting |
| A full disk at either end, on Linux | 65 | Each printed once, when there was room again. The application's own jobs were refused meanwhile |

`Unknown` is a job whose office end was killed as it was handed to the printer. `Aborted` is one whose connection to the *printer* was lost at that moment. Neither is printed again, so a user has to look, and the message for `Aborted` now says that some of it may have printed.

**Found in the office end, and fixed:**

- **A taken-over cloud could send any printer raw commands,** such as ones that change its settings. The office end now takes only the formats a printer was shared with. Raw documents need the printer's name in the new option `RawPrinters`, which is empty by default. **Label printers that take only raw documents, such as ZPL, have to be added to it;** until then the cloud shows them as stopped, saying why.
- **Commands could be sent under another name,** as many printers look at the document and not at what it is called. For printers that aren't in `RawPrinters`, a PDF, JPEG or PNG has to begin like one, and text can't hold control characters.
- **The cloud end's explanations could forge lines in the log.** Control characters, line breaks and characters that turn text around are now taken out.
- **A cloud end that repeated old events was asked again without a pause.**

**Found in the server, and fixed:**

- **An office could share more printers than `MaxPrintersPerOffice`** by sharing many at once: 18 where 5 were allowed.
- **An office could make the server work for seconds.** Removing thousands of attributes took 4.1 seconds of processor time in one request, and now 0.1. A printer can say at most 25,000 things of itself, and what it said is kept decrypted in memory instead of being decrypted for every request.
- **An office could open any number of documents at once.** It can now have two for each printer it may share; more are told to come back.
- **An office's messages kept line breaks and terminal commands,** which reached the application. They are taken out.
- **Every wrong sign-in was logged,** so someone could fill the log. Those refused at once, over the 100 held back, no longer are.

**Held up:** offices can't reach each other's printers or jobs; collections nested thousands deep and random bytes don't stop the server; nothing readable is on its disk; neither end logs documents, names, secrets or tokens, also at the `Debug` level; redirects aren't followed; and a job that names an address, file or other printer is refused without anything being contacted.

**What stays possible, for CP-7's guide to say:**

- **A taken-over cloud can still print as much as it likes** on the shared printers, and read jobs as they come in.
- **The office end reads PDFs and pictures from the cloud,** so it should run under an account that can do little else.
- **Texts from an office have to be encoded when shown on a web page,** like any text from outside.
- **On Linux, a power cut can undo the very last change to a file.** Killing the programs doesn't, but cutting the power wasn't tried.

This was a review by the AI that wrote the code, not an independent one. A separate review of the server is worth having before it is published, as it faces the internet.

## What building found (CP-6)

Any program that prints with IPP can now print to the cloud's printers, so a print service can be separate from the web application. Latiprimere itself, CUPS and ippsample's `ipptool` all do. It is part of `Latiprimere.CloudPrinting.Server`, and isn't published until its API review (CP-7).

- **It is off until the application asks for it,** with `AddLatiprimereCloudPrintClientSignIn` and `MapLatiprimereCloudPrintClients`. Printers are then at `ipps://…/ipp/cloud/{office}/{printer}`, apart from the address offices use. Neither address takes the other's credentials.
- **A client signs in with a name and a secret,** over HTTPS, or with the application's own sign-in, such as access tokens. `CloudOfficeSecret` is now called `CloudPrintSecret`, as both kinds have one.
- **A client can use only the printers named for it:** one (`amsterdam/labels`), or all of an office's (`amsterdam`).
- **A client sees and cancels only its own jobs.** The application and the office see them all. The office sees the name the client signed in with, not the user name it claims.
- **A setting the printer doesn't have is left out, and the answer names it,** as the standard says. A client that insists on its settings (`ipp-attribute-fidelity`) has the job refused instead. PINs, passwords and holding are always refused.
- **A document without a format** is taken to be of the printer's default one. An empty one is refused.

| Limit, all options | Default |
|---|---|
| Unfinished jobs for each client at an office, `MaxJobsPerClient` | 500 |
| Documents a client can be sending at once, `MaxUploadsPerClient` | 20 |

**Left out on purpose:** `Create-Job` with `Send-Document`, which sends a job in several steps. IPP/1.1 doesn't require it, and none of the programs tried needed it.

**Tried with software we didn't write:**

| Trial | Result |
|---|---|
| The IPP/1.1 conformance tests of CUPS and of ippsample | All passed; the tests for optional operations are skipped |
| ippsample's IPP/2.0 conformance test | 39 passed, 2 failed, 90 skipped. The two ask for details the office's stand-in printer didn't give, such as its place, output bins and pages per minute |
| CUPS 2.4.2, with a driver over HTTP, and without one over HTTP and HTTPS | Documents up to 20 MB arrived unchanged when printed without a driver; settings, cancelling, a wrong secret and a document that is too large worked as they should |
| CUPS through nginx | Works, once nginx's limit of 1 MB is raised. With the limit, CUPS stops its queue |
| ippsample's proxy as the office | Still works |
| Both ends with Native AOT, on Windows | No warnings; the same conformance results |

**Found and fixed:**

- **CUPS with a driver couldn't print at all.** It always names the paper's margins, and the office end refused any but none. It now takes the printer's own, which ask for nothing.
- **Three refusals ended in a server error,** two of them for offices since CP-3, because SharpIppNext only writes them if they name the attribute that wasn't taken.
- **Four details of the standard,** found by the conformance tests: a request numbered 0, or in a version that isn't known, now gets a proper answer; the character set and language have to come first; and `pdl-override-supported` and the times that haven't come yet are given.
- **The office end now gives paper sizes as measurements too,** which IPP 2.0's clients read.

**For CP-7's guide to say:**

- **A client that loses the connection just before the answer, and sends the job again, prints it twice.** The standard gives `Print-Job` no way to recognise the second one. Latiprimere doesn't send a document again by itself, and CUPS 2.4.2 didn't when its connection was cut there once. The office end isn't affected.
- **A reverse proxy has to allow large documents.** nginx needs `client_max_body_size`.
- **CUPS can't make a driver for these printers with `-m everywhere`,** as version 2.4 asks for the printer's details without signing in. A queue without a driver works for documents the printer takes, such as PDF.

**Not tried:** Windows' and macOS's own IPP clients, the internet, and a real printer.

## What the trial, the review and the samples found (CP-7)

- **Printed on the owner's two printers through the cloud,** on 2026-12-29: one A4 page in colour each, on a Canon TS7500i and an HP ENVY 5540. The server, over HTTPS, and the office end ran on one computer, and the office end reached the printers over the network. The application saw their sizes, trays and two-sided printing, and followed each job to `Completed`, after 19 and 26 seconds. No document was left behind. The owner confirmed that both pages printed. The HP had said it was out of paper: it was on its last sheet. Not over the internet yet.
- **The API review** is in [api-review-cloud-printing.md](../api-review-cloud-printing.md). All five of its changes were accepted ([ADR 0095](0095-api-review-cloud-printing.md)) and made. Names in the sections above are those from before it.
- **Two samples, one for each end:** `Latiprimere.CloudPrinting.Web`, a web app whose own address for printing also needs a sign-in, so it is safe to copy, and `Latiprimere.CloudPrinting.Office`, which can run as a Windows service, under systemd or in a container. Running them as programs and in Linux containers was tried, not as a service.
- **A service starts in the system's folder,** so the samples keep a jobs folder given without a full path beside the program, or in the web app's own folder.
- **A printer the office end can't reach was only mentioned at the `Debug` level,** while its jobs waited. It is now a warning, once, and another line says when the printer is back.
- **The harness has four scenarios:** a job to an office, an office that is away, a separate print service over IPPS, and the two samples as programs. The Native AOT check runs the first and the third.
- **The guide** is [Printing to an office from the cloud](../site/guides/cloud-printing.md). It says what CP-3 to CP-6 left for it.
- **Both packages go out with the next preview** (owner, 2026-12-29: "Switch on publishing"). The server faces the internet and only its author, an AI, has reviewed it. The guide and the changelog say so, and previews aren't for production. An independent review is still recommended before 1.0.

**Still to do:** a trial across the internet, which needs a server outside the owner's network.

## What the code review found (2026-12-29)

A review of the whole branch, by the AI that wrote it, found ten bugs. All are fixed, each with a test that fails without its fix.

**A signed-in client could do harm:**

- **Stop a printer for everyone.** SharpIppNext reads a setting longer than IPP's 1,023 bytes but can't write it, so the job could never be collected, and held up all after it. Settings that can't be passed on, or that take more than 64 KB together, are now refused.
- **Fill the server's memory and disk** by printing and cancelling, as finished jobs weren't limited. A finished job now loses its settings, and a printer keeps its latest 1,000 (`MaxFinishedJobsPerPrinter`).
- **Send a printer commands without `RawPrinters`,** as text or as a PDF. Text that begins as ZPL, CPCL, PostScript or PJL is now refused, and a CUPS raw queue takes nothing from the cloud unless it is in `RawPrinters`. CUPS calls such a queue "Local Raw Printer", which a test against the container checks. Commands inside a PDF still reach a printer that takes PDFs, which should read them only as a PDF.

**The office end:**

- **One job the cloud can't give no longer holds up the rest.** After three failures it is set aside for ten minutes. If its document fails ten times in a row, which takes several minutes, the job is aborted.
- **Cancelling a job is tried again** until the printer has been asked.
- **A printer that can't be read is looked up again,** so one with a new address comes back by itself.

**The server's store:**

- **A printer can be removed while a document for it comes in.** On Windows that failed halfway.
- **A job for a printer that was just removed is refused.** It could print later on another printer of that name. `ICloudPrintStore.AddJobAsync` returns `null` for it, so its return type changed.
- **Why a job is held up is kept when its office connects again.**

**The outbox:** a job whose access token can't be got is tried again, as nothing was sent (`PrintAuthenticationException.IsCredentialUnavailable`). It failed at once before.

## Questions for the owner

**Answered 2026-12-28:** Q1 to Q3 as recommended. Q4: no tenant yet, so CP-8 waits.

1. **Q1. Which need comes first?** *Recommended: services printing to an office (CP-1 to CP-7), then Universal Print, unless customers have asked for Universal Print.*
2. **Q2. Does the customer run the cloud end, or would you?** *Recommended: the customer, inside their own application. Running it yourself would mean hosting, support and responsibility for other companies' documents.*
3. **Q3. Is the office end a library with a sample, or a finished program with an installer?** *Recommended: a library, with a sample that runs as a Windows service or a container. An installer also needs signing, updating and support, and can follow if customers ask.*
4. **Q4. Do you have, or can you get, a Microsoft 365 tenant with Universal Print, and a PC or virtual machine with Windows Pro for its connector?** *Without them, CP-8 waits. Nothing else does.*

## Options considered

- **A VPN or tunnel to the office:** works today with `Latiprimere.Ipp`, and needs no code from us. It gives the cloud a way into the office's network, which many offices refuse. The guide will mention it for those who already have one.
- **A private protocol:** see D4.
- **A message queue such as Azure Service Bus:** ties customers to one cloud, and documents are often too big for a message.
- **Connecting to PrintNode or similar:** quick to build, but the customer pays another company, whose servers their documents pass through.

## Consequences

- **Up to three new packages,** each with its readme, API files, notices and support.
- **Latiprimere gains its first server,** open to the internet in customers' applications, so security fixes to it will be more urgent than to the rest.
- **The IPP adapter's mapping of settings may move to `Latiprimere.Common`,** as its connection code did for scanning, since both ends need it. No behaviour would change.
- **ADR 0091's C1 to C4 and CP-1 to CP-3 are replaced** by D1 to D8 and CP-1 to CP-8 here.
