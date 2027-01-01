# 0091: Scanning, fax and cloud printing

- Status: Scanning accepted (owner, 2026-12-26: "Accept scanning plan"); fax and cloud printing proposed
- Date: 2026-12-26

## Context

[plan.md](../plan.md)'s items 17 to 19: scanning, fax, and printing through the cloud. Each is a new kind of device or service, so plan.md asks for a decision on scope before any is built. Owner, 2026-12-26: "Put together a plan for developing this functionality into Latiprimere. Make any suggestions you deem appropriate and ask any questions needed."

This ADR decides whether each belongs in Latiprimere, in which packages, the shape of its API, and the order. No part is built until it is accepted.

**What exists today that these can use:**
- **Finding devices:** mDNS browsing, with rules on which addresses an announcement may name ([ADR 0058](0058-hardening-after-security-review.md), [ADR 0060](0060-announced-names-and-pdf-memory.md)), internal to `Latiprimere.Ipp`.
- **Connecting:** pinned certificates, credentials, the stall guard, and IPv6 and IPv4 together. Only the last is in `Latiprimere.Common` ([ADR 0085](0085-shared-source-in-latiprimere-common.md)); the rest is internal to `Latiprimere.Ipp`, and partly tied to SharpIppNext's client.
- **Create-Job and Send-Document,** from several documents in one job ([ADR 0087](0087-several-documents-in-one-job.md)), and raster encoders for printers that don't take PDF ([ADR 0034](0034-raster-encoders.md)).
- **A PDF writer** that puts a JPEG in a PDF as it is ([ADR 0045](0045-pdf-writer.md)), in `Latiprimere.Common`.
- **SharpIppNext 5.0.3** has the fax attributes (`destination-uris`, `destination-statuses`, `cover-sheet-info`, retries) and the cloud proxy's operations (`Fetch-Job`, `Acknowledge-Job`, `Update-Job-Status` and the others), so neither needs attributes written by hand. Found in the assembly, not yet tried.

**What the research found (2026-12-26):**
- **eSCL** (AirScan) is HTTP and XML: a scanner's capabilities and status are read, a scan job posted, and its pages fetched one at a time. The specification is Mopria's, a free download behind a licence agreement. By that agreement anyone may implement it, without membership. But it grants **no patent licence**, calls the specification confidential, forbids quoting it in other technical material, and gives no right to the Mopria name or logo ([terms](https://mopria.org/spec-download)). The agreement binds whoever downloads or uses the specification; it doesn't claim to bind others who implement eSCL. See S7.
- **eSCL was implemented without the specification first.** [sane-airscan](https://github.com/alexpevzner/sane-airscan) says the protocol was undocumented and "easy for reverse engineering", and lists others who had done it. [stapelberg/airscan](https://github.com/stapelberg/airscan) (Go, Apache 2.0) is a working client that names no specification, with a scanner's captured answers.
- **No protocol of our own could replace it.** The scanner's firmware decides what it speaks. The other standard ones don't replace it either: no device was found that supports IPP Scan (PWG 5100.17), and WSD scanning, Microsoft's, comes with a licence agreement of its own, not yet read.
- **NAPS2.Escl** is an eSCL client for .NET, under LGPL 2.1 or later by its project's README. NAPS2.Sdk adds WIA, TWAIN and SANE. So scanning is less of a gap in .NET than printing was. What Latiprimere adds is one library for both, Native AOT, and the security rules it has for printers.
- **IPP FaxOut** ([PWG 5100.15](https://ftp.pwg.org/pub/pwg/candidates/cs-ippfaxout10-20140618-5100.15.pdf)) is a separate IPP service on the device, at `/ipp/faxout`:
  - Print-Job **must not** be supported there, so a fax goes by Create-Job and Send-Document;
  - PWG Raster must be taken, and PDF by IPP/2.1 and 2.2 devices;
  - each recipient has a status of its own, and a job counts as completed once one of them has the fax;
  - a device that streams, rather than spools, may take one recipient only;
  - the specification has no section on discovery. Devices announce the path as `rfo` in their printer's TXT record ([PWG list, 2024](https://pwg.org/archives/ipp/2024/021675.html)).
- **Microsoft Universal Print can't be used by an unattended service to print.** In the Graph API, listing shares, and creating, starting and cancelling a job, all need a **signed-in user**; for an application on its own Microsoft lists each as "not supported" ([create](https://learn.microsoft.com/en-us/graph/api/printershare-post-jobs?view=graph-rest-1.0), [start](https://learn.microsoft.com/en-us/graph/api/printjob-start?view=graph-rest-1.0), [cancel](https://learn.microsoft.com/en-us/graph/api/printjob-cancel?view=graph-rest-1.0)). plan.md's reason for cloud printing, "a service in the cloud prints to an office's printer without a VPN", isn't met by it.
- **IPP's own infrastructure printers** ([PWG 5100.18-2025](https://ftp.pwg.org/pub/pwg/candidates/cs-ippinfra11-20250502-5100.18.pdf)) do meet it. A **proxy** in the office connects out to a printer in the cloud, fetches its jobs and prints them, so nothing in the office is opened to the internet. To the application, the printer in the cloud is an ordinary IPP printer over TLS. The PWG's sample server and proxy, `ippserver` and `ippproxy` ([ippsample](https://github.com/istopwg/ippsample), Apache 2.0), are described as not for production, so a customer would have a client and nothing to connect it to.
- **OAuth for IPP** became a standard in October 2025 (PWG 5100.23). Latiprimere sends passwords and Kerberos tickets, but no bearer tokens.

**Not known yet:**
- **Whether the owner's devices scan over eSCL.** None answered on 2026-12-26, so they seem to have been off.
- **Whether real devices follow the fax specification.** No device with a fax is on hand, as far as is known.

## Decision

**Scanning (S1 to S7, and SC-1 to SC-6) is accepted.** Fax and cloud printing are proposed: each of their points is a recommendation until the owner accepts it.

### Scope

- **All three belong in Latiprimere, each in packages of its own.** `Latiprimere.Abstractions`, `Latiprimere` and the print adapters gain nothing from scanning or fax, so an application that only prints carries none of it.
- **Three pull requests on three branches, not one.** They share almost no code, one can be released without the others, and the CI queue stays short. Scanning is on `feature/scanning` (owner, 2026-12-26).
- **The order: scanning, cloud printing, fax.** Scanning is the most widely useful, and probably the owner's devices can test it. Fax is the smallest, but can't be tried on a real device yet.

### Scanning

**S1. Two packages.**
- **`Latiprimere.Scanning`:** the interfaces, records and exceptions, the scanner catalog and its registration. It references `Latiprimere.Abstractions`, for `MediaSize`, and the logging and dependency injection abstractions.
- **`Latiprimere.Scanning.Escl`:** the eSCL adapter, which references `Latiprimere.Scanning` and Tmds.MDns, but no other adapter, so it doesn't carry SharpIppNext.
- *Alternative:* the interfaces in `Latiprimere.Abstractions`, as printing's are. That would put scanning in every application that prints, and freeze its API with printing's at 1.0.

**S2. An API that reads like printing's.** A sketch, to be settled in its API review:

```csharp
IScanner scanner = await catalog.GetScannerAsync(scannerId, cancellationToken);
ScannerCapabilities capabilities = await scanner.GetCapabilitiesAsync(cancellationToken);

await using IScanJob job = await scanner.StartScanAsync(new ScanOptions
{
	Source     = ScanSource.Feeder,
	Duplex     = true,
	ColorMode  = ScanColorMode.Grayscale,
	Resolution = 300,
	Format     = ScanFormat.Jpeg
}, cancellationToken);

await foreach (ScannedDocument document in job.GetDocumentsAsync(cancellationToken))
{
	await document.Content.CopyToAsync(output, cancellationToken);
}
```

- **`IScannerCatalog`, `IScanSystem`, `IScanner` and `IScanJob`** mirror `IPrinterCatalog`, `IPrintSystem`, `IPrinter` and `IPrintJob`, the isolation of failures ([ADR 0008](0008-print-system-failure-isolation.md)) included.
- **Pages are streamed,** one at a time and in order, never held whole: a page at 600 dpi in colour is about 100 MB before compression.
- **Options the scanner can't do are refused before it starts,** as printing refuses them.
- **Its own enums,** as scanners have sources and modes that printers don't.
- **Errors are `ScanException`s,** with `ScannerBusy`, `FeederEmpty`, `FeederJam` and `CoverOpen` told apart, as each needs a person to do something different. ([ADR 0092](0092-api-review-scanning.md) replaces `CoverOpen` with `ScannerStopped` and `Canceled`.) `PrintException`'s documentation, which calls it the base of all Latiprimere's exceptions, is corrected.

**S3. Helpers for what people do with a scan:**
- **Into one PDF:** `job.SaveAsPdfAsync(stream)` puts each JPEG page in a PDF unchanged, through the PDF writer in `Latiprimere.Common`. A scanner's own PDF is offered too, where it makes one.
- **A copier:** a scanned page printed with `PrintContent.FromJpeg`. It needs no new API, only an example.

**S4. Security, as for printers.** A scanner is untrusted, and a scan is often confidential:
- the address rules, pinned certificates, `RequireEncryption`, credentials and the stall guard work as they do for IPP, with the same option names;
- HTTPS (`_uscans._tcp`) is preferred under the same rules as IPPS;
- XML is read without DTDs or external entities, and with a limit on its size;
- a job's address, which the scanner gives, is followed only on the scanner's own host and port;
- `ScanOptions.MaxDocumentBytes` limits how much is read for one page.

**S5. Shared code moves to `Latiprimere.Common` first,** with no change in behaviour: the stall guard, certificate trust and Basic authentication, freed of SharpIppNext, and mDNS browsing for any service type. ADR 0085 lets Common depend only on .NET and Abstractions, so this ADR amends it: an area may need a package, here Tmds.MDns, which the libraries that link the area reference.
- *Alternative:* `Latiprimere.Scanning.Escl` references `Latiprimere.Ipp` for its internals, as Cups and Windows do. Less work, but it brings SharpIppNext and the raster encoders to an application that only scans.

**S6. Not now:** WIA on Windows and SANE on Linux, for scanners without eSCL; WSD scanning; IPP Scan (PWG 5100.17), until a device that needs it turns up; scans started at the scanner's own panel; and reading text (OCR). `IScanSystem` leaves room for the first three as adapters.

**S7. An eSCL client of our own, built without Mopria's specification.** Asked by the owner on 2026-12-26: "would we be able to implement our own replacement for this rather than having to deal with Mopria?" Not a replacement protocol, but an independent implementation of the same one:
- **Nobody who works on it downloads the specification** or accepts its agreement, contributors included. [CONTRIBUTING.md](../../CONTRIBUTING.md) says so.
- **What it may be built from:** what scanners send, ours and captures others have published; stapelberg/airscan; and descriptions made by reverse engineering, such as [this one](https://gist.github.com/markosjal/79d03cc4f1fd287016906e7ff6f07136).
- **What it may not be built from:** [go-mfp](https://github.com/OpenPrinting/go-mfp)'s eSCL code, which cites Mopria's specification by section, though its BSD licence would otherwise allow it; and code under the GPL, LGPL or AGPL (sane-airscan, AirSane, NAPS2, python-scan-eSCL), whose licences don't fit ours. AirSane may still be run as a test server, as that copies nothing.
- **A record of sources:** [scanning-sources.md](../scanning-sources.md) says where each element and behaviour was learned. If nothing on the list explains something, it is found out from a device, or left out.
- **What this avoids:** the agreement, its confidentiality terms, and the question of whether buyers must accept it too.
- **What it doesn't:** patents. The position is the same either way, as the agreement grants none. Nor trademarks: the documentation may need care with "AirScan", and doesn't use Mopria's name or logo or claim certification.
- **What it costs:** no official answer for rare cases, so more depends on trying real scanners. More makers' devices are wanted than the owner's two.
- *Alternative:* accept the agreement and build from the specification. More complete, but it adds a contract to a protocol others have implemented without one.

### Fax

**F1. A package of its own, `Latiprimere.Fax`,** which references `Latiprimere.Ipp` for its internals, as `Latiprimere.Preview` does.
- **Not a setting in `PrintOptions`.** A fax has recipients, a cover sheet and a status for each recipient, and none of paper, trays, copies or finishing. A number set on an ordinary printer would also be easy to send by mistake.
- *Alternative:* inside `Latiprimere.Ipp`. That is less to publish, but adds fax's public API to a package most applications need.

**F2. The API:** `IFaxCatalog` finds devices; `IFaxDevice.SendAsync(PrintContent, FaxOptions)` gives an `IFaxJob`.
- **`FaxOptions`:** `Recipients` (a number, with optional strings to dial before and after), `CoverSheet`, `Retries`, `RetryInterval`, `Resolution` and `PrintConfirmation`, each checked against the device.
- **`FaxJobStatus.Recipients`** says how each recipient fared. The guide warns that a completed job may have missed some.
- **Devices are found** by the `rfo` key in a printer's announcement, or configured by URI.

**F3. Sending.** Create-Job, then Send-Document: PDF where the device takes it, otherwise PWG Raster at the resolutions it lists. Several recipients are refused on a device that takes one, rather than sent as several jobs.

**F4. Careful by default,** as a fax can't be recalled, may cost money, and often holds personal data:
- **never sent again by Latiprimere** once Create-Job may have been accepted; the device's own retries do that. The outbox doesn't take faxes;
- **numbers are checked** and written as `tel:` URIs, with anything that isn't a dialling character refused, not dropped;
- **numbers are left out of logs and traces,** except the last two digits.

**F5. Not now:** receiving faxes, faxing by email or SIP, Windows' own fax service, and CUPS fax queues, which take a number as the `phone` option.

**F6. Released marked as untested on a real device,** until one has been tried. The fake printer in the tests gains a fax service that follows the specification.

### Cloud printing

**Replaced by [ADR 0094](0094-cloud-printing.md)** (proposed 2026-12-28). What follows is the outline it grew from.

There are two needs, and one feature doesn't meet both:

| Need | Met by |
|---|---|
| A signed-in person prints to their organisation's printers, from a desktop or web app | Universal Print (C2) |
| An unattended service in the cloud prints to an office's printer | A proxy in the office (C3) |

**C1. Bearer tokens for direct IPP, first.** `IppNetworkOptions.AccessTokenProvider`, a callback the application implements to give a token for a printer's URI. Tokens are sent only over TLS and never logged. With it, `ipps://` printers in the cloud that ask for OAuth work through `PrinterUris`, with no new package. Small, and C3 needs it too.
- Latiprimere doesn't sign anyone in or keep tokens: the application does that, with a library such as MSAL.

**C2. `Latiprimere.UniversalPrint`,** an `IPrintSystem` over the Graph API.
- **`HttpClient` and source-generated JSON,** not the Graph SDK or MSAL, to stay small and safe for Native AOT.
- **For signed-in users only,** which its documentation says first. The token comes from the application at each call, so in a web app each user prints as themselves; nothing read for one user is kept for another.
- **PDF where the share takes it.** Some shares list only OXPS, and PDF conversion is a setting of the organisation's. A share that doesn't take PDF is refused with a message saying so, until a tenant shows what else is worth supporting.
- **One document per job,** as Universal Print allows; several are combined into one PDF, as they are elsewhere.
- **Needs a Microsoft 365 tenant with Universal Print** to build and test against. Without one it shouldn't be started, as the tests would only check our reading of the documentation.

**C3. A proxy and a server for it, in an ADR of their own (0092).** This is the part that meets plan.md's stated need, and the largest. In outline:
- **`Latiprimere.CloudPrinting.Proxy`:** a hosted service in the office that connects out, fetches jobs and prints them through `IPrinterCatalog`. So it reaches **every printer Latiprimere does**, Windows queues and label printers included, not only IPP ones.
- **`Latiprimere.CloudPrinting.Server`:** ASP.NET Core endpoints that are the printer in the cloud, as there is no production server to rely on. The application supplies authentication and storage.
- **The standard protocol (PWG 5100.18), not one of our own,** so either side also works with other makers' software, and an application prints to it with `Latiprimere.Ipp` unchanged.
- **Its ADR starts with a threat model:** a server that holds customers' documents is a different kind of product from a library that sends them. It also covers what the Cyber Resilience Act and support would mean for it.

**C4. Not now:** makers' own cloud services, such as HP's and Epson's, and brokers such as PrintNode, each with its own API and terms.

### Testing

Test first, as ADRs 0087 and 0088 were:
- **Scanning:** a fake eSCL scanner in `tests/`, with a flatbed, a feeder, duplex, jams, a busy scanner, stalls, and hostile XML and job addresses. Then the owner's devices, and an independent implementation: AirSane in front of SANE's test device, in the virtual printers' container.
- **Fax:** the fake IPP printer with a `/ipp/faxout` service.
- **Cloud:** `ippserver` in the container for C1, a tenant for C2, and `ippproxy` and `ippserver` against our own halves for C3.
- **All of them:** Native AOT, the end-to-end harness, the CLI, the demo app with a Scan page, the guides and the changelog, as for every feature.

### Work packages

Each shown to the owner before the next starts. Sizes are relative: S, M or L.

| | What | Size |
|---|---|---|
| **SC-1** | Spike: the owner's devices' eSCL answers captured and cleaned; what they announce; a scan from the flatbed and the feeder; the record of sources started (S7) | S |
| **SC-2** | Shared code moved to `Latiprimere.Common` (S5), with no change in behaviour | M |
| **SC-3** | The fake scanner; `Latiprimere.Scanning`, with its catalog | M |
| **SC-4** | `Latiprimere.Scanning.Escl`: discovery, capabilities, scanning, errors, security | L |
| **SC-5** | Scan to PDF; the API review | S |
| **SC-6** | The CLI, the demo's Scan page, the harness, guides, AOT check | M |
| **CP-1** | Bearer tokens for direct IPP (C1), against `ippserver` | S |
| **CP-2** | Universal Print spike against a tenant, then the package (C2) | L |
| **CP-3** | An ADR of its own for the proxy and server (C3), with its threat model | M |
| **FX-1** | The fake fax service; `Latiprimere.Fax` (F1 to F4) | M |
| **FX-2** | The CLI, the demo, the guide, the API review | S |

## Questions for the owner

1. **Q1. Which cloud need comes first?** People signed in to Microsoft 365 (C2), or unattended services (C3)? *Recommended: C1, then C3, unless you know of customers asking for Universal Print.*
2. **Q2. The eSCL licence.** Build without Mopria's specification, as S7 says? **Answered:** yes (owner, 2026-12-26). No work package waits for a lawyer. ICT Recht was to be asked about patents and names before scanning is published, until the owner lifted that on 2026-12-28 ([SC-6](#what-building-found-sc-6)).
3. **Q3. A Microsoft 365 tenant with Universal Print:** do you have one, or can you get one? *Without it, C2 waits.*
4. **Q4. Devices:** can the HP and the Canon be switched on for SC-1, and do you have, or can you borrow, one that faxes? *Without one, fax is released as untested (F6).*
5. **Q5. Is fax worth building now?** plan.md says few need it. *Recommended: yes, but last.*
6. **Q6. Three branches and pull requests,** scanning on this one? **Answered:** scanning first, on `feature/scanning` (owner, 2026-12-26). The other two are created when their turn comes.

## What building found (SC-2)

**Moved** (2026-12-26), with no change in behaviour: two new areas of `Latiprimere.Common`, linked by `Latiprimere.Ipp`.

| Area | What moved | What stayed in `Latiprimere.Ipp` |
|---|---|---|
| `Http` | The connection handler, the stall guard, certificates trusted by fingerprint, Basic authentication, and three messages | What is about printer URIs: `IppCertificateTrust` now only turns them into hosts, and `IppConnectionSecurity` |
| `Discovery` | Browsing over multicast DNS, collecting announcements, reading TXT records, and the rules for which announced address may be used (ADR 0058, ADR 0060) | IPP's service types and TXT keys, and the address store |

- **Names:** the moved types lost `Ipp` from their names, and their comments say "device" where they said "printer".
- **`Discovery` needs Tmds.MDns,** which `Latiprimere.Ipp` already referenced, so no package gained a dependency. `Latiprimere.AppSocket` links neither area.
- **Tests:** those of the moved code stay in `Latiprimere.Ipp.Tests`, where they check it as printers use it. New ones in `Latiprimere.Common.Tests` cover what a scanner needs: `http` and `https` addresses, and certificates pinned by host.

**For SC-4 to deal with:**
- **The stall guard leaves requests without a body alone.** IPP always sends one, but eSCL fetches capabilities and pages with GET, so the scanner client needs its own guard for those.
- **The guard waits 100 seconds for an answer to begin.** A slow scanner at a high resolution may take longer to start a page, so the scanner client sets its own limit.

## What building found (SC-3)

**Built** (2026-12-26): `Latiprimere.Scanning`, with its contracts, exceptions, catalog, registration and telemetry; and `tests/Latiprimere.FakeEsclScanner`, a scripted scanner. Nothing can be scanned until SC-4 brings a scan system.

**Decided while building the API,** all open to its review in SC-5:
- **Defaults suit any scanner.** Source and colour are automatic, and no resolution means 300 dpi or the nearest the scanner has. `IScanJob.Options` says what was settled on.
- **Automatic source is the feeder if it has paper, and the glass otherwise.** Asking for both sides means the feeder. The status is read only when it decides something.
- **The catalog refuses what a scanner can't do before anything moves,** with `NotSupportedException` saying what it can. A scan system used without the catalog makes no such promise.
- **Documents are read once, one at a time.** The catalog closes each before it gives the next, so a long feeder's pages aren't held in memory.
- **`ScanException` isn't a `PrintException`.** An application that catches printing's failures doesn't want scanning's. Its `Reason` tells a busy scanner, an empty feeder, a jam and an open cover apart, where the scanner says.
- **`MaxDocumentBytes`,** 256 MiB by default, limits what a scanner can send. SC-4 enforces it.
- **Left out:** a default scanner, areas away from the corner, scanners' intents, resolutions that aren't square, and following a scanner's status. Each can be added without a breaking change.

**Shared:** which failures a catalog goes on without, and how a failure is traced, moved from `Latiprimere` to a new area of `Latiprimere.Common`, `Catalogs`, so both catalogs do the same.

**The fake scanner** references nothing of Latiprimere's. It has three makes: an office scanner, one that differs wherever makers do, and one with only a glass. What no source explains is together in `FakeScannerGuesses`, each answer a setting, so no test takes a guess for a fact.

**Not published at this step.** The project wasn't packable, since a release packs every project that is. It is since 2026-12-28 ([SC-6](#what-building-found-sc-6)).

## What building found (SC-4)

**Built** (2026-12-26): `Latiprimere.Scanning.Escl`, the scan system for eSCL scanners. `AddLatiprimereEscl` adds it to the catalog, and `EsclScanSystemFactory.Create` makes one without dependency injection. `EsclOptions` is its only other public type.

**What the real scanners changed in the client:**
- **The feeder's state is read before a scan from it is asked for,** so an empty feeder is refused without stopping the Canon.
- **The status is read after a scan is said to have started.** A stopped scanner that says `201` to a scan it never starts is refused at once, as stopped.
- **A page of 0 bytes isn't given,** and when there are no more pages the scan's own state decides whether it ended well. Pages that came before a failure have been given by then, and the failure follows them.
- **`503` and `409` aren't taken at their word.** The status tells a busy scanner from a stopped one and from settings it doesn't take.

**Decided while building,** all open to the review in SC-5:
- **An open cover isn't recognised.** No source says how a scanner reports one, so the failure says only that the scanner is stopped and to look at its panel. `ScanFailureReason.CoverOpen` stays unused by this package until a scanner shows it.
- **A scan whose end isn't confirmed is given, with a warning logged,** where the scanner has stopped listing it or still says it is going on after 10 seconds. If the status can't be read at all, the scan fails.
- **`PageTimeout`,** 5 minutes by default, is how long the scanner may send nothing, before a page or within one.
- **A scan is stopped at the scanner** when it is disposed before its end, or when the caller cancels while it is starting.
- **A scan's address is taken only as a path at the scanner itself,** so a scanner can't send the application elsewhere. Redirects aren't followed either.
- **Encryption works as it does for IPP:** HTTPS is used where a certificate is pinned or encryption required; a fallback to plain HTTP is logged; and a scanner reached over HTTPS isn't then reached without it, unless `AllowPlainHttpAfterHttps` says so. What is remembered lasts as long as the application, as there is no file of addresses.
- **Without the catalog, a scan's source, colours and resolution have to be given.** The catalog is what chooses them.

**Shared code changed for printing too:** an address a device made up for itself, `169.254.x.x`, now comes after its IPv6 addresses. The HP announced one that couldn't be reached beside IPv6 ones that worked.

**Not known yet:** a page scanned from a real scanner through the package. The HP had a fault in its scan unit by the time it was tried, so only discovery, capabilities, status, TLS and the refusal were. The Canon wasn't scanned from.

## What building found (SC-5)

**Built** (2026-12-26): `job.SaveAsPdfAsync(stream)`, for the scans of any scan system.

- **A page is as large as what was scanned,** by the resolution the scan was asked for. That is the paper only if `ScanOptions.MediaSize` gives it: without it, the Canon's feeder makes every page 355.6 mm long, blank below the sheet. What a JPEG says of its own resolution is used only if the scan system doesn't say; both the owner's scanners write it correctly, but it is often left at a default.
- **The JPEGs go in unchanged,** one held in memory at a time, and the PDF is written asynchronously, so it can go straight to a web response.
- **A scan that fails partway still gives a whole PDF** of the pages before it, and then throws.
- **A PDF the scanner makes is passed on as it is.** If it makes several, one for each page, saving fails, as nothing in the package joins PDFs.
- **It stops just short of 10 GB,** the most a PDF's table of positions can reach, so a feeder that never runs out ends too.

**The API review** is in [api-review-scanning.md](../api-review-scanning.md), and what was decided in [ADR 0092](0092-api-review-scanning.md).

**Scanned from both real scanners** through the package: three sheets from the Canon's feeder into one PDF, and the glass of each as JPEG and as the scanner's own PDF. On each, a scan was cancelled, and a second one asked for during it.

**What that changed:** the Canon says `201` to a second scan too, and lists it as `Aborted`. The client took any scan that was listed as started, so it gave the application one that could only fail. It now refuses one listed as `Aborted` at once: as stopped if the scanner is, and as busy if another is going on.

## What building found (SC-6)

**Built** (2026-12-26), for people to try scanning with:
- **The CLI:** `scanners`, `scan-caps` and `scan`, to one PDF or a file for each page. A scan that fails partway keeps the pages before it, and one that gives none leaves the file that was there. Ctrl+C stops the scanner. `LATIPRIMERE_SCANNERS` and `LATIPRIMERE_SCANNER_FINGERPRINTS` configure it.
- **The demo's Scan page:** what the scanner offers, a scan to one PDF with its pages shown, and **Print…**, which hands it to a printer's Print tab. A scan goes on while another page is open. The demo deletes its copy when it closes, as a scan may be confidential.
- **The example and the guide:** `ScanningDocuments.cs`, with S3's copier, and [Scanning documents](../site/guides/scanning-documents.md).
- **The harness:** `scan.feeder-to-pdf-to-printer`, `scan.faults` and `scan.security.pinned-certificate`, a new Scanning area, and the CLI and the example under Samples. The AOT check runs the first and the third.

**Published with the next release** (owner, 2026-12-28: "Lift the hold"). Until then both packages were kept from publishing, for questions on patents and names, which the owner has closed. S7's rules and the record of sources stay in force, and "Mopria" and "AirScan" stay out of the packages' names.

**What publishing them took:** both projects are packable; the guide is on the website as [Scanning documents](../site/guides/scanning-documents.md); and both are in the API reference, the package lists, the third-party notices, the README and the changelog.

## Consequences

- **Up to six new packages,** each with its own readme, API files, notices and support. Scanning's two and fax's one are additions to a printing library's scope, so the README and website would say what Latiprimere now covers.
- **ADR 0001's scope for the core is unchanged.**
- **`Latiprimere.Ipp`'s connection and discovery code moves,** which touches every printer reached over the network. SC-2 is therefore a step of its own, with all of the existing tests and harness run before anything is built on it.
- **Fax and Universal Print depend on things not on hand,** a device and a tenant. Each is held, or released as untested, rather than claimed to work.
- **The cloud server, if its ADR is accepted, makes Latiprimere part of a service that holds documents,** with more duties than a library has.
