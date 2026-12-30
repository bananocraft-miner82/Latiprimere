# 0099: A scan dialog for Avalonia

- Status: Accepted (owner, 2026-12-30: "Accept ADR 0099"), every decision as recommended
- Date: 2026-12-30

## Context

`Latiprimere.Scanning` ([ADR 0091](0091-scanning-fax-and-cloud-printing.md)) finds network scanners and scans, but has no screen. [ADR 0096](0096-print-dialog-for-avalonia.md) suggests a scan dialog beside the print dialog. Owner, 2026-12-30: "The ADR for the scan dialog can still be written now". It is built after Save as PDF ([ADR 0098](0098-save-as-pdf-in-the-print-dialog.md)), on a branch of its own.

**Why it's needed:**
- **Each app would write its own.** The demo's Scan page takes about 670 lines of logic, and only does one scan at a time.
- **Several sheets on the glass can't become one document.** `job.SaveAsPdfAsync` saves one scan, so three sheets are three PDFs. The owner's HP has only a glass. This is missing from the library, not only from the demo.

**What real scanners showed** (ADR 0091, [scanning-sources.md](../scanning-sources.md)), which the dialog has to deal with:
- **Without a paper size, the Canon's feeder makes every page 355.6 mm long,** blank below the sheet.
- **A feeder can fail part way,** with good pages before it.
- **The HP can refuse a scan as busy** for 2 seconds after the last one.
- **An empty feeder stops the Canon** until someone clears it, so the library refuses such a scan first.

## Decision

Proposed: each point is a recommendation until the owner accepts it.

### D1. A package of its own, `Latiprimere.Scanning.Dialogs.Avalonia` (Q1)

It references `Latiprimere.Scanning`, `Avalonia` and `CommunityToolkit.Mvvm`.
- **Not in the print dialog's package:** that brings `Latiprimere.Preview`, and with it `Latiprimere.Ipp` and SharpIppNext, to an app that only scans. ADR 0091 keeps the two apart for the same reason.
- **No scan system is a dependency.** The app registers eSCL, or another one later.
- **No PDFium:** pages are JPEGs, which Avalonia draws itself.
- **Logic without Avalonia types,** as in the print dialog, so WPF can share it. What both dialogs need moves to `Latiprimere.Common` ([ADR 0085](0085-shared-source-in-latiprimere-common.md)).
- *Alternative:* one package for both dialogs. One less to publish, but printing comes along.

### D2. How it is used

```csharp
ScanDialog dialog = new ScanDialog(scannerCatalog);

// Null if the user cancelled
using ScannedPages? pages = await dialog.ScanAsync(window, cancellationToken);

if (pages is not null)
{
	await pages.SaveAsPdfAsync(stream, cancellationToken);
}
```

- **The app gets the pages,** and decides what becomes of them: a file, a database, a printer. The dialog doesn't save or print.
- **`ScannedPages`** is a list of `ScannedPage`, each with its JPEG as scanned, its resolution and how far the user turned it.

### D3. What it shows

- **On one side, the scanner and its settings:** source, two-sided, colour, resolution and paper, each only where the scanner gives a choice.
- **On the other, the pages** as small pictures, and the chosen one large.
- **Scan, then Scan more:** new pages come after those there. **Done** gives them to the app.
- **For each page:** delete, turn a quarter left or right, and move earlier or later, by button, keyboard or dragging.
- **The paper starts as A4,** or Letter in the countries that use it, not as everything the scanner sees, because of the Canon's feeder. "Everything on the glass" can be chosen.
- **A scanner that makes no JPEGs** is refused with a message.

### D4. Several scans in one PDF: an addition to `Latiprimere.Scanning` (Q2)

`ScanPdfWriter`, public, as an app without a screen has the same need:

```csharp
await using ScanPdfWriter pdf = new ScanPdfWriter(stream);

await pdf.AddAsync(firstJob, cancellationToken);
await pdf.AddAsync(secondJob, cancellationToken);
await pdf.CompleteAsync(cancellationToken);
```

- **It also adds a single JPEG,** with its resolution and how far to turn it. Turning changes only how the PDF draws the page, so no quality is lost.
- **It is `ScanPdf` opened up.** `job.SaveAsPdfAsync` stays, and uses it.
- **JPEGs only.** Joining PDFs that scanners made needs PDFium, and is refused as now.

### D5. Pages are kept in memory (Q3)

- **A scan may be confidential,** and a file in a temporary folder can outlive the app.
- **`MaxTotalBytes`,** 512 MiB by default, ends a scan that would go over it. The pages so far are kept and the user is told.
- **`ScannedPages` is disposable,** and lets go of them.
- *Alternative:* temporary files. They allow longer scans, but have to be protected and cleaned up after a crash.

### D6. When something goes wrong

- **A jam or a stopped scanner:** the pages before it stay, the reason is shown in plain words, and the user can scan the rest.
- **Busy straight after a scan:** the dialog tries again for a few seconds before it says so.
- **Cancel during a scan** stops the scanner, and keeps the pages already there.
- **Cancel, or closing the window, with pages there** asks first, as they would have to be scanned again.
- **Passwords and certificates** are set where the app registers its scanners. The dialog says when one is missing, as the print dialog does.

### D7. Finding scanners, and remembering

As the print dialog: it opens at once and fills in; names scan systems that failed; starts from the last scanner and settings while the app runs; and has `ScannerId` for the app to store. It writes nothing to disk.

**Only network scanners that speak eSCL are found.** One connected by USB isn't, until there is a WIA or SANE scan system. An empty list says so.

### D8. Language and accessibility

English and Dutch, the Dutch checked before release with the print dialog's. Everything can be done from the keyboard, pages are named "Page 2 of 5" to a screen reader, and new pages and failures are announced.

### D9. Security

- **A page is untrusted.** Its header is read by our own JPEG reader first, and one with an absurd size isn't decoded. Avalonia then decodes it at the size shown, not at full size.
- **`ScanOptions.MaxDocumentBytes`** limits each page, as now.
- **Pages aren't logged,** nor their content traced.

### D10. Tests

- **The PDF writer:** several scans, turned pages, a scan that fails part way, a page cut off.
- **The dialog,** through `Avalonia.Headless` and the fake eSCL scanner: a glass scanned three times, a feeder, a jam, busy, cancelling, the memory limit, and each thing done to a page.
- **Native AOT,** through the demo.
- **By hand:** the HP's glass and the Canon's feeder, on Windows and Linux.

### D11. Where we use it

The demo's Scan page gets **Scan with the dialog…**. Docs: a guide, "A scan dialog in Avalonia", its code in the Examples sample, the API reference, the package lists and the changelog.

### Public API, in outline

- **`ScanDialog`:** a constructor taking `IScannerCatalog`; `ScannerId`, `Options`, `MaxTotalBytes`; `ScanAsync`.
- **`ScannedPages`** and **`ScannedPage`.**
- **In `Latiprimere.Scanning`:** `ScanPdfWriter`.

### Work packages

Each is shown to the owner before the next starts.

| | What | Size |
|---|---|---|
| **SD-1** | `ScanPdfWriter` (D4) | S |
| **SD-2** | The package and its logic, without a window: scanners, settings, pages, failures (D3, D5 to D7) | L |
| **SD-3** | The window: pages, keyboard, screen readers (D3, D8) | L |
| **SD-4** | The demo, guide, sample, API review, Dutch text, Native AOT check, and scanning by hand | M |

### Suggestions, not in this ADR

- **Cropping,** and scanning only part of the glass. The scanning API can't yet scan an area away from the corner.
- **Two sides on a one-sided feeder,** such as the Canon's: the fronts, then the backs, put in order. **I'd do this first.**
- **Leaving out blank pages.**
- **One page only,** for an app that wants a photo or a card.
- **WIA and SANE,** for USB scanners.

## Questions for the owner

Answered 2026-12-30, each as recommended (owner: "Accept ADR 0099").

1. **Q1. A package of its own, with this name?** *Recommended: yes (D1). The name can't change once it's published.* **Yes.**
2. **Q2. `ScanPdfWriter` public?** *Recommended: yes (D4), as services need it too. Scanning isn't released yet, so now is the time.* **Yes.**
3. **Q3. Pages in memory, with a limit?** *Recommended: yes (D5).* **Yes.**
4. **Q4. May scanning be released before the dialog is ready?** *Recommended: yes, as it works without it.* **Yes.**

## Consequences

- **An Avalonia app can scan in a few lines,** and several sheets on the glass become one document, with or without the dialog.
- **A third package follows Avalonia's major versions.**
- **Latiprimere has more text for end users** to translate and have checked.
- **People with a USB scanner will ask why it isn't listed.**
