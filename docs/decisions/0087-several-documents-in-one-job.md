# 0087: Several documents in one job

- Status: Accepted (owner, 2026-12-24: "Recommended options are all fine"; after MD-1, "Go ahead")
- Date: 2026-12-24

## Context

[plan.md](../plan.md)'s tier 2, item 9: several documents in one job, such as a cover sheet and a PDF printed and stapled together, through IPP's Create-Job and Send-Document, and one spooler job on Windows. Owner, 2026-12-24: "let's put together a design for it ... I'd like to approach this one with a TDD approach."

**What exists today:**
- **One document per job.** `IPrinter.SubmitAsync(PrintContent, PrintOptions)` is the only way to print. Two documents are two jobs: other people's jobs can come between them, and a stapler staples each on its own.
- **IPP sends Print-Job only.** `IppPrinter.SubmitCoreAsync` prepares one document (converted to PDF, re-encoded as UTF-8, or rendered as raster, as each needs), checks the job with Validate-Job, then sends Print-Job with the document, retrying while the printer is busy ([ADR 0017](0017-retry-busy-ipp-printers.md)). Windows queues sent over IPP go the same way ([ADR 0027](0027-direct-ipp-for-windows-queues.md)).
- **SharpIppNext 5.0.3 has Create-Job, Send-Document and Close-Job** as typed requests, with `LastDocument`. Nothing new is needed from it.
- **`PrintOptions.Collate` already sends `multiple-document-handling`,** as `separate-documents-collated-copies` or `separate-documents-uncollated-copies` (ADR 0056). With one document the two mean collated and uncollated copies.
- **Windows draws each job in one GDI document:** `GdiRasterPrinter` makes one `StartDoc`, draws the pages chosen, repeats them for copies itself, and uses `ResetDC` between pages for colour ([ADR 0067](0067-reverse-orientations-and-more-colour-modes.md)). Raw data is one `StartDocPrinter` and `WritePrinter`.
- **AppSocket takes raw data only** ([ADR 0073](0073-appsocket-print-system.md)).

**What the printers captured say:**

| Printer | Create-Job, Send-Document | `multiple-document-jobs-supported` | `multiple-document-handling-supported` | `multiple-operation-time-out` |
|---|---|---|---|---|
| CUPS 2.4 (three queues) | Yes | true | the two `separate-documents-…` values | 900 s, then `process-job` |
| ippeveprinter | Yes, and Close-Job | **false** | the two `separate-documents-…` values | 60 s, then `abort-job` |
| HP ENVY 5640 | Yes | **false** | the two `separate-documents-…` values | 120 s |

So:
- **Most network printers take one document per job.** IPP Everywhere asks for Create-Job and Send-Document, but lets a printer take a single document in them. Combining documents here, into one, is the common case for direct IPP, not a fallback.
- **None lists `single-document` or `single-document-new-sheet`.** RFC 8011 says finishings apply to each document on its own under the `separate-documents-…` values. Read strictly, a CUPS job of a cover sheet and a PDF would staple each on its own, which is the opposite of the item's example. What CUPS really does with its filters and a PPD is not known: the spike checks it (MD-1).
- **A printer can give up on a job** if the next Send-Document is slow: ippeveprinter aborts the job after 60 s. Documents rendered here as they're sent are only as slow as the upload, but a slow caller's stream could be slower.
- **The test container's cupsd crashes** on Send-Document from a user with no account, under "Require user @OWNER @SYSTEM" (the 2026-12-09 audit, found with `lp`). Hold-Job and the other job operations were exempted then; Send-Document wasn't.

## Decision

Accepted 2026-12-24, every decision as recommended (owner: "Recommended options are all fine"). Q4 waits on MD-1. The owner's answers are under "Decisions taken with the owner".

### What it does

- **A list of documents, one job.** The documents print in the order given, as one job no other job comes between, with the job's options applying to all of them.
- **Each document starts on a new sheet** (Q2). A two-sided cover sheet with one page doesn't put the PDF's first page on its back.
- **Copies are whole sets, in order:** cover, PDF, cover, PDF (Q3).
- **Finishings apply to the whole set:** the cover sheet and the PDF are stapled together (Q4). Where a print system can't promise that natively, the documents are combined here into one, or the job is refused.
- **Formats may be mixed,** a JPEG cover and a PDF, say. Each document is prepared as it would be on its own: converted, re-encoded or rendered.
- **Raw data goes only with raw data** (Q6). Raw pages can't be seen, so they can't be placed beside rendered ones.
- **A job that fails part-way is cancelled,** so half a set doesn't print. The exception that stopped it is thrown, and a failed cancel is logged.
- **Checked before anything is sent:** every document's format, what each needs converting to, and the job's options. Each PDF is opened just before it is sent, as now, so not every document is held open at once ([ADR 0060](0060-announced-names-and-pdf-memory.md)).

### Public API

A sketch, for the API review in MD-2:

```csharp
namespace Latiprimere;

public interface IPrinter
{
	// New, with a default implementation: one document goes to SubmitAsync(PrintContent, ...), more are refused
	Task<IPrintJob> SubmitAsync(IReadOnlyList<PrintContent> documents, PrintOptions options, CancellationToken cancellationToken = default);
}

public sealed record PrinterCapabilities
{
	// New: whether several documents can go in one job, natively or combined here; null where it can't be told
	public bool? SupportsMultipleDocuments { get; init; }
}
```

- **The default implementation** forwards a list of one and throws `NotSupportedException` for more, so an `IPrinter` written elsewhere keeps compiling and says plainly that it can't.
- **`CatalogPrinter`** forwards it, under one span with the number of documents as a tag.
- **No per-document settings** (Q1). The job's options apply to every document. A `PrintDocument` type, with a name or page ranges of its own, can come later as another overload, if it is asked for.
- **`PrintOptions.Collate`** keeps its meaning for one document. With several, see Q3.

### Errors

| Case | Thrown |
|---|---|
| No documents, or a null one | `ArgumentException` (`ArgumentNullException` for null) |
| The same `PrintContent`, or the same stream, twice | `ArgumentException`: it would be read twice |
| Raw data with other formats | `NotSupportedException` |
| `PageRanges` or `Booklet` with more than one document (Q7) | `NotSupportedException` |
| `Collate = false` with more than one document (Q3) | `NotSupportedException` |
| A printer or print system that can't, natively or combined | `NotSupportedException`, naming the printer and why |
| A failure part-way | The failure's own exception, once the job is cancelled |

### Direct IPP and CUPS (`IppPrinter`)

Chosen in this order:

1. **Natively,** where the printer lists Create-Job and Send-Document and says `multiple-document-jobs-supported` is true, and the set's finishings are known to apply to the whole set (MD-1, Q4):
   - Validate-Job once for each format the documents go as, so a refusal comes before anything is sent;
   - Create-Job with the job's attributes, retried while the printer is busy: it carries no document, so retrying costs nothing;
   - Send-Document for each, with its `document-format`, and `last-document` true on the last only. A busy printer is sent the document again, from its start, where it can be;
   - Cancel-Job if any of these fails after Create-Job.
2. **Combined here into one document, sent by Print-Job,** where the printer takes one document per job (the HP, ippeveprinter, most network printers):
   - **as one raster document,** where the printer takes a raster format. PWG Raster, Apple Raster and PCLm are streams of pages, so each document's pages are rendered in turn into one stream, with a blank side where the next document must start on a new sheet. A new `IppJobDocument` takes several `IRasterDocument`s;
   - **raw data** goes one document after another in the same upload (Q6);
   - **a printer that takes PDF and no raster** is refused for now (Q5).
3. **Otherwise refused,** with the reason.

`IIppClient` gains `CreateJobAsync` and `SendDocumentAsync`, with vendor attributes added to Create-Job as they are to Print-Job; the existing `CancelJobAsync` cancels a job that fails part-way. The PIN, accounts and banner pages go on Create-Job (ADR 0084), and the document password on its Send-Document only, as it goes with the document now.

### Windows (`WindowsPrinter`)

- **Through the queue's IPP printer** only if every document could go that way on its own, and then the whole job goes, by the rules above. Otherwise the whole job goes through the driver. A job is never split between the two.
- **Through the driver, one GDI document:** one `StartDoc`, each document's pages drawn in turn, and one `EndDoc`. Images and text are laid out as PDFs first, as now. A document whose orientation differs from the one before is given its own by `ResetDC` between pages, as colour is. A blank page goes where the next document must start on a new sheet, when the job is two-sided. Copies repeat the whole set, as Latiprimere already repeats pages for copies itself.
- **Raw data:** one `StartDocPrinter`, a `WritePrinter` for each document, and one `EndDocPrinter`.
- **`OutputFile`** works as for one document. Microsoft Print to PDF writes one PDF with every document in it, which the end-to-end tests read.
- **A failure part-way** ends the GDI document with `AbortDoc`, which deletes the spooler job.
- `GdiPrintRequest` takes a list of documents, each with its pages and orientation, in place of one. It is internal.

### AppSocket

Raw documents are sent one after another on one connection (Q6). Port 9100 has no jobs of its own, so this is one job only as far as the printer reads it as one.

### Testing, test first

Each work package after the spike is built test first: a failing test for one behaviour, the least code to pass it, then tidying with the tests green. New members are added first as stubs that throw `NotImplementedException`, with their `PublicAPI.Unshipped.txt` lines, so the first tests compile and fail for the right reason. The spike isn't built this way: its code is thrown away, and what it finds becomes test cases.

- **Abstractions** (`Latiprimere.Abstractions.Tests`): the default member forwards one document, refuses two with `NotSupportedException`, refuses none and null.
- **IPP, with `FakeIppClient`,** which learns to record Create-Job, Send-Document and Cancel-Job and to fail any of them:
  - Create-Job, then Send-Document for each in order, `last-document` on the last only;
  - Validate-Job once for each format;
  - vendor attributes, PIN and banner pages on Create-Job; a PDF's password on its Send-Document only;
  - busy on Create-Job retried; a failed Send-Document cancels the job and throws its failure;
  - a printer with `multiple-document-jobs-supported` false and a raster format: one Print-Job whose raster has every page in order, and a blank side before a document that would start on a back;
  - the same printer with PDF only: refused before anything is sent;
  - raw and PDF together: refused before anything is sent.
- **The scripted printer** (`Latiprimere.FakeIppPrinter`) answers Create-Job, Send-Document and Close-Job, keeps each job's documents, and can be told to take one document per job or to give up after a time out. The harness scenarios run against it.
- **CUPS integration,** in the container: two documents to the `cups-pdf` queue give one job, completed, and what cups-pdf writes holds both; to the `Raw` queue, both documents' bytes in order. These run in CI as the CUPS tests do.
- **Windows, with `FakeGdiPrinter` and `FakeWinSpool`:** one GDI document with every document's pages in order; a blank page for two-sided jobs; sets repeated for copies; a `ResetDC` where the orientation changes; one raw spooler job with each document written in turn; the IPP route taken for the whole job or not at all; `AbortDoc` on a failure part-way.
- **Windows end to end:** two documents to Microsoft Print to PDF with `OutputFile` give one PDF with every page in order.
- **On paper** (Q8): a one-page cover and a three-page PDF, two-sided, on the HP: the PDF starts on a new sheet. Done 2026-12-24 with the CLI's `print`, `mixed-1-page.pdf` then `three-pages.pdf` with `--duplex long`. Owner: "The HP printed it correctly, three sheets as expected": the cover with a blank back, then the three pages on two sheets.

### Work packages

| # | What | Done when |
|---|---|---|
| MD-1 | Spike. In the container: Create-Job and Send-Document to CUPS's queues through SharpIppNext, the cupsd crash on Send-Document and its fix in `cupsd.conf`, what cups-pdf and the `Raw` queue write for two documents, and what CUPS does with `finishings` and `sides` across them (from the captured backend output); ippeveprinter's answer to a second document, and its time out. On Windows: `ResetDC` changing orientation between pages mid-job, on Microsoft Print to PDF and the HP's driver, and several `WritePrinter` calls in one raw job | Done 2026-12-24: see "What the spike found". The Windows checks weren't needed once Q10's design was proposed |
| MD-2 | The API: the `IPrinter` overload and its default, `PrinterCapabilities.SupportsMultipleDocuments`, `IPdfCombiner` and `PdfCombineOptions`, the argument checks, `CatalogPrinter`, and the API review | Done 2026-12-24 (rearranged by Q12). The API review is below |
| MD-3 | The PDFium combiner: `PdfiumRasterizer.Combine` | Done 2026-12-24: 13 tests, red against a stub first |
| MD-4 | The combined path in `IppPrinter`, CUPS and `WindowsPrinter`, the refusals and the capability | Done 2026-12-24: 16 IPP and 10 Windows tests, red against stubs first; the CUPS-PDF and Microsoft Print to PDF scenarios pass |
| MD-5 | Raw data: on IPP, CUPS, Windows and AppSocket | Done 2026-12-24: Create-Job and Send-Document on IPP and CUPS where the printer takes several documents, one upload elsewhere (Q13, reversed) |
| MD-6 | The CLI (several files to `print`), the guide, the example, harness scenarios, the API reference and the changelog. Then the HP on paper | Done 2026-12-24 |

None of this breaks the API: the overload and the capability are new, and one document prints as it does today.

## Options considered

- **A job to add documents to,** `IPrinter.CreateJobAsync` giving something with `AddDocumentAsync` and `CloseAsync`, as Create-Job and Send-Document work. It lets documents be made while the job is open. But the Windows driver route would hold a device context open across the caller's awaits; a printer gives up on a job left open past its time out; and combining documents into one for the many printers that take one per job needs them all known before Print-Job. Rejected for now: a list given at once covers the examples, and this can be added later over the same code.
- **A combined `PrintContent`,** made by `PrintContent.Combine(...)`: no new `IPrinter` member, but a `DocumentFormat` for "several", which every print system and the preview would have to understand, and a `Format` that says nothing. Rejected.
- **Combining every job here into one document,** even for printers that take several: one path for all. But CUPS's filters treat each document as its own, which is what a CUPS queue's driver expects, and combining a PDF needs a PDF merger Latiprimere doesn't have. Rejected; kept for one-document printers.
- **Combining PDFs with PDFium** (`FPDF_ImportPages` and `FPDF_SaveAsCopy`), for printers that take PDF and no raster. Possible, as `Latiprimere.Rendering.Pdfium` already loads PDFium, but a new abstraction beside `IPdfRasterizer`. Left for later (Q5).

## Decisions taken with the owner

1. **The API:** an overload, `SubmitAsync(IReadOnlyList<PrintContent>, PrintOptions)`, with no settings of each document's own? *Recommended: yes.* It's the smallest addition, and a `PrintDocument` type can come later if a name or page ranges for each document are asked for.
   **Owner, 2026-12-24: "Recommended options are all fine".**
2. **A new sheet for each document,** always, with no option to run one into the next? *Recommended: always.* It's what a cover sheet needs, and Windows and the raster path can promise it. An option can come later.
   **Owner, 2026-12-24: "Recommended options are all fine".**
3. **Copies and collation:** copies as whole sets, and `Collate = false` refused with several documents? *Recommended: yes.* Uncollated would mean each document's copies together (cover, cover, PDF, PDF), which separates what the job was for. The alternative is to send IPP's `separate-documents-uncollated-copies` and do the same on Windows.
   **Owner, 2026-12-24: "Recommended options are all fine".**
4. **Stapling the set where CUPS may staple each document:** if MD-1 finds CUPS applies finishings to each document on its own, should a job with finishings to CUPS be combined here into one document, or refused? *Recommended: combined, where the queue takes raster or the documents can go as one; refused otherwise.* To be answered after MD-1.
   **Owner, 2026-12-24: "Recommended options are all fine". Combined or refused, by what MD-1 finds.** **Answered by MD-1:** CUPS staples, and copies, each document on its own, so a set to CUPS must be combined. See Q10.
5. **Printers that take PDF and no raster, and one document per job:** refuse for now, and leave combining PDFs with PDFium for later? *Recommended: refuse for now.* None of the printers captured is like this: the HP and ippeveprinter take raster.
   **Owner, 2026-12-24: "Recommended options are all fine".** **Reopened by MD-1:** combining PDFs is what makes CUPS print sets. See Q10.
6. **Raw data:** several raw documents allowed: Send-Document for each where the printer takes several, one upload where it takes one, one spooler job, and one AppSocket connection; and raw mixed with other formats refused? *Recommended: yes.* ZPL and ESC/POS labels are often sent as several pieces.
   **Owner, 2026-12-24: "Recommended options are all fine".**
7. **Page ranges and booklets** refused with several documents for now, and pages per sheet applied to each document on its own? *Recommended: yes.* Page ranges across documents are ambiguous, and a booklet of a cover and a PDF needs layout of its own.
   **Owner, 2026-12-24: "Recommended options are all fine".**
8. **On paper:** the HP for the two-sided check. Is there a printer with a stapler to try finishings on? *Without one, stapling is recorded as untried, and the spike's captured CUPS output is the only check.*
   **Owner, 2026-12-24: "I don't have a printer, or access to a printer that can do this. We'll have to record it as untried." Stapling on paper is untried; the HP checks two-sided printing.**
9. **Order:** start MD-1 now on `feature/multiple-docs-in-one-job`? It's branched from `feature/kerberos-authentication`, so it carries that work until it's merged, and the spike needs Docker running.
   **Owner, 2026-12-24: "Docker is running. Proceed on the branch."**

## Consequences

- **A cover sheet and a document print together,** with no job between them, stapled as a set where the printer staples, on every print system Latiprimere has.
- **One new `IPrinter` member and one capability,** both additive, with a default implementation.
- **Most network printers get a combined document,** rendered as raster here, so a set of PDFs to them is rendered here, not by the printer, even where the printer would take each PDF on its own. This is slower and larger on the wire than Print-Job for each, which callers who don't need one job can still use.
- **The test container's `cupsd.conf` changes** to exempt Send-Document, as Hold-Job was.
- **Not covered:** documents added to an open job; settings of each document's own; PDFs combined for PDF-only printers; page ranges and booklets across documents; and, unless a printer is found, stapling on paper.

## What the spike found (MD-1, 2026-12-24)

Tried with `ipptool` in the virtual printers' container, whose `cups-daemon` is now 2.4.2-3+deb12u11, against throwaway queues and a second ippeveprinter that kept its files. Two documents each time: a one-page PDF and `three-pages.pdf`, or `text-2-pages.txt` and `three-pages.pdf`.

**Create-Job and Send-Document work with CUPS,** and give one job with `number-of-documents` 2. **The crash is gone in deb12u11:** a job created and sent as `nosuchuser` didn't take cupsd down. But cupsd mapped the user to `root` or `remroot`, as `ipptool` ran as root in the container, so the case the audit found wasn't truly tried. The CUPS integration tests, which send the host's user name, will try it.

**A raw queue joins the documents.** The backend ran once and got both documents, one after the other, unchanged: 1,319 bytes of text, then the 6,878-byte PDF.

**A queue with a PPD prints each document as a job of its own.** On a queue with the container's HP Color LaserJet CM3530 PDF PPD, which writes its settings as PJL, with `sides=two-sided-long-edge`, `copies=2` and the PPD's `stapleoption=one`:
- `pdftopdf` ran once for each document, and the backend got two PDFs;
- each was wrapped in its own `@PJL JOB` … `@PJL EOJ`, each with `@PJL SET STAPLEOPTION=ONE`. A stapler would staple the cover sheet on its own, then the PDF;
- copies were made inside each document: the one-page PDF came out as 4 pages (the page and a blank back, twice) and the three-page one as 8. So two copies print cover, cover, PDF, PDF, not two sets;
- `multiple-document-handling` changed nothing. `separate-documents-collated-copies` and `single-document-new-sheet`, which CUPS doesn't list but accepted and kept on the job, gave exactly the same output;
- each document did start on a new sheet, as `pdftopdf` padded it to an even count.

**A driverless queue to a printer that takes one document sends a broken one.** CUPS's `everywhere` queue in front of an ippeveprinter that keeps its files sent one job, by Create-Job and a single Send-Document: a 6,202-byte file holding both PDFs one after the other, two `%PDF-` headers and two `%%EOF`s. A PDF reader starts from the end, so a printer would most likely print the three-page PDF and drop the cover sheet, or refuse the file. CUPS lists `multiple-document-jobs-supported` true for that queue all the same, so Latiprimere can't tell from the queue.

**ippeveprinter refuses a second document** with `server-error-multiple-document-jobs-not-supported` ("Multiple document jobs are not supported."), after taking the first. The job is left with one document.

**PDFium can combine PDFs.** The PDFium Latiprimere loads exports `FPDF_CreateNewDocument`, `FPDF_ImportPagesByIndex`, `FPDFPage_New` and `FPDF_SaveAsCopy`: a new document, pages from others, a blank page, and the result written out.

**On Windows, one PDF with pages of mixed orientations** already prints: the driver's page takes the first page's orientation, and each page is laid out on it as now. A combined PDF is printed as any other PDF is.

### What this means

- **CUPS can't print a set natively.** Copies and finishings both apply to each document on its own, whatever is asked. The design's promise of whole sets, stapled together, holds on CUPS only if the documents reach it as one.
- **On CUPS, sending documents natively can lose a document,** where a driverless queue's printer takes one. Latiprimere can't tell those queues apart.
- **Most network printers take one document anyway.** So for every IPP path, combining into one document here is the way that keeps the promise. Combining as one PDF is better than as raster: CUPS, a PDF printer and a raster printer all take it, it stays vector, and it then goes through `SubmitAsync`'s existing path, which renders it as raster for a printer that needs that.

### Proposed after MD-1: one combined PDF

1. **Every job of more than one rendered document is combined here into one PDF,** then printed as one document by the existing path, on every print system:
   - images and text are laid out as PDFs first, as now;
   - each PDF is opened with its password, if it has one, and its pages imported into a new document;
   - a blank page goes after a document with an odd number of pages when the job is two-sided, so the next starts on a new sheet;
   - the result is written to a stream, then sent as `SubmitAsync(PrintContent.FromPdf(...))` would send it, so copies, collation, finishings, raster, Windows, the IPP route and everything else are as for one PDF. The printer makes the copies, as whole sets, and staples the set.
2. **Raw data goes natively where it can,** as Q6 has it: Create-Job and a Send-Document for each where the printer lists Create-Job, Send-Document and `multiple-document-jobs-supported` true, CUPS's raw queues included; otherwise in one upload by Print-Job. On Windows, a `WritePrinter` for each document in one spooler job; on AppSocket, one connection.
3. **Rendered documents never go by Create-Job and Send-Document,** for now. No printer has been found that lists `single-document-new-sheet`, and CUPS, which takes several, can't make sets of them. It can be added later, for a printer that lists it, behind the same API.
4. **A new abstraction in `Latiprimere.Abstractions.Rendering`,** say `IPdfCombiner`, implemented by `PdfiumRasterizer` (or a sibling type in the same package) and found through the print system's options as `IPdfRasterizer` is. Without PDFium, a job of several rendered documents is refused with `NotSupportedException`, as a PDF to a printer that needs raster is now. The combined PDF counts against `PdfiumOptions`' memory limits ([ADR 0060](0060-announced-names-and-pdf-memory.md)).
5. **Copies of raw data** are copies of the set where it goes in one upload or one spooler job: the documents are sent again, which needs streams that can seek, as raw copies on Windows already do.

Questions this raises:

10. **One combined PDF for every job of rendered documents,** natively only for raw data, in place of Create-Job and Send-Document for rendered documents and the raster combining in MD-4? *Recommended: yes.* It's the only route found that prints sets, stapled together, on CUPS, and it serves one-document printers and Windows with one piece of code. It brings back what Q5 left for later. Create-Job and Send-Document stay, for raw data.
   **Owner, 2026-12-24: "Go ahead".**
11. **The combiner as a new public interface** beside `IPdfRasterizer`, implemented by the PDFium package, with jobs of several rendered documents refused without it? *Recommended: yes,* settled in MD-2's API review.
   **Owner, 2026-12-24: "Go ahead".**
12. **The work packages, rearranged:** MD-2 the API and the combiner's interface; MD-3 the PDFium combiner; MD-4 the combined path in `IppPrinter`, `WindowsPrinter` and the catalog; MD-5 raw data, natively by Create-Job and Send-Document, in one upload, through the spooler and AppSocket; MD-6 as before. *Recommended: yes.*
   **Owner, 2026-12-24: "Go ahead".**

## What building found (MD-2, the overload, 2026-12-24)

Built test first: `MultipleDocumentDefaultsTests` failed against a stub, then passed.

- **The list overload takes no optional token.** The public API analyzer refuses two overloads with optional parameters (RS0026), as it did for `PrintPreview.OpenAsync` ([ADR 0074](0074-preview-without-a-ui-framework.md)). So it is `SubmitAsync(IReadOnlyList<PrintContent>, PrintOptions, CancellationToken)`, with the token required. The shipped `SubmitAsync` keeps its optional token, and suppresses RS0027, which fires as the two have as many parameters, with a justification, as the print system factories do.
- **Seven crefs to `IPrinter.SubmitAsync` were ambiguous,** and failed the build (CS0419). Each now names the one-document overload's parameters. So did `DocumentationIdsTests`, which looked the method up by its name alone.
- **The checks every print system shares,** `DocumentListChecks.Check`, are in a new `Jobs` area of `Latiprimere.Common`, linked by Abstractions, with their messages. The ones for the print systems will link it too. Two documents are the same if they read the same stream, which covers the same `PrintContent` twice.
- **`PrinterCapabilities.SupportsMultipleDocuments`** is added, null until a print system fills it in.

## What building found (MD-3 to MD-6, 2026-12-24)

Built test first: each package's tests failed against a stub that threw `NotImplementedException`, then passed. Two of the tests only failed for a missing member, the combiner on CUPS's context and the stream that joins raw documents, as test and code were written together.

- **`PdfiumRasterizer.Combine`** opens every PDF first, within `PdfiumOptions`' limits for one document and for all of them together, so a PDF that can't be read fails before anything is written. The result is put together in memory and then copied out, so a failure writes nothing and a slow stream doesn't hold PDFium's lock. `FPDF_SaveAsCopy` writes through a callback, `[UnmanagedCallersOnly]` and cdecl, with its length as a C `unsigned long` (`CULong`), 32 bits on Windows and 64 elsewhere. A password-protected PDF's pages are imported without its password.
- **The blank pages** make each document but the last up to a multiple of `PdfCombineOptions.PageMultiple`: pages per sheet, twice that when two-sided. Two-sided is what the job asks, or, where it leaves it to the printer, what the printer does by default: `sides-default` on IPP and CUPS, the driver's `dmDuplex` on Windows. A blank page is the size of the document's last page.
- **Images and text** are laid out on the paper they'd print on alone, in their own shape. The job's `Orientation` then applies to the combined PDF as to any PDF.
- **CUPS has no rasteriser,** as it renders for itself, so it found no combiner: the CUPS-PDF scenario failed with `NotSupportedException` until it had one. Giving CUPS a rasteriser would also turn on Latiprimere's own raster and page placing for its queues, so `IppPrintContext` has a separate `PdfCombiner`, which `AddLatiprimereCups` takes from a registered `IPdfRasterizer` that combines. `CupsPrintSystemFactory.Create(CupsOptions?, IPdfCombiner?, ILoggerFactory?)` takes one without dependency injection (Q14).
- **Raw data goes natively where it can:** by Create-Job and a Send-Document for each, `last-document` on the last, where the printer lists both operations and says `multiple-document-jobs-supported` is true, which `IppPrinter` asks at submit time, CUPS's queues included. Elsewhere it goes in one upload: one Print-Job, one raw job on Windows, one connection on AppSocket, through a stream that reads the documents one after another (`ConcatenatedStream`, in Common's `Jobs`). That stream can seek when every document can, so a busy printer's retry, and each copy on Windows, read the set again: copies are whole sets. Q13 first left the native route for later, and was reversed the same day.
- **The native route** keeps everything Print-Job has: the checks, Validate-Job, and the PIN, accounts, banner pages and vendor attributes, which go on Create-Job. Create-Job is retried while the printer is busy, as it carries no document; a Send-Document is sent again from its document's start, where the stream can seek. If a Send-Document fails or the caller cancels, Latiprimere sends Cancel-Job, with no token, so half a set doesn't print, nor a job wait for its last document; a failure to cancel is logged, and the first failure thrown. A printer whose attributes can't be read is sent one Print-Job. Windows' IPP route still sends one Print-Job, as `WindowsPrinter` joins raw documents itself.
- **The CUPS crash on Send-Document doesn't happen in deb12u11.** A new integration test sends two raw documents to the `Raw` queue as the host's user, who has no account in the container, under the stock `Require user @OWNER @SYSTEM` on Send-Document: cupsd stays up, and the backend is given both documents back to back. That test found a bug in the container's `capture` backend, which read `/dev/stdin` by name: for a job of several documents cupsd gives the backend a pipe that `lp` can't open again by name, so the backend failed and CUPS held the job. It now reads its standard input as it is. The spike's own backend didn't have the bug.
- **The exemption from that rule is gone.** Cancel-Job, Hold-Job, Release-Job, Restart-Job and Set-Job-Attributes were exempted for deb12u10's crash (ADR 0077). Owner, 2026-12-24: "Try the exempted CUPS operations on deb12u11 too", then "Restore it". With the stock rule put back in the running container:
  - inside it, as `nobody`, so CUPS's local root certificate didn't sign the requests in as root, a job's owner with no account held, reprioritised, released, cancelled and restarted their job, and another user with no account was refused each with `Unauthorized`;
  - from Windows, the 125 CUPS tests passed, cancelling, restarting and releasing jobs as the host's user.

  - CUPS-Authenticate-Job (owner: "Try CUPS-Authenticate-Job with a queue that holds for authentication"), on a throwaway queue with `auth-info-required` `username,password` whose backend always exits with status 2, so CUPS held the job for authentication: as `nobody`, another user with no account was refused with `client-error-not-authenticated`, and the job's owner with no account was accepted, the job released and its backend run again. Asked of a job that isn't held for authentication, cupsd answers `client-error-not-possible` before it checks the rule.

  cupsd stayed up throughout. `cupsd.conf` now has CUPS's stock default policy, and the Dockerfile stops the build for a `cups-daemon` older than deb12u11, as CI's cached layers could hold one.
- **The scripted printer** can be told to take several documents (`FakePrinterBehaviour.SupportsMultipleDocuments`, off by default, as most network printers are): it then lists Create-Job and Send-Document and prints a created job once its last document has come. The scenario `ipp.submission.several-raw-documents` sends two raw documents to one that takes several and to one that doesn't, and passes. Owner, 2026-12-24: "Add the scripted printer's Send-Document time out and Close-Job":
  - **The time out:** `FakePrinterBehaviour.MultipleOperationTimeOut`, a minute by default as ippeveprinter's, listed as `multiple-operation-time-out` with `multiple-operation-time-out-action` `abort-job`. A job made by Create-Job and left waiting for its next document longer than that, counted from Create-Job or its last Send-Document to when the next request has fully arrived, is aborted, and a late Send-Document is refused with `client-error-not-possible`. Scenario `ipp.submission.send-document-time-out`, with a 1-second time out and a second document whose stream waits 3 seconds: the submission fails with that status, and the job ends aborted. Latiprimere's Cancel-Job then finds the job ended, which is logged. The caller was told only "rejected the request with IPP status 'ClientErrorNotPossible'". Owner: "Make it say so". A Send-Document refused with `client-error-not-possible` is now thrown as a `PrintException` that names the document ("document 2 of 2"), says the job had ended, most likely because the printer stopped waiting past its `multiple-operation-time-out`, and keeps the printer's status and its exception as the inner one. Two tests, red first, and the scenario show it.
  - **Close-Job:** listed among the operations, it ends a created job's documents, as a last `last-document` would, and the job prints; one already ended is refused with `client-error-not-possible`, an unknown one with `client-error-not-found`. Latiprimere sends no Close-Job, as its last Send-Document says it is the last. Scenario `ipp.submission.close-job` sends the operations straight to the printer.
  - Both scenarios failed before the printer had either, then passed.
- **Copies of raw documents sent separately** (found in review): two raw documents with two copies, sent to the container's Raw queue as one CUPS job, reached the backend as `A A B B`, not whole sets. Asking with `multiple-document-handling` `separate-documents-collated-copies`, `collate=true` or `single-document` changed nothing: CUPS runs each of a job's documents through its own `gziptoany` filter, which makes that document's copies before the next starts, while one document goes straight to the backend with the copies count. Owner: "One upload for copies". Several raw documents go by Create-Job and Send-Document only when one copy is asked for; with more they go in one upload, so the copies are of the whole set. Unit tests, the `ipp.submission.several-raw-documents` scenario and a CUPS integration test (the backend gets the set once) cover it; the unit tests failed first.
  - **On a Mac** (found by CI, 2026-12-25): the integration test failed on macOS, where the `Raw` queue goes through CUPS's own `socket` backend to the capture server. That backend makes a raw job's copies itself, so it sent `A B A B` on one connection, where the test looked for the set once, as the container's `capture` backend writes it. The output was right: whole sets, in order. The test now expects the set twice on a Mac and once in the container, and the Mac printers' README says why.
- **The scenarios:** `cups.output.several-documents` (a one-page and a three-page PDF, two-sided, come out of CUPS-PDF as five pages, the second blank) and `windows.output.several-documents` (a text cover and a three-page PDF come out of Microsoft Print to PDF as one file of four pages) pass.
- **The CLI's `print`** takes the files before its options; `preview` and `print-template` still take one. The demo's Print tab has **Add to job**: each document is captured as it is set up, a file opened only when the job prints, and Print sends the list as one job; the preview still shows the document being set up. A printer whose capabilities say it takes one document a job can't be added to.

### API review (MD-2)

- `SubmitAsync(IReadOnlyList<PrintContent>, PrintOptions, CancellationToken)`: a list, not `params`, as documents are opened streams the caller disposes; the token is required (RS0026). A default implementation keeps custom `IPrinter`s compiling: a list of one goes to the one-document overload, more are refused.
- `IPdfCombiner.Combine(IReadOnlyList<PrintContent>, Stream, PdfCombineOptions?)` gives the page count, takes `PrintContent` so a password goes with its PDF, and refuses a document that isn't a PDF with `ArgumentException`, before reading anything. `PdfCombineOptions` is a sealed record with `Default`, like the other options, so a setting can be added later.
- `PrinterCapabilities.SupportsMultipleDocuments` is true where a combiner is registered, and on AppSocket. Raw data goes in one job on every print system that takes it, combiner or not, which its remarks say.

### Questions

13. **Create-Job and Send-Document for raw data:** build them, as Q10 kept them, or leave raw data in one upload? *Recommended: leave it in one upload.* The spike found CUPS's raw queue gives its backend the same bytes either way, one upload works on every printer, and native sending would add `IIppClient` members, cancelling a half-sent job, and the scripted printer's support, for no change on paper that has been found. It can be added later behind the same API.
   **Owner, 2026-12-24: "Go as recommended".** Then, later the same day: **"Let's just do Create-Job and Send-Document now. Might as well."** Built as above.
14. **`CupsPrintSystemFactory.Create` with a combiner:** add an overload, `Create(CupsOptions?, IPdfCombiner?, ILoggerFactory?)`, so an application without dependency injection can print several rendered documents to CUPS? *Recommended: yes,* as the network and Windows factories take a rasteriser.
   **Owner, 2026-12-24: "Go as recommended".**
