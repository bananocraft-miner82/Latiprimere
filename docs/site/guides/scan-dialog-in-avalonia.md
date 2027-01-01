---
title: A scan dialog in Avalonia
description: Add a Scan button to an Avalonia app, with a dialog that scans as often as the user needs and lets them turn, crop, straighten, delete and reorder the pages, on Windows, Linux and macOS.
sidebar:
  order: 16
---

`Latiprimere.Scanning.Dialogs.Avalonia` is a scan dialog for Avalonia apps. It lists every scanner Latiprimere finds and the settings each one has. The user scans as often as they need, turns, crops, straightens, deletes and reorders the pages, and your app gets them as JPEGs or one PDF. It looks the same on Windows, Linux and macOS, follows your app's theme, and is in English and Dutch.

```sh
dotnet add package Latiprimere.Scanning.Dialogs.Avalonia --prerelease
dotnet add package Latiprimere.Scanning.Escl --prerelease
```

It needs Avalonia 12, and none of the printing packages. `Latiprimere.Scanning.Escl` finds scanners on the network, without a driver: see [Scanning documents](/docs/guides/scanning-documents/) for which ones, and for scanning without a dialog.

## Set it up

Register the dialog with scanning, and keep one for the whole app. Until the app closes, it remembers the scanners found, the last one used and its settings:

```csharp
ServiceCollection services = new ServiceCollection();

services.AddLatiprimereScanning();    // The scanner catalog
services.AddLatiprimereEscl();        // Scanners on the network
services.AddSingleton<ScanDialog>();  // One for the whole app, as it remembers the last scanner
```

Give the address of a scanner that isn't found by itself to `AddLatiprimereEscl`, as in [Scanning documents](/docs/guides/scanning-documents/#set-it-up).

## Scan to one PDF

Call it from the UI thread, such as when a Scan button is pressed, with the window it belongs to:

```csharp
using ScannedPages? pages = await dialog.ScanAsync(owner);

if (pages is null)
{
	return false; // The user cancelled
}

await using FileStream pdf = File.Create(path);
await pages.SaveAsPdfAsync(pdf);

return true;
```

The dialog saves nothing itself: what happens to the pages is up to your app. The PDF has each page as the user turned it, and the scanner's own images, so no quality is lost. Only pages the user [adjusted](#crop-straighten-and-brighten) are saved again. There is no text in it to search or copy.

**Dispose the pages.** They are in memory only, and can take hundreds of megabytes.

## A file for each page

`ScannedPages` is a list of pages, each a JPEG as the scanner sent it, unless the user adjusted it:

```csharp
foreach (ScannedPage page in pages)
{
	string path = Path.Combine(folder, $"page-{files.Count + 1}.jpg");

	await using FileStream file = File.Create(path);
	await file.WriteAsync(page.Jpeg, cancellationToken);    // Not turned: page.Rotation says how far the user turned it
	files.Add(path);
}
```

**The JPEG isn't turned.** If your app shows or stores the pages one by one, turn them by `Rotation`, or use the PDF, where that is done. Go by `Resolution` for a page's size, as what a scanner writes in the JPEG is often wrong.

## What the user can do

| | With the mouse | With the keyboard |
|---|---|---|
| **Scan, and scan more** | **Scan**, then **Scan more** | The keyboard is on it when the dialog opens, and after each scan |
| **Go to another page** | Click it, or turn the mouse wheel over the pages | The arrow keys in the list |
| **Turn a page** | **Turn left**, **Turn right** | Ctrl+L, Ctrl+R |
| **Turn the odd or the even pages** | The arrow beside **Turn left** or **Turn right**, then **Turn odds** or **Turn evens** | Tab to the arrow, then Enter |
| **Crop, straighten or brighten a page** | **Adjust…** | Tab to **Adjust…**, then type the numbers, or change them with the arrow keys |
| **Move a page** | Drag it, or **Move earlier**, **Move later** | Alt+Up, Alt+Down |
| **Delete a page** | **Delete** | Delete, once for each page: holding it deletes only one |
| **Stop a scan** | **Stop** | Esc |

The buttons under a page are icons. Point at one, or reach it with Tab, and it says what it does and its key; a screen reader says so too. If words suit your users better, [choose those](#start-from-your-own-settings).

On a Mac, it is Command instead of Ctrl.

**Turn odds** and **Turn evens** are for a stack scanned on both sides, where all the fronts or all the backs are on their side. They go by the numbers under the pages, and turn each a quarter from how it is now; the other button's menu turns them back. The arrows are there once there is more than one page, and can't be used until [both sides](#both-sides-with-a-one-sided-feeder) of a stack are in order.

New pages come after those already there. If a scan fails, as when paper jams, the dialog says what to do, and the pages before it stay. Closing the dialog with pages in it asks first.

## Crop, straighten and brighten

**Adjust…** opens the tools for the page shown, in place of the settings. The page changes as the user works:

- **Crop:** drag the frame on the page, or type how many millimetres go off each side.
- **Straighten:** up to 10 degrees either way, for a sheet that went in crooked, with thin lines over the page to compare it with.
- **Brightness and contrast:** for a faint original or a grey background.

**Apply** keeps it, and **Cancel** or Esc leaves the page as it was. **As scanned** undoes everything, also later, until the user chooses **Done**. **Use on every page** does the same to all the pages there are, except straightening, as each sheet goes in crooked in its own way. A page too small for the crop stays as it was, and the dialog says which.

Your app does nothing for this. What it gets for such a page is different, though:

- **The page is saved again as a JPEG,** which costs it a little quality. The other pages stay exactly as the scanner sent them.
- **What is cut off is gone,** from the JPEG and from the PDF. Your app can't get the original.
- **Your app can't tell that a page was adjusted.** If you have to keep pages as they were scanned, scan [without the dialog](/docs/guides/scanning-documents/).
- **It takes a moment after Done:** about half a second for an A4 page at 300 dpi, and a second at 600. The dialog shows how far it is, and **Stop** goes back to it with every page still there.

## Both sides with a one-sided feeder

**Both sides of the paper** is there for every scanner with a feeder. If the feeder does both sides itself, that is one scan. If it does one side at a time, the dialog leads the user through two passes:

1. **Scan** scans the fronts.
2. The dialog asks for the backs. The user puts the whole stack back in the feeder, with the other side to be scanned, the sheets in the same order and the same edge going in first.
3. **Scan the backs** scans the other sides, and the dialog puts each one behind its front.

Your app does nothing for this, and gets the pages in their final order. To have the setting ticked from the start, set `Duplex` in the dialog's `Options`.

- **Backs in the wrong order or upside down:** **Reverse the backs** and **Turn the backs upside down** put them all right at once. The dialog remembers that for the scanner until your app closes.
- **Different numbers of fronts and backs:** nothing is put in order, as two sheets may have gone through together. The user can scan the backs again, or both sides if a front seems to be missing, or keep the pages and arrange them by hand.
- **A jam or a stop:** the pages so far stay, and the user scans the rest.
- **A stack larger than the feeder:** do both sides of the first part, then both sides of the next.
- **No backs after all:** **Leave out the backs** keeps the fronts. **Done** can't be used before that, so the backs aren't forgotten.

**Have the user look through the pages.** If as many sheets went through together in both passes, the numbers match and the dialog can't tell.

## Start from your own settings

```csharp
// What the user starts from, and can change
dialog.Options = new ScanOptions
{
	Source     = ScanSource.Flatbed,
	ColorMode  = ScanColorMode.Grayscale,
	Resolution = 200,
	MediaSize  = MediaSize.A5
};

// All the pages together, in bytes. A scan that goes over it is stopped, and the pages before that stay
dialog.MaxTotalBytes = 20 * 1024 * 1024;

// Words on the buttons under a page, instead of icons
dialog.PageButtons = PageButtonStyle.Text;
```

- **A setting the scanner hasn't got** becomes the nearest it has, and comes back on a scanner that has it.
- **Without `MediaSize`,** the paper starts as A4, or as Letter in the countries that use it.
- **`Format` isn't used:** the pages are always JPEGs.
- **Setting `Options` forgets what the user chose before.** Set it once, not before each scan.
- **`PageButtons` is `Icons`** unless you set it. Icons leave more room for the page. `Text` can suit people who scan now and then, or a touch screen, where they can't point at an icon to see what it does.
- **`MaxTotalBytes` is 512 MiB** unless you set it. A colour A4 page at 300 dpi is often 0.5 to 2 MB. Adjusted pages count as they are saved again, which can be a little larger.

## Start from the same scanner next time

The dialog writes nothing to disk. To start from the same scanner after a restart, store `ScannerId` once the user has scanned, and set it when the app starts:

```csharp
dialog.ScannerId = settings.LastScanner;   // When the app starts

settings.LastScanner = dialog.ScannerId;   // After ScanAsync
```

## Test your own code

Your app can make a `ScannedPages` itself, so what it does with one can be tested without a scanner or a window:

```csharp
using ScannedPages pages = new ScannedPages([new ScannedPage(jpeg, resolution: 300)]);
```

Put the call to `ScanAsync` behind an interface of your own, and have the test give these pages.

## Good to know

- **Passwords and certificates aren't asked for.** The dialog says when a scanner needs a sign-in or its certificate isn't trusted. Set both where you [register eSCL](/docs/guides/scanning-documents/#keep-scans-private), which also says how to keep scans encrypted on the network.
- **Closing it from code:** cancel the token you gave. `ScanAsync` stops the scanner and throws `OperationCanceledException`, without asking the user about the pages.
- **One at a time:** opening a dialog that is already open throws `InvalidOperationException`.
- **A very large progressive JPEG isn't shown,** as that would take too much memory: one of more than 50 million pixels, which is A4 at 600 dpi. The page is kept, and your app gets it like any other.
- **A page of more than 50 million pixels can't be adjusted,** and the dialog says so. A4 at 600 dpi can be, and A3 at 600 dpi can't.
- **Screen readers** hear each page's place and turn, such as "Page 2 of 5, turned right, adjusted", new pages and what goes wrong.
- **The language** follows `CultureInfo.CurrentUICulture`: Dutch when that is Dutch, and otherwise English.
- **Native AOT and trimming** work, translations included.
- **What it can't do:** scan only part of the glass, straighten a page by itself, read its text, or use a scanner that needs its maker's driver.

The code on this page is in [ScanDialogInAvalonia.cs](https://github.com/bananocraft-miner82/Latiprimere/blob/main/samples/Latiprimere.Examples/ScanDialogInAvalonia.cs).
