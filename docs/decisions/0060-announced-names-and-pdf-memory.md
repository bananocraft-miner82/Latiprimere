# 0060: Announced host names, and the memory PDFs may hold

- Status: Accepted
- Date: 2026-11-29

## Context

A second outside security review, this time of the source, raised two findings. Checking each against the code found:

- **An announced host name outside `.local` wasn't checked.** An announcement with no addresses falls back to its host name ([ADR 0058](0058-hardening-after-security-review.md), decision 2). `PrinterAddressRules.CanBePrinterHost` refused only `localhost`, and the connector holds a name's addresses to the rules only for a `.local` name. So anyone on the network could announce a printer at, say, `metadata.google.internal` or `localtest.me`, with no address records. Unicast DNS would then resolve it to `169.254.169.254` or `127.0.0.1`, and Latiprimere would connect there, unchecked. That broke ADR 0058's promise that a printer found on the network can't point Latiprimere at the machine it runs on, or at a cloud metadata service.
  - **The impact is smaller than the review said.** What gets sent is an IPP POST, and nothing from the answer comes back to whoever announced the printer. The cloud metadata services want a header or token an IPP request doesn't carry (`Metadata-Flavor: Google`, `Metadata: true`, or AWS's IMDSv2 token). So the realistic harm is a service on the machine's loopback receiving a POST.
  - **Overstated:** reaching other internal services. An announcement can name any private address directly, and that is allowed on purpose, as printers live on private networks.
  - **Already covered:** DNS rebinding of a `.local` name. The connector resolves the name, checks the addresses and connects only to those that pass, every time, so there is no gap between check and use.
- **PDFium took up to 2 GB a document, and any number of documents at once.** `PdfiumOptions.DefaultMaxDocumentBytes` was `int.MaxValue`. Each open document holds its whole PDF in native memory until it is disposed, which for a print job is when the job has been sent. So several large PDFs from anyone could exhaust memory.
  - **The review's 20–50 MB default is too low for printing.** Scans, image-heavy documents and drawings often go past 50 MB.
  - **Copying the PDF in before taking the PDFium lock is deliberate.** Copying under the lock would let one slow stream hold up every other document's rendering.
  - **Advising applications that print PDFs from anyone to set a limit** was already done in the web app guide.

Also checked: `dotnet list package --vulnerable --include-transitive` reports no vulnerable packages in any project, as on 2026-11-24.

## Decision

Owner, 2026-11-29: "Make it a 512MB default", accepting the plan.

**1. Announced host names** (`DnsSdServiceMapper.ChooseHost`):
- **The name is used only if it is a `.local` name.** An announcement with no address a printer may have, and a name in any other domain, is skipped.
- **Nothing is lost.** Latiprimere finds printers over multicast DNS only (Tmds.MDns), and printers announced there are at `.local` names.
- **Every printer found on the network is now at either an address already checked, or a `.local` name checked on every connection.**
- **Left fixed, without an option,** as ADR 0058 decided for the address rules: a switch could only weaken them.
- **Not changed: names the application gives,** in `PrinterUris` or a printer URI. The connector doesn't check those, so `ipp://localhost:60000` for ipp-usb, and the test harness's own printers, still work.

**2. PDFium's memory:**
- **`PdfiumOptions.DefaultMaxDocumentBytes` is 512 MiB** (536,870,912 bytes), down from `int.MaxValue`. Up to `int.MaxValue` can still be set. The refusal now names `PdfiumOptions.MaxDocumentBytes`.
- **New `PdfiumOptions.MaxOpenDocumentBytes`** (`long?`, by default `null`, no limit) bounds what one rasteriser's open documents hold together:
  - each allocation is reserved before it is made, from the stream's length or as the buffer grows;
  - the reservation is given back once the memory is freed, whether by `Dispose`, a failed open, or the finaliser's queued release;
  - a document that would go past the limit is refused at once with a `PrintException` naming the setting, before PDFium sees it. It doesn't wait, so a web application can answer straight away and the request can be tried again.
- **What is counted is what is allocated:** at least the 64 KiB starting buffer, and up to twice the data for a stream whose length isn't known.
- **It is off by default,** as a sensible total depends on the host's memory.
- **The copy stays outside the lock.**

## Consequences

- An announcement can no longer point Latiprimere at the machine it runs on, or at a cloud metadata service, through a name in another domain.
- **A PDF over 512 MiB is refused by default.** An application that prints larger ones sets `MaxDocumentBytes`.
- An application that prints several PDFs from anyone at the same time can bound their memory with one setting.
- **New public API,** in PublicAPI.Unshipped.txt: `PdfiumOptions.MaxOpenDocumentBytes`.
- **Not done, as before:**
  - rendering PDFs in a separate process;
  - fuzzing the IPP, DNS-SD and PDF readers;
  - dynamic testing on each platform.
