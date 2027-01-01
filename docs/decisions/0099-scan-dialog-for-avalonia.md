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
- **Two sides on a one-sided feeder,** such as the Canon's: the fronts, then the backs, put in order. **I'd do this first.** Proposed since in [ADR 0102](0102-both-sides-on-a-one-sided-feeder.md).
- **Leaving out blank pages.**
- **More tools for a page,** asked for by the owner on 2026-12-30: besides cropping, straightening one that went in crooked, and brightness and contrast. Accepted in [ADR 0103](0103-page-tools-in-the-scan-dialog.md), as what is cut off must not stay hidden in the file.
- **Reading the text (OCR),** asked for by the owner on 2026-12-30 as a later development: a PDF that can be searched, or plain text. It needs an ADR and a trial.
- **One page only,** for an app that wants a photo or a card.
- **WIA and SANE,** for USB scanners.

## Questions for the owner

Answered 2026-12-30, each as recommended (owner: "Accept ADR 0099").

1. **Q1. A package of its own, with this name?** *Recommended: yes (D1). The name can't change once it's published.* **Yes.**
2. **Q2. `ScanPdfWriter` public?** *Recommended: yes (D4), as services need it too. Scanning isn't released yet, so now is the time.* **Yes.**
3. **Q3. Pages in memory, with a limit?** *Recommended: yes (D5).* **Yes.**
4. **Q4. May scanning be released before the dialog is ready?** *Recommended: yes, as it works without it.* **Yes.**

## SD-1 as built

**Built** (2026-12-30): `ScanPdfWriter` in `Latiprimere.Scanning`, as D4 has it. `job.SaveAsPdfAsync` does what it did, on top of it.

What building it settled:

- **A single JPEG is added with `AddPageAsync(jpeg, resolution, rotation)`.** The rotation is `RasterRotation`, the quarter turns the library already has, rather than an enum of scanning's own.
- **A page is turned with the PDF's own page rotation,** so the JPEG is in the file byte for byte.
- **A failed scan doesn't end the PDF.** The pages before it stay, and the app can scan the rest or complete it. `SaveAsPdfAsync` still completes it itself, as the app has no hold on it there.
- **A page is only started once it has been read whole and can be used,** so one that is cut off, isn't a JPEG or is cancelled leaves nothing behind.
- **Once writing to the stream fails, the writer refuses everything after,** as part of the PDF is missing.
- **Disposing doesn't complete the PDF.** An app that stops halfway would otherwise get a file that looks whole.

## SD-2 as built

**Built** (2026-12-30): the package `Latiprimere.Scanning.Dialogs.Avalonia` with all of the dialog's logic, and no window yet. Its public types so far are `ScannedPages` and `ScannedPage`; `ScanDialog` itself comes with the window.

What building it settled:

- **The package can't be published yet.** Scanning may be released before the dialog, and a scan dialog without a dialog would help nobody. SD-3 takes `IsPackable` out, and adds the package to the API reference, the installation page and the changelog.
- **From "Feeder, else the glass", which takes the glass when the feeder is empty, only what both have is offered,** as the scanner alone knows which it will be. If they have no resolution or colour in common, the scanner is left to choose.
- **What the user wants is kept apart from what the scanner can do.** 600 dpi on the glass becomes 300 on a feeder that has no more, and comes back with the glass, or on another scanner.
- **A busy scanner is asked again every half second, 10 times,** about 5 seconds. The HP is busy for 2 after each scan.
- **The memory limit counts a page as it arrives,** so one that goes over it is never held whole. Deleting pages makes room again.
- **Closing the window during a scan stops the scanner first,** then asks about the pages. An app that cancels the dialog isn't asked, but the scanner is still stopped first.
- **With several scanners, the user chooses,** as nothing says which is nearest. The only one, or the one used last, is chosen for them.
- **`ScannedPages` lets go of its pages when disposed,** and a page used after that throws `ObjectDisposedException`.
- **Moved to `Latiprimere.Common` for both dialogs:** `Choice`, `DialogMessage`, and the list of paper sizes people use.

## SD-3 as built

**Built** (2026-12-30): the window, and the public `ScanDialog` that opens it. The package can now be published, and is in the API reference, on the installation page and in the changelog.

What building it settled:

- **The pages are at the left, the scanner and its settings at the right.** Scan becomes Scan more once there are pages, and Cancel becomes Stop during a scan.
- **No button answers to Enter from anywhere,** as that would start a scanner or end the dialog by accident. The keyboard starts on Scan, and comes back there after each scan, so sheet after sheet on the glass takes one key.
- **Keys for the chosen page:** Ctrl+L and Ctrl+R turn it (Command on a Mac), Alt+Up and Alt+Down move it, and Delete deletes it. They work only beside the pages, so Delete in a setting deletes nothing. The buttons' tips say them.
- **Closing with pages asks in the window itself,** in place of Done and Cancel, and the keyboard is on "Go back". When the app or the computer closes, nothing is asked.
- **Dragging is for the mouse and a pen.** A line shows where the page would go, the list scrolls at its edges, and Escape puts the page back. A finger scrolls the list, and has the buttons.
- **A screen reader is told each page's place and turn,** as "Page 2 of 5, turned right", also after it is moved. If a button can no longer be used, the keyboard goes to the page or to Scan, not nowhere.
- **A page is decoded off the UI thread, one at a time, no larger than it is shown,** in steps of 128 pixels, and again when the window goes to a sharper screen. The pages out of sight in the list have no picture in memory.
- **A page that can't be decoded says so, and is kept.** One that is cut short is shown as far as it goes, as the decoder doesn't say so.
- **The code that needs Avalonia is in `Views`,** beside the public `ScanDialog`, so the rest can still be shared.

### Changed after a review

A review of the branch (2026-12-30) found seven things to put right, all before the package's first release:

- **A page stored in several scans, as a progressive JPEG is, takes memory for all of it however small it is shown.** A file of 569 bytes took 1.7 GB. Such a page is now shown only up to 50 million pixels, which is A4 at 600 dpi and takes about 300 MB, and one at a time in the whole dialog. A larger one says that it can't be shown, and is kept.
- **The window opens no larger than the screen has room for,** as Avalonia only moves it there. Everything at the right but the buttons scrolls, so Scan, Done and Cancel stay in sight. The print dialog does the same, with the size worked out in one place, `DialogRoom` in `Latiprimere.Common`.
- **A key that deletes a page deletes one until it is let go of.** Avalonia doesn't say that a key is repeated, and on Linux each repeat comes with a release of its own, so a key pressed again within 50 ms counts as held.
- **The list stays where the user scrolled it** when a page arrives.
- **A setting changed while another scanner is read** goes along to that scanner.
- **A screen reader says where a scanner is** after its name, so two of one name can be told apart. The print dialog's printers have the same.
- **A message too long to show can be scrolled from the keyboard,** in the print dialog too.

## SD-4 as built

**Built** (2026-12-30): a "Scan with the dialog…" button on the demo's Scan page, the guide "A scan dialog in Avalonia" with its code in the Examples sample, and the API review ([ADR 0101](0101-api-review-scan-dialog.md)).

What building and trying it settled:

- **`ScannedPages` and `ScannedPage` can be made by an app,** so it can test what it does with the pages without a scanner.
- **A page is shown by the orientation its JPEG gives (EXIF),** as the PDF already had it. The decoder ignores it, so such a page looked turned in the dialog but not in the PDF.
- **The demo's start-up check opens the dialog,** so each platform's Native AOT build is checked with it.

**Tried on the Canon TS7500i,** on a Windows desktop: two scans from the glass, the second page turned, saved as one PDF; a scan stopped after 1.5 seconds, after which the dialog was ready again a second later; and an empty feeder, which is reported before anything moves. **The HP ENVY 5540** reported itself as stopped, and the dialog said so. Nothing could be scanned with it.

**Tried with Native AOT** on Windows: the demo and the Designer start, and the dialog on its own scans, shows, turns and saves pages, in Dutch, without trimming or AOT warnings.

**Tried on a Mac** (owner, 2027-01-01): the Canon's glass, and its feeder in two passes, from the demo.

**Not tried:** a jam, a feeder that does both sides itself, a Linux desktop, and a screen reader. The Dutch texts still have to be checked by someone fluent.

## Consequences

- **An Avalonia app can scan in a few lines,** and several sheets on the glass become one document, with or without the dialog.
- **A third package follows Avalonia's major versions.**
- **Latiprimere has more text for end users** to translate and have checked.
- **People with a USB scanner will ask why it isn't listed.**
