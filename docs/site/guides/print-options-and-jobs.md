---
title: Print options and following jobs
description: Choose copies, pages, two-sided printing, quality and paper, print booklets, charge a job to an account or release it with a PIN, print images, text and password-protected PDFs, follow a job and what it used or follow a printer, cancel, hold, release, restart and reorder a job, find it again after a restart, and list a printer's queue.
sidebar:
  order: 1
---

`SubmitAsync` takes the document and a `PrintOptions`. Options left at their defaults use the printer's own settings, so `PrintOptions.Default` prints one copy the way the printer is set up.

## Print options

| Option        | Values                                                     | Default                        |
| ------------- | ---------------------------------------------------------- | ------------------------------ |
| `JobName`     | The name shown in print queues                             | Chosen by the print system     |
| `Copies`      | 1 or more                                                  | 1                              |
| `Duplex`      | `OneSided`, `LongEdge` or `ShortEdge`                      | `PrinterDefault`               |
| `Orientation` | `Portrait`, `Landscape`, `ReverseLandscape` or `ReversePortrait` | `PrinterDefault`         |
| `MediaSize`   | One of the printer's paper sizes                           | `null`: the printer's default  |
| `ColorMode`   | `Color`, `Monochrome`, `Auto` or `BiLevel`                 | `PrinterDefault`               |
| `Scaling`     | `Fit`, `Fill` or `None`, for images                        | `PrinterDefault`               |
| `InputTray`   | One of the printer's trays                                 | `null`: the printer's default  |
| `MediaType`   | One of the printer's kinds of paper, such as labels        | `null`: the printer's default  |
| `Borderless`  | `true` to print to the edge of the paper, where the printer can | `false`                   |
| `PageRanges`  | Pages to print, such as `[new PageRange(2, 5)]`            | Empty: every page              |
| `Collate`     | `true` for whole copies in turn, `false` for each page's copies together | `null`: whole copies in turn |
| `Quality`     | `Draft`, `Normal` or `High`                                | `PrinterDefault`               |
| `Finishings`  | Staples, holes or a fold, as `Finishing` values            | Empty: the printer's default   |
| `OutputBin`   | One of the printer's output bins                           | `null`: the printer's default  |
| `OutputFile`  | A file to print to instead of the printer (Windows only)   | `null`: print normally         |
| `Hold`        | `true` to keep the job waiting until it's released: see [Hold, release, restart and reorder a job](#hold-release-restart-and-reorder-a-job) | `false` |
| `Priority`    | 1 to 100, with 100 printed first                           | `null`: the print system's default |
| `Booklet`     | `true` to print a booklet: see [A booklet](#a-booklet)     | `false`                        |
| `AccountId`, `AccountingUserId` | The account to charge, and the person charged: see [Charge a job, or release it with a PIN](#charge-a-job-or-release-it-with-a-pin) | `null`: none |
| `ReleasePin`  | A PIN to enter at the printer before it prints the job     | `null`: printed at once        |
| `BannerPages` | `None`, `Start`, `End` or `Both`: banner pages before or after the job | `PrinterDefault`   |
| `OptimizeFor` | `Auto`, `Text`, `Graphics`, `TextAndGraphics` or `Photo`: what the pages hold, so the printer renders them to suit | `PrinterDefault` |
| `Darkness`, `PrintSpeed`, `MediaTracking` | For label printers: see [Labels and receipts](/docs/guides/labels-and-receipts/#darkness-speed-and-finding-each-label) | The printer's own |
| `VendorOptions` | Anything else the printer offers, by key: see below      | Empty                          |

For two-sided printing, `LongEdge` turns pages like a book, and `ShortEdge` flips them like a notepad, which suits landscape pages. Take `MediaSize` and `InputTray` from the printer's capabilities, as [Reading printer capabilities](/docs/guides/printer-capabilities/#paper-size-trays-and-colour) shows: they only mean something to the printer that reported them. Check that a size can be printed to the edge before setting `Borderless`, as [Where the printer can print](/docs/guides/printer-capabilities/#where-the-printer-can-print-and-borderless-printing) shows. `OutputFile` is for virtual printers such as Microsoft Print to PDF: see [CUPS servers and the Windows spooler](/docs/print-systems/cups-and-windows/).

### Orientation and colour

| Orientation        | The page's content                                                  |
| ------------------ | ------------------------------------------------------------------- |
| `Portrait`         | upright                                                             |
| `Landscape`        | turned a quarter: anticlockwise, its top along the paper's left edge, as IPP defines it |
| `ReverseLandscape` | turned the other way from `Landscape`: clockwise, its top along the paper's right edge |
| `ReversePortrait`  | upside down                                                         |

The reverse orientations suit labels that come out upside down for how they are fed or applied, and envelopes fed flap first. Where Latiprimere lays the pages out, for images and text, for PDFs it renders as raster, and for everything on the Windows spooler, it turns them itself, so every printer and driver can; a JPEG a printer would take as it is is laid out as a PDF when the printer doesn't list the orientation. A PDF sent to a printer or CUPS queue as it is goes with IPP's `orientation-requested`, and is turned only if the printer lists the orientation in its capabilities. Raw data is sent as it is. A Windows driver turns landscape whichever way it does, some clockwise; reverse landscape is always the other way on the same printer.

| Colour mode   | What prints                                                                                     |
| ------------- | ----------------------------------------------------------------------------------------------- |
| `Color`       | colour                                                                                          |
| `Monochrome`  | shades of grey                                                                                  |
| `Auto`        | each page in colour or grey as its content needs, so a page of black text uses no colour ink    |
| `BiLevel`     | black and white only, with no grey: text, lines and barcodes print with sharp edges             |

`Auto` goes to a network printer or CUPS queue as IPP's `auto` where it lists it, and to one that doesn't, as nothing, so it prints in its default. On Windows, Latiprimere checks each page for colour and sets the driver to colour or monochrome page by page; a driver that won't switch between pages keeps its setting for the rest of the job, which is logged. A Windows queue whose network printer can't do an orientation or colour mode asked for, as it doesn't list it, prints the job through its driver rather than sending it to the printer. `BiLevel` is what label and receipt printers print: where Latiprimere renders the pages, each pixel is made black or white at half grey, without smoothing, so photographs look stark; use `Monochrome` for them. A printer that lists only `bi-level`, as label printers do, is sent `Monochrome` as `bi-level` too.

:::note[Orientation and PDFs on CUPS]
On Windows, and wherever Latiprimere renders the pages as raster, `Landscape` turns a portrait page and shrinks it to fit across the paper. CUPS queues and network printers are sent the setting as IPP's `orientation-requested`, with `print-scaling` set to `auto-fit` so that a turned page is shrunk to fit rather than cut off, but what they do with a PDF is up to them: in testing, CUPS 2.4 on Linux kept a portrait PDF portrait. On a Mac's own CUPS, which would cut off a turned page's ends, Latiprimere turns and shrinks the pages itself if `Latiprimere.Rendering.Pdfium` is registered. To be sure of landscape, make the PDF's pages landscape. See [CUPS servers and the Windows spooler](/docs/print-systems/cups-and-windows/#turning-pdf-pages).
:::

`PageRanges` counts pages from 1, in order and without overlapping; `new PageRange(3, int.MaxValue)` prints from page 3 to the end. Where Latiprimere renders the pages, on the Windows spooler or as raster, only those are rendered; a printer or CUPS queue sent the PDF as it is is asked for them. Raw data's pages can't be seen, so a raw job with page ranges is refused with `NotSupportedException`.

For labels and receipts, `MediaSize.Custom(width, height)` makes a size in millimetres, which a printer takes when it is inside one of its `CustomMediaSizes`:

```csharp
PrintOptions label = new PrintOptions { MediaSize = MediaSize.Custom(102, 152) };
```

Finishings and output bins aren't applied by the Windows spooler yet: a Windows printer refuses a job that sets them with `NotSupportedException`, rather than printing without them. Its driver's stapling and bins are reached with `windows:feature:` [vendor options](/docs/guides/vendor-options/).

`Scaling` sizes an image on the paper. `Fit` fills the paper within 5 mm margins, or the printer's own where they are larger, and the whole paper when the job is `Borderless`. `Fill` covers it, cutting off what overhangs. `None` prints the image at its own size, from the resolution it gives, or 96 dpi if it gives none. `PrinterDefault` shrinks an image larger than the paper and leaves a smaller one at its own size. An image is turned as its EXIF orientation says, and printed landscape when it is wider than tall, unless you set `Orientation`. A PNG's transparent parts print as the paper's white.

```csharp
using FileStream photo = File.OpenRead("photo.jpg");

IPrintJob job = await printer.SubmitAsync(PrintContent.FromJpeg(photo), new PrintOptions { Scaling = ScalingMode.Fit });
```

Text, from `PrintContent.FromText`, is set in Courier at 10 points within half-inch margins, or the printer's own where they are larger, on portrait pages unless you set `Orientation`. Long lines wrap at a space, tabs stop every 8 columns, and a form feed starts a new page. Text that makes more than 10,000 pages is refused with `PrintException`. CUPS lays text out its own way.

```csharp
IPrintJob job = await printer.SubmitAsync(PrintContent.FromText("Order 1042\nTotal\t€42.50"), PrintOptions.Default);
```

A password-protected PDF is printed with its password:

```csharp
IPrintJob job = await printer.SubmitAsync(PrintContent.FromPdf(document, password), PrintOptions.Default);
```

The password is never logged. Where Latiprimere renders the PDF, on the Windows spooler or as raster, it opens the PDF with it. A network printer that takes PDF is sent the password with the document if it says it takes one, and otherwise the pages as raster. A CUPS queue, which Latiprimere can't send raster, refuses the job with `NotSupportedException` unless it takes passwords. A wrong password fails the job with a `PrintException` before anything prints.

Setting `Copies` below 1 throws `ArgumentOutOfRangeException`. A printer that doesn't support a setting may ignore it or reject the job, depending on the print system: [Reading printer capabilities](/docs/guides/printer-capabilities/) shows how to check first.

### Vendor options

`VendorOptions` sets what the typed options don't cover, such as a printer's or driver's own settings, by keys such as `ipp:print-rendering-intent` = `perceptual` or `windows:parameter:ns0000:JobDarkness` = `2`. Each key starts with the print system that reads it, and each print system ignores the others' keys. A key that sets something a typed option sets for the same job, such as `ipp:copies` with `Copies`, is refused with `ArgumentException`.

The keys, how to list the ones a printer takes, and Windows Print Tickets are in [Vendor options and Windows Print Capabilities](/docs/guides/vendor-options/).

`PrintOptions` is a record, so you can start from the defaults and change one thing:

```csharp
PrintOptions threeCopies = PrintOptions.Default with { Copies = 3 };
```

## Print with options and follow the job

This prints two double-sided copies in landscape and reports progress, for at most five minutes:

```csharp
static async Task PrintWithOptionsAsync(IPrinter printer, string pdfPath)
{
	PrintOptions options = new PrintOptions
	{
		JobName = "Quarterly report",
		Copies = 2,
		Duplex = DuplexMode.LongEdge,
		Orientation = PageOrientation.Landscape,
	};

	using FileStream document = File.OpenRead(pdfPath);
	IPrintJob job = await printer.SubmitAsync(PrintContent.FromPdf(document), options);

	using CancellationTokenSource timeout = new CancellationTokenSource(TimeSpan.FromMinutes(5));

	try
	{
		await foreach (PrintJobStatus status in job.WatchStatusAsync(timeout.Token))
		{
			string pages = status.PagesCompleted is int count ? $", {count} pages printed" : string.Empty;

			Console.WriteLine($"{status.State}{pages} {status.StateMessage}");
		}
	}
	catch (OperationCanceledException) when (timeout.IsCancellationRequested)
	{
		Console.WriteLine("Stopped following the job. It may still print.");
	}
}
```

## Print some of the pages

This prints pages 2 and 3, two copies collated, at draft quality where the printer offers it:

```csharp
static async Task PrintPagesAsync(IPrinter printer, string pdfPath)
{
	PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync();

	PrintOptions options = new PrintOptions
	{
		PageRanges = [new PageRange(2, 3)],
		Copies = 2,
		Quality = capabilities.PrintQualities.Contains(PrintQuality.Draft) ? PrintQuality.Draft : PrintQuality.PrinterDefault,
	};

	using FileStream document = File.OpenRead(pdfPath);
	IPrintJob job = await printer.SubmitAsync(PrintContent.FromPdf(document), options);

	Console.WriteLine($"Printing pages 2 and 3 as job {job.Id}");
}
```

Copies come out collated, as whole copies in turn: 2, 3, 2, 3. With `Collate = false`, each page's copies come out together: 2, 2, 3, 3.

## Several pages on a sheet, and the resolution

This prints a handout, four pages on each sheet, at 600 dpi where the printer offers it:

```csharp
static async Task PrintHandoutAsync(IPrinter printer, string pdfPath)
{
	PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync();
	PrintResolution dpi600 = PrintResolution.Symmetric(600);

	PrintOptions options = new PrintOptions
	{
		PagesPerSheet = 4,
		Resolution = capabilities.Resolutions.Contains(dpi600) ? dpi600 : null,
	};

	using FileStream document = File.OpenRead(pdfPath);
	IPrintJob job = await printer.SubmitAsync(PrintContent.FromPdf(document), options);

	Console.WriteLine($"Printing four pages to a sheet as job {job.Id}");
}
```

**`PagesPerSheet`** takes any count from 1 to 100. Latiprimere lays the pages out in a grid that gives them the most room, turning them a quarter when that fits better, left to right and top to bottom as the sheet is read. Each page is shrunk to fit its place, never enlarged. Page ranges choose the pages before they're placed, and copies and two-sided printing count the sheets.

Who places the pages depends on the printer:

- **Windows:** Latiprimere places them, through any driver, so `MaxPagesPerSheet` is 100. Don't also set the driver's own `windows:feature:psk:DocumentNUp`: a job with both is refused.
- **Network printers:** a PDF the printer takes is sent as it is, with `number-up`, when the printer lists the count in `PagesPerSheet`. Otherwise Latiprimere renders it and places the pages itself, which needs a PDF rasteriser and a raster format the printer takes; `MaxPagesPerSheet` says whether it can. A job neither can do is refused before anything is sent.
- **CUPS:** the queue places the pages, so only the counts in `PagesPerSheet` work.
- **Raw data:** its pages can't be seen, so more than one a sheet is refused.

**`Resolution`** is in dots per inch, the same across and down, or different, as in `new PrintResolution(600, 1200)`. A printer that lists its resolutions in `Resolutions` is refused one it doesn't list, and one above the render limit (`MaxRenderDpi`) is refused where Latiprimere renders the pages, as they'd print at less than asked. On Windows, a driver keeps quality and resolution in one setting, so a job that sets both is sent the resolution; `WindowsOptions.QualityWithResolution` can choose the quality instead.

The preview shows the sheets as they'll print.

## A booklet

`Booklet` prints two pages on each side of the sheet, two-sided on the short edge, in the order that reads right once the sheets are stacked and folded in half:

```csharp
static async Task PrintBookletAsync(IPrinter printer, string pdfPath)
{
	PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync();

	if (capabilities.SupportsBooklet != true)
	{
		Console.WriteLine($"{printer.Info.Name} can't print booklets.");

		return;
	}

	// Two pages on each side, two-sided on the short edge, in the order that folds into a booklet
	PrintOptions options = new PrintOptions { Booklet = true, Duplex = DuplexMode.ShortEdge };

	using FileStream document = File.OpenRead(pdfPath);
	IPrintJob job = await printer.SubmitAsync(PrintContent.FromPdf(document), options);

	Console.WriteLine($"Printing a booklet as job {job.Id}");
}
```

The pages, after any page ranges, are padded with blank pages to a multiple of four, and each copy is a whole booklet. Who lays it out depends on the printer, as for several pages on a sheet:

- **Windows:** Latiprimere lays it out, through any driver that prints two-sided. A queue that prints one side only refuses a booklet, unless it is written to a file with `OutputFile`, as Microsoft Print to PDF does: the file holds the sides, to print two-sided later.
- **Network printers:** a printer that makes booklets itself, listing `booklet` or `signature` for `imposition-template`, is sent the PDF as it is and asked for one. Otherwise Latiprimere renders it and lays it out, which needs a PDF rasteriser, a raster format the printer takes, and `two-sided-short-edge` in its `sides-supported`.
- **CUPS:** refused. CUPS queues don't list `imposition-template`, and Latiprimere doesn't lay pages out for CUPS.

`SupportsBooklet` says which. A booklet needs two-sided printing, as each side printed on a sheet of its own couldn't be folded, so `SupportsBooklet` is `false` for a printer that prints one side only, unless it makes booklets itself. A job neither can lay out is refused with `NotSupportedException` before anything is sent, and so is raw data, whose pages can't be seen. `Booklet` with more than one page per sheet, with `Duplex` other than `ShortEdge` or `PrinterDefault`, or with `Collate = false` is refused with `ArgumentException`. Folding and stapling are finishings to add, such as `Finishing.Fold`. The preview shows the sides as they'll print.

## Several documents in one job

`SubmitAsync` takes a list of documents too, printed in order as one job, such as a cover sheet before a report:

```csharp
static async Task PrintWithCoverSheetAsync(IPrinter printer, string pdfPath)
{
	PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync();

	if (capabilities.SupportsMultipleDocuments != true)
	{
		Console.WriteLine($"{printer.Info.Name} can't print several documents in one job.");

		return;
	}

	// A cover sheet, then the report: one job, so they come out together, and two copies are two whole sets
	PrintContent cover = PrintContent.FromText($"Report for the board{Environment.NewLine}{DateTime.Now:D}");

	using FileStream report = File.OpenRead(pdfPath);
	IPrintJob job = await printer.SubmitAsync([cover, PrintContent.FromPdf(report)], new PrintOptions { Copies = 2, Duplex = DuplexMode.LongEdge }, CancellationToken.None);

	Console.WriteLine($"Printing the cover sheet and report as job {job.Id}");
}
```

The documents share the job's options. Each starts on a new sheet: where the job prints two-sided, or several pages to a sheet, a document that ends partway through a sheet is followed by blank pages. Copies are whole sets, and finishings such as stapling apply to the set.

Latiprimere combines PDFs, images and text into one PDF, laying images and text out on the job's paper first, and sends that as one document. CUPS would otherwise copy and staple each document on its own, and most printers take one document a job. Combining needs the Latiprimere.Rendering.Pdfium package, as rendering PDFs as raster does; without it, a job of several such documents is refused with `NotSupportedException`. CUPS, which renders the pages itself, takes it to combine: from `AddLatiprimerePdfium()` with `AddLatiprimereCups()`, or as `CupsPrintSystemFactory.Create(options, new PdfiumRasterizer(), loggerFactory)`. `SupportsMultipleDocuments` says whether a printer can. A PDF with a hidden layer can't be combined, as the layer would print, nor can one with a form field on a layer that may be hidden: the job is refused with a `PrintException` that names the document, so print that one as a job of its own.

- **Windows:** one GDI document, so one job in the queue, or one job to the queue's IPP printer.
- **Network printers and CUPS:** one PDF, or one raster document for a printer that takes no PDF.
- **Raw data:** several raw documents go in one job, on every print system that takes raw data, port 9100 printers included, with no combiner. A printer or CUPS queue that takes several documents in a job, listing Create-Job and Send-Document, is sent each as a document of its own when one copy is asked for. With more copies they go in one upload, as a CUPS queue sent them separately prints each document's copies together; if one is refused, or the submission is cancelled, the job is cancelled on the printer, so half a set doesn't print. Elsewhere they go one after another in one upload, which a printer prints the same way. Raw data can't be mixed with other formats, as its pages can't be seen. On Windows, copies of raw data need streams that can seek, as the set is read again for each copy.

`PageRanges`, `Booklet` and `Collate = false` are refused with `NotSupportedException` for a job of several documents; print the documents as jobs of their own to use them. A list of one document prints as that document alone. The preview takes one document.

## Charge a job, or release it with a PIN

Office printers can charge a job to an account, print banner pages to find it in the tray, and hold it until a PIN is entered at the printer, so that nobody else picks it up. This charges a job to an account, uses the PIN only where the printer takes one that long, and reports what the job used:

```csharp
static async Task PrintChargedAsync(IPrinter printer, string pdfPath, string account, string? pin)
{
	PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync();

	PrintOptions options = new PrintOptions
	{
		AccountId = capabilities.SupportsAccountId == true ? account : null,
		ReleasePin = pin is not null && capabilities.MaxReleasePinLength >= pin.Length ? pin : null,
		BannerPages = capabilities.BannerPages.Contains(BannerPages.Start) ? BannerPages.Start : BannerPages.PrinterDefault,
	};

	using FileStream document = File.OpenRead(pdfPath);
	IPrintJob job = await printer.SubmitAsync(PrintContent.FromPdf(document), options);

	PrintJobStatus? last = null;

	await foreach (PrintJobStatus status in job.WatchStatusAsync())
	{
		last = status;
	}

	// Each count is null where the print system doesn't give it
	string sides = last?.ImpressionsCompleted is int impressions ? $"{impressions} sides" : "sides not counted";
	string sheets = last?.SheetsCompleted is int used ? $"{used} sheets" : "sheets not counted";

	Console.WriteLine($"Job {job.Id} {last?.State}: {sides}, {sheets}");

	if (last?.ColorImpressionsCompleted is int color && last.MonochromeImpressionsCompleted is int black)
	{
		Console.WriteLine($"{color} in colour, {black} in black");
	}
}
```

- **A printer that doesn't list a setting** is refused it with `NotSupportedException` before anything is sent, naming the setting, so a job is never printed without the PIN asked for, or charged to no account. A printer that lists nothing about a setting is taken not to have it. Its `ipp:` vendor key still works alone, for a printer that takes the attribute without listing it.
- **The PIN** is sent only over an encrypted connection (`ipps://`), unless `AllowJobPasswordOverPlainIpp` allows it; otherwise the job is refused with `PrintException`. It's sent as it is, since hashing a PIN of a few digits would protect little. One longer than `MaxReleasePinLength`, or of characters the printer says it can't take, is refused. `PrintOptions.ToString()` writes it as `(set)`.
- **`AccountingUserId`** names the person charged, where that isn't the person signed in.
- **Banner pages on CUPS** are sent as CUPS's own names, one for the start and one for the end, so a CUPS queue offers `End` and `Both` wherever it's reached from: through CUPS, as a plain IPP printer, or behind a Windows queue.
- **Text:** the PIN, the account and the person charged are each at most 255 bytes of UTF-8, and can't be empty or hold a control character such as a tab or a line break. Each is refused with `ArgumentException` when it's set, and the message never repeats the text.
- **Windows:** a queue applies these only when the job goes to the queue's IPP printer (`WindowsOptions.PrintPdfOverIpp`). A job that can't go there is refused, a PIN with `PrintException` and the rest with `NotSupportedException`, rather than printed without them. The capabilities come from that printer, so they hold only for jobs that can go to it. A job goes through the queue instead when it:
  - is raw data;
  - prints to `OutputFile`, picks an `InputTray`, or sets a `windows:` vendor option, which only the queue applies;
  - asks for something that printer can't do, such as a `Hold`, a `Priority`, a `Booklet` it doesn't make itself, pages per sheet it doesn't place, or `ColorMode.Auto` it doesn't list;
  - is text or an image the printer can't take as raster, such as without a paper size.

  The refusal names what kept the job off the printer, so you can change that or leave the setting unset.

## Job states

`WatchStatusAsync` reports the job's status each time its state, message, reasons or page count changes, never twice the same. It ends after the first final state. The Windows spooler signals each change, so a Windows job is reported as it changes; CUPS and network printers are asked every half second, or at the interval you give.

| State        | Meaning                                                          | Final |
| ------------ | ---------------------------------------------------------------- | ----- |
| `Pending`    | Waiting in the queue                                             |       |
| `Held`       | Held in the queue until someone releases it                      |       |
| `Processing` | Being processed or printed                                       |       |
| `Stopped`    | Stopped part-way, for example because the printer needs attention |      |
| `Completed`  | Printed                                                          | Yes   |
| `Canceled`   | Cancelled                                                        | Yes   |
| `Aborted`    | Ended by the print system because of an error                    | Yes   |
| `Unknown`    | The print system didn't say                                      | Only with `IsEndUnknown` |

Each `PrintJobStatus` also has:

- **`StateMessage`:** the print system's own explanation, such as "Media empty", when it gives one. For a network printer or a CUPS queue that gives none, Latiprimere explains its reason instead, when it knows it: "The job was cancelled at the printer.", or "The printer can't print the job with the options chosen.";
- **`StateReasons`:** why the job is in its state, as IPP `job-state-reasons` keywords such as `job-canceled-at-device`, `aborted-by-system` or `printer-stopped`, for code to act on. Network printers and CUPS give them; the Windows spooler doesn't, except for jobs it sends to a queue's IPP printer, so the list is empty there;
- **`PagesCompleted`:** pages printed so far, or `null` if the print system doesn't count them;
- **`ImpressionsCompleted`**, **`SheetsCompleted`**, **`ColorImpressionsCompleted`** and **`MonochromeImpressionsCompleted`:** what the job used: sides printed, sheets of paper, and the sides printed in colour and in black alone, each `null` where the print system doesn't count it. A job the printer or spooler no longer lists keeps the counts read once it had finished, and has none if it was last read while it still printed, as those would undercount it. The Windows spooler removes a job as soon as it prints, so a Windows job's counts are often `null` once it has gone;
- **`IsTerminal`:** whether the state is final;
- **`IsEndUnknown`:** whether an `Unknown` job has ended without anyone knowing how. `IsTerminal` is then `true` as well, and following it ends. It may have printed, so have someone look before printing it again. Only jobs [printed to an office from the cloud](/docs/guides/cloud-printing/), and network printers that say a job ended but not how, give it.

Where each count comes from:

| Count                       | Network printers and CUPS                        | Windows                         |
| --------------------------- | ------------------------------------------------ | ------------------------------- |
| `PagesCompleted`            | `job-impressions-completed`                      | The spooler's pages printed     |
| `ImpressionsCompleted`      | `job-impressions-completed`                      | The spooler's pages printed: one page is one side, as Latiprimere draws them. Not counted for raw data, nor for a job found by its ID or listed |
| `SheetsCompleted`           | `job-media-sheets-completed`                     | Not counted                     |
| `ColorImpressionsCompleted`, `MonochromeImpressionsCompleted` | `job-impressions-completed-col`, where its members add up to the sides printed | Not counted |

A printer reports only what it counts, and many count only some of these, so expect `null`s. Which printers report the sheets and the colour split hasn't been tried yet. AppSocket printers report none.

:::caution[Always set a timeout]
A job whose state the print system can't report is `Unknown`, which isn't final, so following it would never end. Pass a cancellation token with a timeout, as above. Cancelling it stops *following* the job; the job itself carries on.
:::

To wait for the result rather than show each step, keep the last status. This checks every two seconds instead of the default half second:

```csharp
static async Task<bool> WaitForJobAsync(IPrintJob job, CancellationToken cancellationToken)
{
	PrintJobStatus? finalStatus = null;

	await foreach (PrintJobStatus status in job.WatchStatusAsync(TimeSpan.FromSeconds(2), cancellationToken))
	{
		finalStatus = status;
	}

	return finalStatus?.State == PrintJobState.Completed;
}
```

For a single check, call `job.GetStatusAsync()`.

## Follow a printer

`IPrinter.WatchStatusAsync` reports the printer's state each time it changes, such as when it runs out of paper or is paused, until you cancel it. The Windows spooler signals each change; CUPS and network printers are asked every five seconds, or at the interval you give.

```csharp
static async Task FollowPrinterAsync(IPrinter printer, CancellationToken cancellationToken)
{
	try
	{
		await foreach (PrinterStatus status in printer.WatchStatusAsync(cancellationToken))
		{
			string reasons = status.StateReasons.Count > 0 ? $" ({string.Join(", ", status.StateReasons)})" : string.Empty;

			Console.WriteLine($"{status.State}{reasons} {status.StateMessage}");
		}
	}
	catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
	{
		Console.WriteLine("Stopped following the printer.");
	}
}
```

Each `PrinterStatus` has the `State` (`Idle`, `Processing`, `Stopped` or `Unknown`), the print system's `StateMessage`, `StateReasons` as IPP `printer-state-reasons` keywords such as `media-empty-error`, and `IsAcceptingJobs`. A printer doesn't finish, so the token is the only way to stop: it's required here, where following a job can do without one. For a single check, call `printer.GetStatusAsync()`.

## Supplies and alerts

A printer's status also lists its supplies, such as toner, ink cartridges and waste tanks, with how full each is. This reports them, and the alerts among the printer's reasons:

```csharp
static async Task ReportSuppliesAsync(IPrinter printer, CancellationToken cancellationToken)
{
	PrinterStatus status = await printer.GetStatusAsync(cancellationToken);

	if (status.Supplies.Count == 0)
	{
		Console.WriteLine("The printer reports no supplies.");
	}

	foreach (PrinterSupply supply in status.Supplies)
	{
		string level = supply.Level is int percent ? $"{percent}%" : "level unknown";
		string fills = supply.IsReceptacle ? ", fills as it prints" : string.Empty;

		Console.WriteLine($"{supply.Name} ({supply.Type}): {level}{fills}");
	}

	foreach (string reason in status.StateReasons.Where(reason => reason.EndsWith("-warning", StringComparison.Ordinal) || reason.EndsWith("-error", StringComparison.Ordinal)))
	{
		Console.WriteLine($"Alert: {reason}");
	}
}
```

Each `PrinterSupply` has:

- **`Name`:** the printer's name for it, such as "Black Cartridge".
- **`Type`:** what it is, as an IPP keyword: `toner`, `ink`, `ink-cartridge`, `toner-cartridge`, `waste-toner`, `waste-ink`, `opc`, `fuser`, `staples` and others. Printers may give their own, so treat ones you don't know as `other`.
- **`Level`:** how full it is, from 0 to 100 percent, or `null` when the printer doesn't know.
- **`IsReceptacle`:** `true` for a supply that fills as the printer works, such as a waste tank. For these, a high level means it needs emptying.
- **`Colors`:** its colours as `#RRGGBB`, several for a tri-colour cartridge, for drawing a level in its colour.

Where they come from:

| Print system | Supplies |
|---|---|
| Network printers (IPP) | The printer's `printer-supply` attribute, or CUPS's `marker-*` attributes when it gives no `printer-supply`. Read with the status, in the same request |
| CUPS | The queue's `marker-*` attributes. CUPS learns them from the printer only while printing a job, so they may be as old as the last job |
| Windows | The queue's printer over IPP, with `WindowsOptions.PrintPdfOverIpp` on, or else the driver, through bidirectional communication, which WSD queues and some vendors' drivers answer. Read at most once a minute, and a status waits for them at most five seconds, as both may ask the printer over the network |

A printer that reports none gives an empty list, as do Windows drivers that don't support bidirectional communication, such as Microsoft's class drivers.

Following a printer with `WatchStatusAsync` reports a new status when a supply's level changes, as well as when its state does.

### Alerts

A printer's alerts are its `StateReasons`. Each keyword ends with how serious it is: `-error` stops printing, `-warning` needs attention soon, and `-report` is for information. The common ones:

| Reason | Meaning |
|---|---|
| `media-empty-error`, `media-needed-error` | Out of paper, or the paper the job needs isn't loaded |
| `media-jam-error` | A paper jam |
| `toner-low-warning`, `toner-empty-error` | Toner is low, or has run out |
| `marker-supply-low-warning`, `marker-supply-empty-error` | Ink or another supply is low, or has run out |
| `marker-waste-almost-full-warning`, `marker-waste-full-error` | The waste tank needs emptying |
| `door-open-error`, `cover-open-error` | A door or cover is open |
| `offline-report` | The printer isn't reachable, as a Windows queue whose printer is off reports |
| `paused` | The queue has been paused |

Windows gives the reasons that match the spooler's status flags, such as `toner-low-warning` and `media-empty-error`, but no `-report` reasons beyond `offline-report`.

## Cancel a job

`CancelAsync` asks the print system to cancel the job. It returns `true` if the cancellation was accepted, after which the job reports `Canceled`, and `false` if the job had already finished. This cancels a job that hasn't finished within a minute:

```csharp
static async Task CancelIfSlowAsync(IPrintJob job)
{
	using CancellationTokenSource timeout = new CancellationTokenSource(TimeSpan.FromMinutes(1));

	try
	{
		await foreach (PrintJobStatus status in job.WatchStatusAsync(timeout.Token))
		{
			Console.WriteLine(status.State);
		}
	}
	catch (OperationCanceledException) when (timeout.IsCancellationRequested)
	{
		bool cancelled = await job.CancelAsync();

		Console.WriteLine(cancelled ? "Cancelled the job." : "The job had already finished.");
	}
}
```

Pages already sent to the printer may still come out. A print system that can't cancel jobs throws `NotSupportedException`.

The cancellation token you pass to `SubmitAsync` works the same way: it cancels sending the job, but not a job the print system has already accepted. Use `CancelAsync` for that.

## Hold, release, restart and reorder a job

A job can be held until your application releases it, as when a document should print only once the user is at the printer. Set `Hold` when you submit it, and call `ReleaseAsync` when it should print:

```csharp
static async Task PrintHeldThenReleaseAsync(IPrinter printer, string pdfPath)
{
	// Not every printer can hold a job, and one that can't refuses it rather than printing it at once
	PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync();

	if (capabilities.SupportsHoldingJobs == false)
	{
		Console.WriteLine($"{printer.Info.Name} can't hold jobs.");

		return;
	}

	PrintOptions options = new PrintOptions { JobName = "Signed contract", Hold = true };

	using FileStream document = File.OpenRead(pdfPath);
	IPrintJob job = await printer.SubmitAsync(PrintContent.FromPdf(document), options);

	PrintJobStatus held = await job.GetStatusAsync();
	Console.WriteLine($"Job {job.Id} is {held.State}.");

	// Later, when the user is at the printer, or the paper is loaded
	bool released = await job.ReleaseAsync();
	Console.WriteLine(released ? "Released it." : "It wasn't held any more.");

	using CancellationTokenSource timeout = new CancellationTokenSource(TimeSpan.FromMinutes(5));

	try
	{
		await foreach (PrintJobStatus status in job.WatchStatusAsync(timeout.Token))
		{
			Console.WriteLine(status.State);
		}
	}
	catch (OperationCanceledException) when (timeout.IsCancellationRequested)
	{
		Console.WriteLine("Stopped following the job. It may still print.");
	}
}
```

A held job stays held until something releases or cancels it, even after your application stops. `GetJobsAsync` finds it again. There is no time to hold a job until: release it yourself when the time comes.

`IPrintJob` has four members for a job that has been submitted. Each returns `true` when the print system did it, and `false` when the job's state didn't allow it, as `CancelAsync` does:

- **`HoldAsync`** holds a job that is still waiting.
- **`ReleaseAsync`** releases a held job.
- **`RestartAsync`** prints the job again from the start, under the same ID, where the print system still has its document. The job is followed again with a new `WatchStatusAsync`, as the watch that saw it finish has ended.
- **`SetPriorityAsync`** gives a job that hasn't started printing a new priority, from 1 to 100.

This moves a waiting job ahead of the waiting jobs with a lower priority:

```csharp
static async Task MoveAheadAsync(IPrintJob job)
{
	bool moved = await job.SetPriorityAsync(PrintOptions.MaximumPriority);

	Console.WriteLine(moved ? "Moved it ahead of jobs with a lower priority." : "It has started printing, or has finished.");
}
```

`true` means the print system took the new priority, not that the job prints next: other jobs may have the same priority, and on Windows 100 is 99.

They work on jobs found again with `GetJobAsync` too, so an application can release a job it held before a restart. Whose jobs a user may change is the print system's decision, as for cancelling. A job of another user's is usually refused with a `PrintException`.

Ask the printer beforehand with `PrinterCapabilities`: `SupportsHoldingJobs`, `SupportsJobPriority` and `SupportsRestartingJobs` are `true` where it can, `false` where it can't, and `null` where it doesn't say. A print system or printer that can't do something throws `NotSupportedException`. For `Hold` and `Priority` that's before the job is sent. For the four members, it's before anything is sent where Latiprimere knows what the printer lists; otherwise, as for a CUPS queue or most priority changes, the printer refused the request, and the job is unchanged. What each print system does:

| | Windows | CUPS | Network printers (IPP) | Port 9100 |
|---|---|---|---|---|
| `Hold` when submitting | Yes, except with `OutputFile` or on a queue that prints directly | Yes | Where the printer can also release it | No |
| `HoldAsync` | A waiting or printing job | A waiting job | A waiting job, where the printer can | No |
| `ReleaseAsync` | Yes | Yes | Where the printer can | No |
| `RestartAsync` | A job in the queue, or a printed one the queue keeps | A finished, cancelled or stopped job whose files CUPS keeps | Rarely | No |
| `Priority` when submitting | Yes | Yes | Where the printer has more than one priority level | No |
| `SetPriorityAsync` | A job that hasn't started printing | A job that hasn't started printing | Rarely | No |
| Default priority | The queue's, usually 1 | Usually 50 | Usually 50 | |

The edges differ:

- **Holding a printing job:** Windows pauses it where it is, as its own queue window does, and the printer may finish the pages it has already received. CUPS and network printers hold only jobs that haven't started, so `HoldAsync` returns `false` for the rest. CUPS itself would hold a printing job, stopping it, and print it again from the start once released, so Latiprimere reads the job's state first. A job that starts printing in the moment between the two requests is still held that way.
- **Priority:** the spooler's scale stops at 99, so 100 becomes 99 on Windows, and the order is kept. A Windows queue's jobs usually start at priority 1, so any priority set puts a job ahead of those that set none.
- **Holding and printing to a file:** on Windows, `Hold` with `OutputFile` is refused with `NotSupportedException`, as the spooler finishes a job printed to a file before submitting returns, and a held job never finishes. So is `Hold` on a queue set to "Print directly to the printer", which writes each job to the printer as it is submitted; its `SupportsHoldingJobs` is `false`.
- **A Windows queue printing PDFs over IPP** sends a held job, or one with a priority, to its printer only if that printer can hold it or order it. Otherwise the queue prints it. A PDF held with the `ipp:job-hold-until` vendor option is refused instead, where the printer can't hold and release it, as the queue ignores `ipp:` keys and would print it at once.
- **Most network printers reached directly can do none of it,** or only some. CUPS and the Windows spooler can, so an application that needs to hold jobs should print through a queue.

`PrintJobInfo.Priority` gives each listed job's priority, where the print system reports it.

## Find a job again

A web service or worker that restarts loses its `IPrintJob` objects, but not its jobs. Store the job's `PrinterId` and `Id` when you submit it, and after a restart look the printer up and ask it for the job with `GetJobAsync`:

```csharp
static async Task ReportStoredJobAsync(IPrinterCatalog catalog, string printerId, string jobId, CancellationToken cancellationToken)
{
	IPrinter printer = await catalog.GetPrinterAsync(printerId, cancellationToken);
	IPrintJob? job = await printer.GetJobAsync(jobId, cancellationToken);

	if (job is null)
	{
		// Print systems forget finished jobs, so it has most likely finished
		Console.WriteLine("The print system no longer knows the job.");

		return;
	}

	PrintJobStatus status = await job.GetStatusAsync(cancellationToken);
	Console.WriteLine(status.State);
}
```

The job found can be followed and cancelled like the one `SubmitAsync` returned. `GetJobAsync` returns `null` for a job the print system no longer knows:

- **Windows** removes a job from the queue as soon as it has printed, unless the printer's **Keep printed documents** setting is on.
- **CUPS** keeps finished jobs for a while, as its `PreserveJobHistory` setting says; a printer printed to directly, until it needs the memory.

So a job that isn't found has most likely finished, but whether it printed can't be told. To know that, follow the job until it ends while your application is running.

## List a printer's queue

`GetJobsAsync` lists the jobs a printer holds, whoever printed them, as `PrintJobInfo`: each job's ID, name, owner, when it was submitted and its status. Jobs still waiting or printing come first, in the order they will print; with `IncludeFinished`, the finished jobs the print system remembers follow, newest first:

```csharp
static async Task ListQueueAsync(IPrinter printer, CancellationToken cancellationToken)
{
	PrintJobQuery query = new PrintJobQuery { IncludeFinished = true, Limit = 50 };
	IReadOnlyList<PrintJobInfo> jobs = await printer.GetJobsAsync(query, cancellationToken);

	foreach (PrintJobInfo job in jobs)
	{
		// Name and UserName are null where the print system keeps them private
		string finished = job.Status.IsTerminal ? "finished" : "in the queue";
		Console.WriteLine($"{job.JobId}  {job.Status.State} ({finished})  {job.Name ?? "(private)"}  {job.UserName}  {job.SubmittedAt:g}");
	}
}
```

Without a query, it lists up to 100 jobs still in the queue. `PrintJobQuery` sets:

- **`IncludeFinished`:** the finished jobs too, as many as the print system keeps (see above).
- **`OnlyOwnJobs`:** only the jobs of the user Latiprimere prints as: on Windows, the account the application runs under; on CUPS and network printers, the requesting user name. A job the print system lists under another user's name is left out, even from a printer that ignores the request.
- **`Limit`:** at most this many jobs, from 1 to 1,000. The jobs in the queue come before the finished ones, so a limit never drops a waiting job for a finished one.

A job listed is a snapshot. To follow or cancel it, pass its `JobId` to `GetJobAsync`, as above.

Whose jobs each print system shows, and what of them:

- **Windows** lists every job in the queue with its document name and owner. With `PrintPdfOverIpp` on, the jobs Latiprimere sent to the queue's printer over IPP are listed too, with their IDs starting `ipp:`; if that printer can't be asked, only the spooler's jobs are listed and a warning is logged.
- **CUPS** lists every job, but by default hides the names and owners of other users' jobs, so `Name` and `UserName` are `null` for them; its `JobPrivateValues` setting says what it hides.
- **Network printers** list what they keep; some list only the jobs not yet finished, and some don't list jobs at all, which `GetJobsAsync` reports with a `NotSupportedException`.

Where a print system shows other users' job names, so does `GetJobsAsync`. Latiprimere reveals nothing the print system doesn't, but an application that shows a queue should think about who can see its screen.

The code on this page is in [PrintOptionsAndJobs.cs](https://github.com/bananocraft-miner82/Latiprimere/blob/main/samples/Latiprimere.Examples/PrintOptionsAndJobs.cs).
