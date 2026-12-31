# 0103: Page tools in the scan dialog: crop, straighten, brightness and contrast

- Status: Proposed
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

Proposed: each point is a recommendation until the owner accepts it.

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

- **Done shows how far it is,** such as "Preparing page 3 of 12". From the times above, 50 pages at 300 dpi take about 12 seconds, or 36 at 600 dpi. Pages without adjustments take none.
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
| **PT-1** | The pixels, and making a page again (D4 to D7). It includes a trial on real scans of the owner's: is quality 90 good enough for small text, and how much memory does it take? | M |
| **PT-2** | The logic and the window for crop (D1 to D3, D5, D8) | L |
| **PT-3** | Straighten, and brightness and contrast | M |
| **PT-4** | Guide, demo, changelog, API review, Native AOT, Linux, and trying it by hand | S |

PT-1 comes first because D4 rests on it. If quality 90 blurs small text, 95 makes larger files: 2.4 MB instead of 2.0 MB for the page above.

### Suggestions, not in this ADR

- **Straighten by itself,** by finding the lines of text. It would help most with a whole stack.
- **Find the edges of the paper,** to crop a receipt on the glass by itself.
- **Zoom,** to look at small text up close.
- **Black and white,** which makes text pages much smaller, but needs another format than JPEG.
- **Reading the text (OCR),** which has its own ADR to come. It works better on straight pages with good contrast, so it should follow these tools.

## Questions for the owner

1. **Q1. All three tools, crop first?** *Recommended: yes (D1). Once a page can be made again, straightening and brightness are little extra work.*
2. **Q2. Make adjusted pages again as a JPEG, so what is cut off is really gone?** *Recommended: yes (D4). It costs a little quality, on those pages only.*
3. **Q3. No switch for apps to turn the tools off yet?** *Recommended: yes, leave it out (D9) until an app needs it.*
4. **Q4. On a branch of its own, after both sides in two passes is merged?** *Recommended: yes. Both change the same window, and the fix for the PDFium crash shouldn't wait for more features.*

## Consequences

- **The user can put a scan right in the dialog,** and the app and the PDF get the result without any change to the app.
- **The dialog changes pages for the first time.** Until now, everything the app got was exactly what the scanner sent.
- **It takes much more memory for a moment,** at Done, one page at a time.
