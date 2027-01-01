---
title: A print dialog in Avalonia
description: Add a Print button to an Avalonia app, with a dialog that lists every printer, shows its settings and previews the pages, the same on Windows, Linux and macOS.
sidebar:
  order: 11
---

`Latiprimere.Dialogs.Avalonia` is a print dialog for Avalonia apps. It lists every printer Latiprimere finds, shows the settings each one has, previews the pages, and prints them or saves them as a PDF. It looks the same on Windows, Linux and macOS, follows your app's theme, and is in English and Dutch.

```sh
dotnet add package Latiprimere.Dialogs.Avalonia --prerelease
dotnet add package Latiprimere.Rendering.Pdfium --prerelease
```

It needs Avalonia 12, and the [print systems](/docs/getting-started/installation/) your app prints through. `Latiprimere.Rendering.Pdfium` draws the preview.

## Set it up

Register the dialog with the rest of Latiprimere, and keep one for the whole app. Until the app closes, it remembers the last printer and what was chosen, except the pages, the copies, the PIN and the settings of the printer's driver:

```csharp
ServiceCollection services = new ServiceCollection();

services.AddLatiprimere();
services.AddLatiprimereCups();
services.AddLatiprimereWindows();
services.AddLatiprimereIpp();
services.AddLatiprimerePdfium();        // Draws the preview, and PDFs on Windows
services.AddLatiprimerePreview();       // Without it, the dialog has no preview
services.AddSingleton<PrintDialog>();   // One for the whole app, as it remembers the last printer
```

Without dependency injection, make one from a printer catalog: `new PrintDialog(catalog, new PrintPreview(new PdfiumRasterizer()))`.

## Print a document

Call it from the UI thread, such as when a Print button is pressed, with the window it belongs to:

```csharp
// Open until the dialog closes: it is read for the preview, and again to print
await using FileStream pdf = File.OpenRead(path);

dialog.JobName = Path.GetFileName(path);
IPrintJob? job = await dialog.PrintAsync(owner, PrintSource.FromContent(PrintContent.FromPdf(pdf)));

return job is not null; // Null when the user cancelled
```

The dialog stays open until the job is sent. If that fails, it says why, and the user can change something or choose another printer and try again. The job it returns can be [followed](/docs/guides/print-options-and-jobs/) like any other. It may also be a file the user [saved instead](#save-as-pdf).

It prints PDFs, images, text and raw data. Raw data, such as ZPL, has no preview, and only the settings that suit it are shown.

### A document made for the paper

If your app lays the document out itself, give the dialog a function instead. It is called again whenever the user changes a setting, with the options as they are then, so the document fits the paper they picked:

```csharp
PrintSource source = PrintSource.Create((options, cancellationToken) =>
{
	// On a background thread, so leave the app's controls alone here
	PageSettings page = PageSettings.For(options.MediaSize ?? MediaSize.A4);
	byte[] pdf = MakingDocuments.PackingSlip(page, order).ToPdf();

	return Task.FromResult(PrintContent.FromPdf(new MemoryStream(pdf)));
});

dialog.JobName = $"Packing slip {order.Number}";

return await dialog.PrintAsync(owner, source);
```

`options.MediaSize` is the printer's default paper until the user chooses one, or `null` when the printer doesn't say what that is. Read anything the function needs from your window before you open the dialog, and give a new stream each time; the dialog disposes it. `PackingSlip` is from [Making documents](/docs/guides/making-documents/).

If the function gives something other than a PDF, say so: `PrintSource.Create(function, DocumentFormat.Png)`.

## Save as PDF

**Save as PDF…**, at the bottom of the dialog, saves the document instead of printing it. It works without a printer. The arrow beside it opens a menu with a second way:

| | Save as PDF… | Save with selected print settings… |
|---|---|---|
| **What is saved** | The whole document. A PDF is copied byte for byte | What the preview shows: the pages chosen, their paper and orientation, several to a sheet, a booklet, in grey |
| **Links, bookmarks, title, accessibility tags** | Kept | Lost |
| **Signature and password** | Kept | A signature is no longer valid. A PDF with a password, or protected against changes or copying, can't be saved this way |
| **What it needs** | Nothing more | A printer, and `Latiprimere.Rendering.Pdfium` |

Text stays text in both. An image or text has no paper of its own, so it is saved on the paper chosen in the dialog. A document your app makes for the paper is made for it with `PrintOptions.Default`, but for the paper and the job's name.

Saving gives your app a job too, so code that only checks for `null` keeps working. The job has already finished, and its printer isn't in the catalog. Ask it for `SavedPdf` to tell the two apart:

```csharp
IPrintJob? job = await dialog.PrintAsync(owner, source);

// Saved as a PDF instead: a job too, which has finished
if (job?.GetFeature<SavedPdf>() is SavedPdf saved)
{
	return $"Saved as {saved.FileName}"; // saved.LocalPath is where, if the system says
}

return job is null ? "Nothing was printed" : $"Sent to the printer as job {job.Id}";
```

Set `OffersSaveAsPdf` to `false` in an app whose documents shouldn't be left behind as files, or that insists on settings. A user with a printer that makes PDFs can still print to it. `ChooseAsync` never offers it, nor does raw data.

Good to know about **Save with selected print settings…**:

- **Sheets are saved upright.** Two pages to a sheet lie on their side on portrait paper; the file is turned, so they can be read on a screen.
- **Colours are hidden in a grey file, not removed.** Someone who takes the file apart can find them.
- **A PDF with a hidden layer is refused,** as the layer would show in the new file.
- **Copies, two-sided, trays and staples** mean nothing in a file, and are left out.

## Choose what the user can change

The dialog offers the usual settings, where the printer has them: copies, pages, paper, orientation, colour, two-sided, and under **More settings** the tray, paper type, quality and so on. Office settings such as a PIN, a label printer's settings and the printer's own are left out, as most users would find them confusing. Add them to `OfferedOptions` if yours need them:

```csharp
// Set and not offered: always used, and a printer that can't do it refuses the job or ignores it
dialog.Options = new PrintOptions { Duplex = DuplexMode.LongEdge };
dialog.OfferedOptions &= ~PrintOptionKinds.Duplex;

// Offered where the printer has it, on top of the usual settings
dialog.OfferedOptions |= PrintOptionKinds.ReleasePin;

// The driver's own window could change anything, so leave its button out
dialog.OffersPrinterSettings = false;

// Payslips shouldn't be left behind as files, which would have none of these settings either
dialog.OffersSaveAsPdf = false;
```

What happens to a setting depends on whether it is offered too:

| In `Options` | In `OfferedOptions` | What happens |
|---|---|---|
| Yes | Yes | The user starts from it. On a printer that can't do it, it goes back to the printer's default, and the dialog says so |
| Yes | No | It is always used, and isn't shown. A printer that can't do it refuses the job or ignores it |
| No | Yes | The user starts from the printer's default |

So a setting your app depends on, such as a PIN of its own for a confidential document, belongs in `Options` only.

Setting `Options` or `OfferedOptions` forgets what the user chose before. Set them once, not before each document, unless they have to start afresh.

### The driver's own settings on Windows

On Windows, **Printer settings…** opens the driver's own settings window, for what only the driver can do. The dialog and its preview show what was changed there, where Latiprimere has a name for it. A job with a driver's settings can't have a PIN or the other office settings too; the dialog says so. The driver's settings are used for one job, and the user chooses them again for the next.

**A PIN typed in the driver's window is in the job's options,** inside `VendorOptions["windows:devmode"]`, where it can't be told apart from the driver's other settings. If your app stores the options, or puts the job in the outbox, the PIN is stored too. Set `OffersPrinterSettings` to `false` if that isn't acceptable.

## Start from the same printer next time

The dialog writes nothing to disk. To start from the same printer after a restart, store `PrinterId` once the user has printed, and set it when the app starts:

```csharp
dialog.PrinterId = settings.LastPrinter;   // When the app starts

settings.LastPrinter = dialog.PrinterId;   // After PrintAsync
```

If that printer isn't found, the default printer is chosen, and the dialog says so.

## Only choose, and print later

`ChooseAsync` shows the same dialog, but only gives you what was chosen. Use it to queue the job, for example with the [outbox](/docs/guides/jobs-for-printers-that-are-off/), which waits for a printer that is off:

```csharp
await using FileStream pdf = File.OpenRead(path);
PrintSource source = PrintSource.FromContent(PrintContent.FromPdf(pdf));

if (await dialog.ChooseAsync(owner, source, cancellationToken) is not PrintChoice choice)
{
	return null;
}

// The preview has read the file to its end, so take the document from the choice
PrintContent document = await choice.OpenDocumentAsync(cancellationToken);

await using (document.Content)
{
	return await outbox.EnqueueAsync(choice.Printer.Info.Id, document, choice.Options, cancellationToken);
}
```

**Take the document from the choice,** not from the stream you gave the dialog: the preview has already read that one. To print straight away instead, pass the document to `choice.Printer.SubmitAsync`.

## A preview of your own

`PrintPreviewView` is the dialog's preview as a control, for a window of your own:

```xml
<UserControl xmlns="https://github.com/avaloniaui"
             xmlns:print="using:Latiprimere.Dialogs.Avalonia">

	<print:PrintPreviewView Preview="{Binding Preview}"
	                        Source="{Binding Source}"
	                        Printer="{Binding Printer}"
	                        Options="{Binding Options}" />
</UserControl>
```

- **`Preview`** is the `PrintPreview` you registered, and **`Source`** the document, as for the dialog.
- **`Printer` and `Options`** are the job's. When one changes, the document is laid out again a moment later, off the UI thread. Without a printer, `Options` has to give the paper.
- **`PageNumber` and `PageCount`** say which page is shown, and of how many. `PageNumber` can be set and bound both ways.
- **`Error`** is what kept the document from being shown, for your log. The control shows its message to the user.

Pages that won't print are faded, and the edges the printer can't print on are marked. Where CUPS or the printer lays the document out, the preview is close, not exact: see [How exact it is](/docs/guides/previewing-a-print/#how-exact-it-is).

## Languages

The dialog follows `CultureInfo.CurrentUICulture`, which is the computer's language unless your app sets another. It is in Dutch when that is Dutch, and otherwise in English. If your app has one language only, set it before the first window opens, or the dialog may be in another:

```csharp
CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en");
```

Some text comes from elsewhere and isn't translated: the details of an error, and the names a printer gives its trays and paper types.

## Good to know

- **Passwords and certificates aren't asked for.** The dialog says when a printer needs a sign-in or its certificate isn't trusted. Set both where you [register the print systems](/docs/print-systems/secure-printers/).
- **Cancelling while a job is being sent** stops it where that is still possible. If the printer already has the job and can't cancel it, `PrintAsync` returns the job, as it will print.
- **Closing it from code:** cancel the token you gave. `PrintAsync` and `ChooseAsync` then throw `OperationCanceledException`; when the user cancels, they return `null`.
- **One at a time:** opening a dialog that is already open throws `InvalidOperationException`.
- **Keyboard and screen readers:** every setting can be reached and has a name. Enter prints and Esc cancels.
- **Native AOT and trimming** work, translations included.
