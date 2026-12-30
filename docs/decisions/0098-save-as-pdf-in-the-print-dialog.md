# 0098: Save as PDF in the print dialog

- Status: Accepted
- Date: 2026-12-30

## Context

[ADR 0096](0096-print-dialog-for-avalonia.md) suggests **Save as PDF** in the print dialog. Owner, 2026-12-30: "Let's do the Save as PDF in the print dialog first". This ADR first put it in the list of printers, as browsers do. The owner asked for a button in the footer instead, which is easier to find among many printers, and then for a split button: a click for a standard PDF, and a menu with "Save with selected print settings".

**Why it's needed:**
- **Linux often has no printer that makes a PDF,** and a computer without any printer can't use the dialog at all.
- **Windows has Microsoft Print to PDF,** but Latiprimere sends it pictures of the pages by default ([ADR 0009](0009-windows-pdf-printing.md)), so the text in the file can't be searched or copied.

**What exists:**
- **Images and text become a PDF** in `DocumentConverter`, internal to `Latiprimere.Ipp`. [ADR 0074](0074-preview-without-a-ui-framework.md) (D2) kept it internal.
- **Where a page goes** on its paper, several to a sheet or in a booklet, is worked out there too, for printing and the preview. It is then drawn as pixels.
- **The dialog isn't released,** so its API can still change freely.

**Tried 2026-12-30,** in throwaway code, with a small PDF written for it: PDFium putting two of its pages side by side on a landscape A4 page, without drawing them as pictures.

| Kept | Lost |
|---|---|
| Text, as text | Links |
| What is filled in on a form, as part of the page | The form itself |
| | Bookmarks, title and author |
| | The tags screen readers use, and the document's language |

**Grey works too,** without pictures: a white area laid over the page, blended so that only the colour is taken away. The colours are still in the file underneath.

## Decision

Accepted 2026-12-30, with every question as recommended (owner: "Accept and start SP-1").

### D1. A split button in the footer

- **"Save as PDF…"** is at the left of the footer, away from Print and Cancel. Enter still prints.
- **Its menu has "Save with selected print settings…".**
- **Avalonia's own `SplitButton`,** which follows the app's theme.

### D2. What each one saves

| The document | Save as PDF | With selected print settings |
|---|---|---|
| A PDF | **The app's PDF, byte for byte:** links, bookmarks, a signature and a password all stay | Its pages as the preview shows them, with the losses above |
| An image or text | Every page, on the paper chosen, with the usual margins | The same as the preview |
| A document the app makes (`PrintSource.Create`) | What the app makes for the paper chosen | Its pages as the preview shows them |
| Raw data, such as ZPL | No button | No button |

- **Save as PDF ignores the settings,** the pages typed included (Q1). Only the paper counts, and only where the document has none of its own.
- **With selected print settings applies** pages, paper, orientation, pages per sheet, booklet, borderless, scaling and grey. Pages that won't print are left out.
- **It leaves out what only a printer can do:** copies, two-sided, tray, paper type, quality, staples, a PIN and the driver's own settings. A two-sided job is saved as one page for each side.
- **Black and white without greys is saved in grey,** as taking the greys out would take pictures of the pages.
- **Text is in Courier, which isn't embedded,** as when printing. PDF viewers have it or a likeness.

### D3. When each can be used

- **Save as PDF needs no printer and no PDFium.** It works as soon as the dialog opens, and with no printer at all. The paper is then the app's, else A4, or Letter in the countries that use it.
- **With selected print settings needs a printer,** as the settings, margins and preview are that printer's, and it needs PDFium. Without either, it is greyed out.
- **It is greyed out for a PDF with a password too:** the new file would have no password, and the user might not notice.
- **A setting typed wrong** is pointed out first, as when printing, but only one that is applied.

### D4. Saving

- **The system's own save window** asks where, through Avalonia's `IStorageProvider`, and asks before replacing a file. The name suggested is the job's, without characters a file name can't have.
- **The PDF is made whole before the file is opened,** so a document that can't be made leaves the old file as it was. A disk that fills up while the file is written can still spoil it, and the dialog says so.
- **The dialog closes once the file is saved,** as after printing. Cancelling the save window goes back to the dialog, and a failure is shown there.
- **Where the system has no save window,** there is no button.

### D5. What the app gets (Q2)

`PrintAsync` gives an `IPrintJob`, as for a printer, so an app that follows its jobs needs no change. It is `Completed` from the start, and can't be cancelled.

```csharp
IPrintJob? job = await dialog.PrintAsync(window, source, cancellationToken);

if (job?.GetFeature<SavedPdf>() is SavedPdf saved)
{
	this.Status = $"Saved as {saved.FileName}";
}
```

- **`SavedPdf`** has `FileName`, and `LocalPath`, which is `null` where the system gives an app no path, as in a sandbox.
- **Its `PrinterId` isn't in the catalog,** so an app that looks the printer up again won't find it. The guide says so.
- *Alternative:* `PrintAsync` gives a result with either a job or a file. It can't be overlooked, but every app has to unwrap it, also those that turn this off.

### D6. When it is offered (Q3)

- **On by default, with `OffersSaveAsPdf` to turn it off,** as `OffersPrinterSettings` is. An app turns it off if its documents shouldn't leave as files, or if it insists on settings the user mustn't get round, such as only some of the pages. A user with a PDF printer can still make a file.
- **Only in `PrintAsync`.** `ChooseAsync` gives a printer for the app to use, often by its ID, as the outbox does.

### D7. Where the code goes

- **The file is made in `Latiprimere.Preview`,** which already has the layout and the rasteriser. It stays internal, and the dialog package is let in, as `Latiprimere.Ipp` lets in `Latiprimere.Preview`. A dialog for WPF can then use it too.
- **The layout is the one printing uses,** so the file can't drift from the preview.
- **PDFium is reached through a new public interface,** `IPdfComposer` in `Latiprimere.Abstractions`, beside `IPdfCombiner`: it writes new pages, each with pages of a PDF placed on it. `PdfiumRasterizer` implements it. It has to be public, as `Latiprimere.Preview` doesn't reference the PDFium package.
- **No public "make a PDF of this" for apps without a dialog,** as ADR 0074 decided: `Latiprimere.Documents` is for that.

### D8. Remembering

`PrinterId` and the settings are remembered as after printing. The folder is left to the system's save window.

### D9. Language and accessibility

A few new texts, in English and Dutch. The Dutch goes to the same checker as the rest, before release. The menu can be opened and used from the keyboard, and a screen reader says why its entry is greyed out. The footer is checked in Dutch at the narrowest window.

### D10. Tests

- **Save as PDF:** a PDF the same byte for byte, with and without a password; images and text; no printer; no PDFium.
- **With print settings:** each setting alone, and pages per sheet with grey and page ranges. The file is drawn and compared with the preview, and its text read back.
- **The dialog:** what is offered for each kind of document; cancelling the save window; a file that can't be written; an old file left alone when the document fails.
- **Native AOT,** through the demo and the Designer.
- **By hand:** saving on Windows and Linux, and opening a grey file in several PDF viewers, as each blends for itself.

### D11. Where we use it

- **The demo** says where the file is, instead of following a job.
- **Latiprimere Designer** keeps **Export PDF**, and the dialog offers this too, as users look for it in both places.
- **Docs:** the dialog's guide, the Examples sample, the API reference and the changelog.

### Public API

- **`Latiprimere.Dialogs.Avalonia`:** `PrintDialog.OffersSaveAsPdf`, and `SavedPdf` with `FileName` and `LocalPath`.
- **`Latiprimere.Abstractions`:** `IPdfComposer`, and the records that say where each page goes.

### Work packages

Each is shown to the owner before the next starts.

| | What | Size |
|---|---|---|
| **SP-1** | The button and Save as PDF (D1 to D6, D8, D9) | M |
| **SP-2** | With selected print settings: `IPdfComposer`, the file, and the menu (D2, D3, D7) | L |
| **SP-3** | The demo, guide, sample, API review, API reference and changelog, the Native AOT check, and trying it by hand (D10, D11) | S |

### SP-1 as built (2026-12-30)

- **A plain button for now.** The menu's only entry comes with SP-2, so the split button does too.
- **The footer wraps** when it is too narrow, as with large text: Save as PDF goes above Print and Cancel, rather than Cancel out of the window. In Dutch it fits on one line at the narrowest width, with some 48 px to spare; the menu's arrow needs about 32.
- **A document the app makes** gets `PrintOptions.Default`, with the paper and the job's name.
- **The paper before a printer is read** is the one chosen last time, else the app's, else A4 or Letter. Which countries use Letter comes from Unicode's CLDR.
- **The file name suggested** keeps what looks like an extension, so `report.docx` becomes `report.docx.pdf`. The characters Windows refuses become hyphens on every system.
- **Cancelling** works until the file is opened. After that the file is written to its end, and the app gets the job.
- **When saving fails,** the dialog says whether the document couldn't be opened, the PDF couldn't be saved, or the file may be incomplete.
- **`PrinterId` after saving** is the printer shown. Without one, it stays as it was.
- **The job's `PrinterId`** is `pdf:file`. Its `Id` is random, as IDs are logged and a file's name may be private.
- **`SavedPdf` is a class,** as a record would add equality to the public API.
- **Where the code is:** `StandardPdf` in `Latiprimere.Preview`; `PdfSaver` and `PdfPrintJob` in the dialog's `Printing/`, with no Avalonia types; the save window in `Files/`. `UsualPaper` and `SafeFileName` are in `Latiprimere.Common`.

**Left for SP-3:** the changelog, the guide and the sample. Until then the demo follows a saved PDF as if it were a printer's job.

### SP-2 as built (2026-12-30)

- **`IPdfComposer.Compose`** takes a PDF and a list of `PdfSheet`s, each with a size and `PdfPlacement`s: which page, where, how large and how far turned. `PdfComposeOptions.IsGrayscale` makes the file grey. `PdfiumRasterizer` implements it.
- **PDFium's own way of putting several pages on one** copies the pages, after which each is moved to its place. Placing them one by one copied a shared image once for every page: a file of 0.3 MB became 15 MB. A long document is made 100 sheets at a time and then joined; 1,000 sheets took about 3 seconds.
- **A form's filled-in fields are kept,** as part of the page. The preview left them out at first, as printing did where Latiprimere draws the page itself; both show them since SP-3.
- **A PDF with a layer that is hidden is refused,** with a message, as PDFium's copy would show it. Each page of a PDF with layers is drawn before and after, and compared, so one whose layers all show can still be saved.
- **Grey is a white rectangle over the page that takes the colour out,** so the colours are still inside the file. Another viewer than PDFium still has to be tried (SP-3).
- **`PrintPreview.MakePdfAsync`** is internal, and places the pages with the code the preview uses. The tests draw the file and compare it with the preview, for 13 sets of options, and for images and text.
- **Two pages per sheet lay on their side on portrait paper,** in the file as in the preview and in print ([ADR 0083](0083-resolution-and-pages-per-sheet.md)). SP-3 turns them upright in the file.
- **Which reason is given** when the entry is greyed out: no PDFium first, then a password, then no printer. It is in the menu itself, and a screen reader reads it on the button too, as the keyboard skips an entry that is greyed out.
- **A document the app makes with a password** is only known once it is made. It is then refused, and the file chosen is left as it was.
- **A printer that gives no paper** makes the dialog ask for a paper size first, as there is no preview then either.

### SP-3 as built (2026-12-30)

The owner's answer to SP-2 was "Fix them, then SP-3": the two bugs it found, and the pages on their side.

- **A sheet whose pages all lie the same way is turned upright in the file,** a booklet's too. The preview and the printout stay as they were. One with pages turned differently is left as it is.
- **Form fields are drawn** in previews, raster jobs and on Windows. PDFium draws every annotation but a form's fields, so in the open document each field is made to pass for a stamp. PDFium's form-filling module would be the usual way, but can't draw on a Windows device context. The page is drawn once first, at one pixel, as that is when PDFium works out the look of a field that leaves it to the viewer. A highlight that does so was missing from the saved file for the same reason, and is there now.
- **A field on a layer of its own isn't drawn,** as before: PDFium doesn't say whether that layer is hidden. Other annotations on a hidden layer, such as a stamp, are drawn, also as before.
- **Combining documents refuses a PDF with a hidden layer,** with the check SP-2 made, and gives form fields their look first. They stay fields, for a printer that takes PDFs.
- **The demo** says where the file is. **Latiprimere Designer** needed no change: its start-up check now lays a page out anew, which tries it with Native AOT.
- **A grey file is grey** in Firefox and in Windows' own PDF engine, as well as in PDFium. Adobe Acrobat hasn't been tried.
- **The API review** is [ADR 0100](0100-api-review-save-as-pdf.md).

### After the review (2026-12-30)

The owner asked for a review of all of it before going on, and then: "Fix all seven". Where this differs from what is written above, this is how it is.

- **A PDF that opens without a password but is protected against changes or copying is refused** with print settings, for D3's reason: the new file would have no protection. PDFium says whether a PDF is encrypted, but only once it is opened, so the user is told after choosing a file, which is left as it was. `IPdfComposer` still takes a PDF whose password is given.
- **Pages are compared only when a PDF may have a hidden layer:** when its list of hidden layers isn't empty, or something in it is set to OFF. Comparing means drawing every page twice. For 200 dense pages it took 48 seconds, though no layer was hidden; it now takes 14 ms. A long PDF that does name a hidden layer, but shows nothing of it on any page, is still slow.
- **A form field on a layer** is no longer marked as hidden when documents are combined: a printer that takes PDFs left it blank, though its layer showed. Where a layer may be hidden, the document is refused instead, as PDFium doesn't say which one the field is on.
- **On Linux, the extension is added by the dialog,** not by Avalonia, which does it after the system has asked about replacing a file. Someone who typed "Invoice" would have lost their `Invoice.pdf` unasked. If that file is there, the save window opens again with the whole name, so the system asks.
- **A cancel no longer hides a spoilt file.** When writing fails after the user has cancelled, the dialog stays open and says that the file may be incomplete. It still closes if the app cancels.
- **A screen reader is told which entry can't be used:** the button's help names it, as its reason was read as the button's own.
- **A suggested name has at most 240 bytes,** as well as 120 characters. Linux allows 255 bytes, and a Chinese character takes three.

## Questions for the owner

Answered 2026-12-30, each as recommended.

1. **Q1. Does Save as PDF save every page, even when the user has typed some?** *Recommended: yes (D2). "Nothing is applied" is a rule people can remember, and the menu is there for the rest.* **Yes** (owner: "it can be the plain Document-to-PDF generator as a straightforward click").
2. **Q2. A finished job, or a result of its own?** *Recommended: a finished job (D5), so most apps need no change.* **A finished job.**
3. **Q3. On unless the app turns it off?** *Recommended: yes (D6), as users expect it.* **On.**

## Consequences

- **The dialog is useful on a computer without printers.**
- **A whole PDF is saved unchanged,** which no PDF printer can do.
- **A file with print settings loses links, bookmarks and accessibility tags,** and the guide has to say so.
- **An app that looks up a job's printer** has to expect one that isn't in the catalog.
- **PDFium gains a second way to lay out pages,** beside drawing them, which has to give the same result.
- **The print dialog's API review ([ADR 0097](0097-api-review-print-dialog.md)) is reopened** for the two additions to its package.
