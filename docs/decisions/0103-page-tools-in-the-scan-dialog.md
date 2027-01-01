# 0103: Page tools in the scan dialog: crop, straighten, brightness and contrast

- Status: Accepted (owner, 2026-12-30: "Accept ADR 0103"), every decision as recommended
- Date: 2026-12-30

## Context

Owner, 2026-12-30, after scanning both sides on the Canon: "Can we offer some individual page adjustment tools (rotate, crop etc) as part of the scanning process that will then feed into the PDF/print?" Then: "Write the ADR for the page tools".

**Where it stands** ([ADR 0099](0099-scan-dialog-for-avalonia.md), [ADR 0102](0102-both-sides-on-a-one-sided-feeder.md)):
- **A page can be turned by quarters, moved and deleted.** Turning only changes how the page is shown and placed in the PDF, so its JPEG stays as the scanner made it.
- **The app gets JPEGs,** or one PDF of them. What the user does to a page has to be in both.

**What makes it harder than turning:**
- **What is cut off has to be gone.** A PDF can show part of an image and keep the rest, and anyone can get that back. Somebody who crops a name or a bank account number off a page expects otherwise.
- **So the page has to be made again:** decoded, changed and saved as a new JPEG, which loses a little quality.
- **The library has no JPEG decoder or encoder of its own,** and .NET has none either ([ADR 0046](0046-pclm-and-raster-format-order.md)). Avalonia, which the dialog needs anyway, has both.

**What was measured** with Avalonia 12.2.2 on the owner's Windows computer, off the UI thread, on made-up pages of text and coloured blocks:

| | A4 at 300 dpi | A4 at 600 dpi |
|---|---|---|
| Decoding | 66 ms | 195 ms |
| Straightening | 28 ms | 79 ms |
| Saving at quality 90 | 145 ms | 449 ms |
| JPEG before, and after at quality 90 | 1.9 MB, 2.0 MB | 3.9 MB, 4.2 MB |
| Difference from the page before saving (PSNR; higher is closer) | 39.8 dB | 46.3 dB |

- **A grey page comes out as a colour JPEG** that looks grey.
- **A JPEG that is cut off half way still decodes,** without an error.
- **Not measured:** a real scan, Linux, a Mac, or the memory it takes. An A4 page at 600 dpi is 139 MB once decoded, and there are at least two copies of it while it is made.

## Decision

Accepted 2026-12-30, each point as recommended.

### D1. Three tools, for one page at a time (Q1)

- **Crop:** a frame on the large page, which the user drags by its edges and corners.
- **Straighten:** up to 10 degrees either way, in steps of 0.1, with thin lines over the page to compare with. The corners that come free are white.
- **Brightness and contrast:** for faint originals and grey backgrounds.

Turning by quarters stays as it is, beside them, and still changes nothing in the JPEG.

### D2. Where they are

- **Adjust…** is a button beside **Turn left** and the others. It puts the tools where the scanner's settings are, in the same window, and the large page shows the result as the user works.
- **Apply** keeps it, and **Cancel** or Escape leaves the page as it was.
- **As scanned** undoes everything, also later, until the user is done.
- **Meanwhile nothing can be scanned.** Between two passes the tools are off, as the dialog then waits for the backs.

### D3. For every page

**Use on every page** is there for crop, and for brightness and contrast. Not for straightening, as each sheet goes in crooked in its own way.

- **A crop is taken as how much goes off each side,** as the user sees the page. So it also suits pages of another size, or turned another way.
- **A page too small for it is left alone,** and the dialog says which.
- **Only pages that are there:** those scanned later aren't changed.

### D4. The page is made again, once, from the original (Q2)

- **The dialog keeps the scanner's JPEG and what the user wants done to it.** Changing it five times therefore loses no more than changing it once.
- **When the user chooses Done,** each adjusted page is made in one step: straightened, cropped, then brightened, and saved as a JPEG of quality 90.
- **Pages without adjustments stay exactly as scanned.**
- **What is cut off is in neither the JPEG nor the PDF.** Nor is anything else the scanner wrote in the file, such as a small picture of the whole page.
- **The app doesn't get the original** of an adjusted page. The guide says so.
- *Alternatives:*
  - **Hide it in the PDF only.** No loss, but it can be got back, and the JPEG would still show it all.
  - **Cut the JPEG without decoding it.** No loss either, but only in steps of 8 or 16 pixels. It takes a JPEG coder of our own, and can't straighten.
  - **Save as PNG.** No loss, but much larger, and `ScannedPage` promises a JPEG.

### D5. While the pages are made

- **Done shows how far it is,** such as "Preparing page 3 of 12". From the times above, 50 pages at 300 dpi take about 12 seconds, or 36 at 600 dpi ([longer as built](#pt-1-as-built-2026-12-31)). Pages without adjustments take none.
- **Stop** goes back to the dialog, with every page and adjustment still there.
- **If a page can't be made,** the dialog stays open, says which one, and the user can set it back to as scanned.
- **One page at a time,** because of the memory. Its adjusted JPEG takes the place of the original.
- **`MaxTotalBytes` counts the adjusted pages too.** They can be a little larger than the originals. If they no longer fit, the dialog says so instead of giving the app more than it asked for.

### D6. No new dependency

- **Avalonia decodes and saves.** It already brings Skia, which does the work.
- **The changes to the pixels are our own code,** about 200 lines, in `Latiprimere.Common` ([ADR 0085](0085-shared-source-in-latiprimere-common.md)). It uses no Avalonia types, so a dialog for another framework can share it.
- **The same code makes the preview,** on the smaller picture that is shown, so what the user sees is what they get.

### D7. Limits and safety

- **A page of more than 50 million pixels can't be adjusted,** and the button says why. A4 at 600 dpi has 35 million; A3 at 600 dpi has 70 million, and would take 280 MB for each copy.
- **A page is still untrusted.** Its size is checked by our own reader first, as now. New is that it is decoded at full size, and only if the user adjusts it.
- **Nothing is written to disk,** and pages aren't logged.

### D8. Keyboard, screen readers and language

- **Every tool has numbers to type** as well as something to drag: millimetres off each side, degrees, and brightness and contrast from -100 to 100. The arrow keys change them.
- **A screen reader is told** each field's name and unit, that an adjustment was applied or undone, and to how many pages. A page's name says it is adjusted: "Page 2 of 5, adjusted".
- **The frame is drawn in a light and a dark line,** so it can be seen on any page.
- **On a small screen** the tools scroll, and Apply and Cancel stay in sight.
- **About 25 new texts,** in English and Dutch. The Dutch has to be checked by someone fluent before release.

### D9. No new public API (Q3)

- **`ScannedPage` and `ScannedPages` stay as they are,** so the PDF, and printing it, need nothing new.
- **What `ScannedPage.Jpeg` says does change:** "as the scanner sent it" becomes "as the scanner sent it, unless the user adjusted it". It is best said so before the dialog's first release, so that it never promises more.
- **An app can't switch the tools off, or see that a page was adjusted.** Both can be added later without breaking anything, once an app needs them, such as one that has to keep records as scanned.

### D10. Tests

- **The pixels:** every quarter turn and EXIF orientation, a crop to one pixel's precision, straightening there and back, the ends of brightness and contrast.
- **What is cut off is gone:** a page with a marked corner, cropped, has no trace of it in the JPEG or the PDF, nor of the small picture in the file.
- **The logic:** set back, every page, pages of other sizes, Stop, a page that fails, the memory limit.
- **The window:** by keyboard only, what a screen reader is told, and a small screen in both languages.
- **With Avalonia's real decoder,** as the one for tests decodes nothing.
- **By hand:** real pages from the Canon, one of them crooked and one faint, on screen and on paper.

### Work packages

Each is shown to the owner before the next starts.

| | What | Size |
|---|---|---|
| **PT-1** | The pixels, and making a page again (D4 to D7). **Built 2026-12-31**, except for the trial. It includes a trial on real scans of the owner's: is quality 90 good enough for small text, and how much memory does it take? | M |
| **PT-2** | The logic and the window for crop (D1 to D3, D5, D8). **Built 2026-12-31** | L |
| **PT-3** | Straighten, and brightness and contrast (D1, D3, D6, D8). **Built 2026-12-31** | M |
| **PT-4** | Guide, demo, changelog, API review, Native AOT, Linux, and trying it by hand. **Built 2026-12-31**, except for trying it on real scans | S |

PT-1 comes first because D4 rests on it. If quality 90 blurs small text, 95 makes larger files: 2.4 MB instead of 2.0 MB for the page above.

### PT-1 as built (2026-12-31)

- **All changes are made in one step.** `AdjustedPage`, in `Latiprimere.Common`, takes each new pixel straight from the scanned ones, so a page that lies on its side and is crooked is only blurred once. `PageMaker` decodes and saves with Avalonia. Nothing in the dialog uses them yet.
- **New pixels are blended from 4 by 4 scanned ones,** not from the nearest 2 by 2. On made-up print of 6 to 9 points at 300 dpi, that kept 93% of the sharpness of a page scanned straight, against 86%. Quality 95 kept no more than 90 did.
- **The new JPEG is stored upright,** also when the scanner's said it was on its side. What the user turned stays apart, as before.
- **It says its size on paper,** which Avalonia doesn't write. Without that, a page whose resolution isn't known would have another size in the PDF.
- **A grey page is converted first,** as Avalonia decodes it to pixels of another kind. It comes out as a colour JPEG that looks grey.
- **Colour profiles are dropped,** with everything else in the scanner's file. The PDF never used them.
- **Memory:** on made-up A4 pages, up to 70 MB extra at 300 dpi and 270 MB at 600 dpi: the two copies D7 counts on.
- **Time:** about 0.4 and 1.1 seconds, longer than measured before the decision, as those pages were also cropped and are blended more carefully. For 50 adjusted pages, that is about 20 or 55 seconds.
- **Still to do:** the trial on real scans of the owner's.

### PT-2 as built (2026-12-31)

- **While a page is adjusted, nothing else can be done,** not even choosing another page. So what the tools say is always about the page beside them.
- **As scanned empties the numbers,** and takes effect with Apply, like every other change. Cancel or Escape leaves the page as it was.
- **At least 5 mm is left of a page each way.** With "Use on every page", a page too small for that, or too large to adjust, stays as it was, and the dialog names it.
- **Each page is cut as the user sees it,** also when some are turned. If a page is turned afterwards, the crop stays with what is on it.
- **The numbers are in tenths of a millimetre, with a decimal point or a comma.** Avalonia's own field reads "12.5" as 125 where the comma is the decimal separator, as in Dutch. `TypedNumbers`, in `Latiprimere.Common`, reads both.
- **Escape while an edge is dragged** puts that edge back, and the tools stay.
- **After Done, the dialog keeps the scanned pages until all are made,** so Stop can go back to them. For that moment, the old and the new JPEGs are both in memory. The progress shows the page's own number, so it passes over pages that weren't adjusted.
- **If a page can't be made,** the dialog stays open, names it and chooses it. So does a total above `MaxTotalBytes`, without choosing a page.
- **A cropped page is shown as large as fits.** If less than a third of it is left, the picture is a little blurred, as all of the page has to be decoded for it. The page the app gets isn't.

### PT-3 as built (2026-12-31)

- **The page on the screen is made by the same code as the page the app gets,** from the smaller picture that is shown. That goes for the large page, while the user tries something and afterwards, and for the small ones in the list. It is done off the UI thread, and what the user has passed by meanwhile is left out. It took about 40 ms each time on the development computer. Shades are changed another way [since PT-4](#pt-4-as-built-2026-12-31).
- **Each of the three has a number and a slider.** The Tab key goes to the numbers and passes the sliders by, as both do the same. The arrow keys change the angle by 0.1 degrees, and brightness and contrast by 5.
- **The lines over the page** are there only while the user is at the angle, with the keyboard or the mouse, as they are in the way otherwise.
- **The crop frame lies on the straightened page.** The page keeps its size, so when it is straightened its corners go a little outside it, and white comes in at the others. A crop can take that off.
- **"Use on every page, except straightening"** says so in its own text. It only passes on the tools that were used on this page, now or before: brightening every page doesn't undo how another one was cropped. If everything on this page is undone, it is on the others too, but for how they were straightened.
- **What the dialog says is no longer about cropping alone:** "Pages adjusted: 3", and "Pages as scanned again: 3".
- **The first press of an arrow key now changes a number.** Avalonia's text box only dropped the selection at that press. The print dialog's number fields still do that.
- **A minus sign as Swedish and some other languages write it** (U+2212) is read too, by `TypedNumbers`. Since the review below, so are the decimal separator of Persian and Arabic, and the marks they, Hebrew and Urdu put before a minus.

### PT-4 as built (2026-12-31)

- **Shades are changed before the page is made smaller for the screen,** not after. On a page with faint print, the other way round made the print vanish on the screen, while it was darker on the page the app got: making it smaller blends thin grey lines with the white around them. `ShrunkPage`, in `Latiprimere.Common`, changes the shades of the page at up to 9 million pixels, about A4 at 300 dpi, and makes it smaller in one go. That takes about 15 ms for each change, or 40 ms when the page is straightened as well, and 130 ms for the first one, when the page is decoded.
- **That page takes about 35 MB,** and as much again for a moment while it is decoded. It is let go of once the user is done with the tools. Since the review below, only one page at a time is there like that.
- **A straightened page is close, not exact, on the screen,** as it is straightened after its shades are changed. Lines of one pixel, the worst case, came out up to 6 shades of 256 darker.
- **API review:** no public member was added or changed. What the reference says about `ScannedPage.Jpeg`, `ScannedPages.SaveAsPdfAsync` and `ScanDialog.MaxTotalBytes` now covers adjusted pages.
- **Native AOT:** the dialog compiled without trimming warnings, and made the same JPEGs, byte for byte, as without it.
- **On a Linux desktop** (in WSL, with X11), the slider and the frame were dragged, numbers typed and changed with the arrow keys, and the pages made, with a real mouse pointer and keyboard driven by a program.
- **For a screen reader on Windows,** every field and slider gives its name, unit, value and limits, and the angle could be set that way. No screen reader itself was tried.

### Review (2026-12-31)

A review of the whole branch found three faults, now fixed, each with tests that fail without the fix:

- **A second finger on the crop frame made it jump,** and could cut the page down to 5 by 5 mm, as the frame followed any pointer. It now follows only the one that took hold of it.
- **Changing the shades of every page took hundreds of megabytes for a moment,** as every small picture in sight had its page at its finest at the same time. They now take turns. With "Use on every page" at 300 dpi, that is about 70 MB, instead of 366 with four pages in sight and 585 with six, and no more in a taller window. The small pictures follow one after another: four take about half a second at 300 dpi, and a second and a half at 600.
- **Numbers written as in Persian or Arabic were refused,** as were negative ones in Hebrew and Urdu, in the number fields of both dialogs. The digits have to be 0 to 9, as in Avalonia's own field.

If there is no memory for a page at its finest, the shades of the smaller picture are changed instead, rather than none.

### Found by the owner (2026-12-31)

- **An adjusted page was shown as it was scanned for a moment,** each time it was chosen: it was drawn once it was decoded, and adjusted after that. It now isn't drawn until it is adjusted, which takes 0.2 to 0.3 seconds for A4 at 300 dpi with its shades changed. Until then its outline is there, as while any page is decoded. The small pictures in the list do the same. A rougher adjusted picture could fill that time, but faint print would then look too light at first.

### Asked for by the owner (2026-12-31)

- **The mouse wheel goes from page to page,** over the list and over the page itself, one page for each notch. Over the list it used to scroll by a part of a page and choose nothing; the scroll bar still does that. A touchpad's small parts of a notch are added up. With Ctrl or another key held, while the tools are open and while a page is dragged, it does nothing.
- **The buttons under a page are icons,** drawn for this project as the designer's are ([ADR 0081](0081-visual-document-designer.md)), so there is no icon licence to carry. In Dutch the words took three rows, and the icons take one, which leaves the page about 40 pixels more. What each does, and its key, is in its tip, which also shows when Tab reaches it, as Avalonia shows tips for the mouse only. A button that can't be used now has its tip too, and a screen reader says the same names as before.
- **An app can have words instead,** with `ScanDialog.PageButtons = PageButtonStyle.Text`. This is new public API since the review in [ADR 0101](0101-api-review-scan-dialog.md). An enumeration rather than a switch leaves room for icons with words later. It is the app's choice and not the user's: a switch in the dialog would take some of the room the icons save. The demo has a tick box for it.

### Suggestions, not in this ADR

- **Straighten by itself,** by finding the lines of text. It would help most with a whole stack.
- **Find the edges of the paper,** to crop a receipt on the glass by itself.
- **Zoom,** to look at small text up close.
- **Black and white,** which makes text pages much smaller, but needs another format than JPEG.
- **Reading the text (OCR),** which has its own ADR to come. It works better on straight pages with good contrast, so it should follow these tools.

## Questions for the owner

Answered 2026-12-30, each as recommended (owner: "Accept ADR 0103").

1. **Q1. All three tools, crop first?** *Recommended: yes (D1). Once a page can be made again, straightening and brightness are little extra work.*
2. **Q2. Make adjusted pages again as a JPEG, so what is cut off is really gone?** *Recommended: yes (D4). It costs a little quality, on those pages only.*
3. **Q3. No switch for apps to turn the tools off yet?** *Recommended: yes, leave it out (D9) until an app needs it.*
4. **Q4. On a branch of its own, after both sides in two passes is merged?** *Recommended: yes. Both change the same window, and the fix for the PDFium crash shouldn't wait for more features.*

## Consequences

- **The user can put a scan right in the dialog,** and the app and the PDF get the result without any change to the app.
- **The dialog changes pages for the first time.** Until now, everything the app got was exactly what the scanner sent.
- **It takes much more memory for a moment,** at Done, one page at a time.
