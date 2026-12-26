---
title: Labels and receipts
description: Build labels in ZPL and receipts in ESC/POS, print a document or template on a label or receipt printer, send raw printer data, or print PDF labels on a custom paper size.
sidebar:
  order: 5
---

Label and receipt printers usually have their own languages: ZPL for Zebra label printers, ESC/POS for most receipt printers. The `Latiprimere.Documents.Commands` package builds them for you, with text, barcodes, QR codes and images, and gives you the result to send with `SubmitAsync`. Latiprimere passes the bytes to the printer unchanged. A document laid out with `Latiprimere.Documents`, in code or in the designer, can be printed on the same printers: see [Print a document on a label or receipt printer](#print-a-document-on-a-label-or-receipt-printer). A printer with a driver, or one that takes PDFs over IPP, can also print PDF labels on a size you choose: see [PDF labels on a custom size](#pdf-labels-on-a-custom-size). To make those PDFs with another library, see [Printing PDFs from other libraries](/docs/guides/printing-pdfs-from-other-libraries/).

The examples take any `IPrinter`: a Windows or CUPS queue, a network printer over IPP, or a printer on port 9100 with no queue set up at all, through `Latiprimere.AppSocket`. For the last, see [Printers on port 9100](/docs/guides/printers-on-port-9100/).

```sh
dotnet add package Latiprimere.Documents.Commands --prerelease
```

## A shipping label in ZPL

`ZplLabel` builds a label field by field. This prints an order number, a Code 128 barcode of it, a rule, and a QR code of its tracking page, on a 102 x 152 mm label:

```csharp
static async Task PrintLabelAsync(IPrinter printer, string orderNumber)
{
	ZplLabel label = new ZplLabel(new ZplLabelSettings { WidthMillimeters = 102, LengthMillimeters = 152 })
		.Text(50, 50, $"Order {orderNumber}", ZplFont.Scalable(40))
		.Code128(50, 110, orderNumber, heightDots: 100, new ZplBarcodeOptions { ModuleWidthDots = 3 })
		.Box(40, 280, 730, 4)
		.QrCode(50, 310, $"https://example.com/track/{orderNumber}", magnification: 6);

	IPrintJob job = await printer.SubmitAsync(label.ToPrintContent(), PrintOptions.Default);

	Console.WriteLine($"Sent the label as job {job.Id}");
}
```

Positions and sizes are in dots, from the label's top left. A printer at 203 dpi, the most common, has 8 dots to the millimetre; set `Dpi` to 300 or 600 for others, and `label.Dots(25.4)` converts millimetres at that resolution. `ZplFont.Scalable` is the printer's own smooth font at a height in dots; `ZplFont.Builtin('A')` to `'H'` are its bitmap fonts, and `ZplFont.Stored("E:ARIAL.TTF", 30)` is a font downloaded to it.

The printer draws the barcodes and QR codes itself, at its own dot size, so they scan as well as anything it prints. Besides Code 128 and QR, there are Code 39, EAN-13, EAN-8, UPC-A, Interleaved 2 of 5, Data Matrix and PDF417. A PDF417 symbol holds less the more error correction it has, and less with few columns: 1,101 bytes at the label's default security level 2 and 496 at level 8, so data that doesn't fit is refused with `ArgumentException` rather than printing nothing. `TextBlock` wraps text in a block of a width, `Box`, `Line`, `Circle` and `Ellipse` draw shapes, and `Image` places a picture (see [Logos and other images](#logos-and-other-images)).

Text is sent as UTF-8 by default, which current Zebra printers take, so accented letters and `€` print as they are, in a font that has them. For an older printer, choose `ZplEncoding.Cp850` or `ZplEncoding.Windows1252`. `ToPrintContent(copies: 10)` prints ten of the label from one job, and `ZplLabel.Combine` puts several labels in one job.

## A receipt in ESC/POS

`EscPosReceipt` builds a receipt from the top down. This prints a large heading, priced lines in two columns, a total and a QR code, then feeds and cuts the paper:

```csharp
static async Task PrintReceiptAsync(IPrinter printer)
{
	EscPosReceipt receipt = new EscPosReceipt(new EscPosSettings { CodePage = EscPosCodePage.Pc858 })
		.Align(EscPosAlignment.Center)
		.Bold()
		.Size(2, 2)
		.Line("Corner Café")
		.Normal()
		.Align(EscPosAlignment.Left)
		.Columns("Flat white", "£3.20")
		.Columns("Croissant", "£2.80")
		.Line()
		.Bold()
		.Columns("Total", "£6.00")
		.Bold(on: false)
		.Align(EscPosAlignment.Center)
		.QrCode("https://example.com/receipts/1042", moduleSize: 5)
		.Feed(3)
		.Cut();

	await printer.SubmitAsync(receipt.ToPrintContent(), new PrintOptions { JobName = "Receipt" });
}
```

Receipt printers print text in a code page, one byte for each character, so the receipt is encoded in the one you choose, and it tells the printer which. Code page 858 has `£`, `€` and the accented letters of Western Europe; 437, the printer's default, has `£` and `é` but not `€`. A character the code page lacks is refused when you add it; set `UnknownCharacter = '?'` to print that instead.

`Columns` puts text on the left and right of one line, cutting the left to fit; give it a list of `EscPosColumn` widths and alignments for more. A line break in a column's text is refused with `ArgumentException`, as it would put what follows out of line, so replace those in item names or notes before passing them. It counts characters with `CharactersPerLine`, 48 by default for 80 mm paper, halved by `Size(2, …)`: set `CharactersPerLine` to 32 for 58 mm paper, and `PaperWidthDots` to 384.

Barcodes and QR codes are drawn by the printer: Code 128, Code 39, EAN-13, EAN-8, UPC-A, Interleaved 2 of 5, QR and PDF417. `OpenCashDrawer` kicks the drawer plugged into the printer. Printers differ in what they support, so check the manual for yours, and use `Raw` for a command the builder doesn't have.

## Print a document on a label or receipt printer

The builders place each field by its dots. To lay a label or receipt out as a page instead, with tables, wrapped text and your own fonts, or to let someone design it as a [template](/docs/guides/document-templates/), make it with [`Latiprimere.Documents`](/docs/guides/making-documents/) and send it with `Latiprimere.Documents.Rendering`. It renders each page in the printer's own dots with PDFium:

```sh
dotnet add package Latiprimere.Documents.Rendering --prerelease
dotnet add package Latiprimere.Rendering.Pdfium --prerelease
```

`ToZplLabels` makes a label of each page, for Zebra label printers and those that emulate them. This prints a document whose pages are the label's size, such as the [shipping label](/docs/guides/making-documents/#a-shipping-label), 102 x 152 mm:

```csharp
static async Task PrintDocumentLabelsAsync(IPrinter printer, IPdfRasterizer rasterizer, Document document)
{
	IReadOnlyList<ZplLabel> labels = document.ToZplLabels(rasterizer, new ZplLabelSettings { Dpi = 203 });

	IPrintJob job = await printer.SubmitAsync(ZplLabel.Combine(labels), new PrintOptions { JobName = "Labels" });

	Console.WriteLine($"Sent {labels.Count} label(s) as job {job.Id}");
}
```

`ToEscPosReceipt` makes a receipt of the pages, one after another. This prints a document on 80 mm paper, such as the [receipt on a roll](/docs/guides/making-documents/#a-receipt-on-a-roll), then feeds and cuts the paper:

```csharp
static async Task PrintDocumentReceiptAsync(IPrinter printer, IPdfRasterizer rasterizer, Document document)
{
	EscPosReceipt receipt = document.ToEscPosReceipt(rasterizer, new EscPosSettings { PaperWidthDots = 576 })
		.Feed(3)
		.Cut();

	await printer.SubmitAsync(receipt.ToPrintContent(), new PrintOptions { JobName = "Receipt" });
}
```

The rasteriser is a `new PdfiumRasterizer()`, or the `IPdfRasterizer` that `AddLatiprimerePdfium()` registers. For a template, fill it first: `template.Build(model)` gives the document. What comes back are the same builders as above, so a receipt can open the cash drawer with `OpenCashDrawer`, and a label can set its darkness with `Raw`. `ZplLabel.Combine(labels, copies: 2)` prints each label twice before the next.

**Set the printer's resolution.** `Dpi` is 203 unless you say otherwise; the wrong one prints the page too large or too small. For a receipt, `PaperWidthDots` is what the printer prints across the paper: 576 for most 80 mm printers and 384 for 58 mm ones. The page is the paper's full width, and the printer prints the middle of it, so a document with something outside that is refused with `DocumentLayoutException`, not cut off.

**Barcodes are exact.** Every bar and square is the same whole number of printer dots, so they come out as even as those the printer draws itself. A PDF sent through a printer's driver doesn't promise that, so for barcodes on a label printer that speaks ZPL, send the document this way. A barcode with no module width of its own is as large as fits in whole dots, so it can be a little smaller than in the PDF. One that would need bars less than a dot wide is refused.

**Design in black and white.** The printer has no greys: grey or coloured text and lines print black, and areas lighter than half grey, such as the shading of alternate rows, don't print. Images are dithered, which suits photographs; for a logo or line art, pass `new DocumentRasterOptions { ImageConversion = MonochromeConversion.Threshold }`.

**A document is more data than fields are,** as each page is sent as an image. The shipping label is about 5 KB at 203 dpi, compressed. ESC/POS has no compression, so the receipt, 83 mm long, is about 46 KB: no wait over USB or a network, but nearly a minute over a serial cable at 9,600 baud. For a long receipt on a serial printer, build it with `EscPosReceipt`.

**Keep the packages at the same version.** `Latiprimere.Documents.Rendering` uses parts of `Latiprimere.Documents` that aren't public, so upgrade the two together.

These are previews, and their labels and receipts have been tested by reading the commands back into dots, not yet on paper. Try one on your own printer before you rely on it, and please [report](https://github.com/bananocraft-miner82/Latiprimere/issues) what doesn't print as it should.

## Logos and other images

A label or receipt printer prints only black dots, so an image is made into black and white first, with `MonochromeImage`. This prints a receipt that starts with a logo, from a PNG scaled to half the paper's width:

```csharp
static async Task PrintReceiptWithLogoAsync(IPrinter printer, Stream png)
{
	MonochromeImageOptions options = new MonochromeImageOptions { WidthDots = 288, Conversion = MonochromeConversion.Dither };
	MonochromeImage logo = MonochromeImage.FromPng(png, options);

	EscPosReceipt receipt = new EscPosReceipt()
		.Align(EscPosAlignment.Center)
		.Image(logo)
		.Line("Thank you for visiting")
		.Feed(3)
		.Cut();

	await printer.SubmitAsync(receipt.ToPrintContent(), new PrintOptions { JobName = "Receipt" });
}
```

Scale an image to the dots it should take, since a printer prints one dot for each pixel. `Threshold`, the default, makes each pixel black or white by how dark it is, which suits logos and line art; `Dither` spreads dots to suggest greys, for photographs. Transparent pixels are white, and a photo's EXIF orientation is followed. `MonochromeImage.FromGray` and `FromPackedRows` take pixels you already have. The same image goes on a label with `ZplLabel.Image`.

## What the builders check

Mistakes are caught when you make the call, with an `ArgumentException` that says what is wrong, rather than as a blank label or a garbled receipt:

- **Barcode data:** characters the symbology can't encode, the wrong number of digits, a wrong check digit (EAN and UPC data may be given with or without it), and data too long for a QR code at its error correction.
- **Text:** a character the encoding or code page can't take, and control characters, which the printer would read as commands. ZPL's own command characters, `^` and `~`, are escaped for you.
- **Layout:** a field placed off the label, columns wider than the line, and an image wider than the paper.

Neither builder can know which commands your printer supports, so a printer may still ignore one it doesn't have.

## Without the builders

You can also write the commands yourself and send them with `PrintContent.FromRaw`. This prints the order number and barcode in ZPL written by hand:

```csharp
static async Task PrintHandWrittenLabelAsync(IPrinter printer, string orderNumber)
{
	string zpl = $"""
		^XA
		^CF0,40
		^FO50,50^FDOrder {orderNumber}^FS
		^FO50,110^BY3^BCN,100,Y,N,N^FD{orderNumber}^FS
		^XZ
		""";

	using MemoryStream data = new MemoryStream(Encoding.ASCII.GetBytes(zpl));
	IPrintJob job = await printer.SubmitAsync(PrintContent.FromRaw(data), PrintOptions.Default);

	Console.WriteLine($"Sent the label as job {job.Id}");
}
```

`^XA` and `^XZ` start and end the label. `^FO` places a field, `^CF` sets the font, and `^BC` draws the barcode. Zebra's ZPL programming guide covers the rest. A `^` or `~` in the order number would be read as a command, so escape them, or use the builder.

ESC/POS mixes text with control codes. This prints a bold heading and two lines, then feeds and cuts the paper:

```csharp
static async Task PrintHandWrittenReceiptAsync(IPrinter printer)
{
	byte[] reset = [0x1B, 0x40];           // ESC @: reset the printer
	byte[] boldOn = [0x1B, 0x45, 0x01];    // ESC E 1: bold on
	byte[] boldOff = [0x1B, 0x45, 0x00];   // ESC E 0: bold off
	byte[] cut = [0x1D, 0x56, 0x41, 0x03]; // GS V A 3: feed the paper, then cut it

	using MemoryStream data = new MemoryStream();

	data.Write(reset);
	data.Write(boldOn);
	data.Write(Encoding.ASCII.GetBytes("Corner Cafe\n"));
	data.Write(boldOff);
	data.Write(Encoding.ASCII.GetBytes("Flat white       3.20\nCroissant        2.80\n\nTotal            6.00\n"));
	data.Write(cut);
	data.Position = 0;

	await printer.SubmitAsync(PrintContent.FromRaw(data), new PrintOptions { JobName = "Receipt" });
}
```

The example uses plain ASCII. For characters such as `£` or `é`, choose a code page the printer supports with `ESC t` and encode the text in it. Printers differ, so check the manual for yours.

## Things to know about raw printing

- **The printer must understand the data.** Latiprimere can't check it. ZPL sent to an office laser printer may come out as pages of text, or not at all.
- **Use a seekable stream,** such as a `MemoryStream` or a file; the builders' `ToPrintContent` gives one. A network printer that is busy turns the job away, and only a seekable stream can be sent again. A printer on port 9100 is the exception: a busy one refuses the connection before any data is sent, and the start of the job is kept to send again, so any stream will do. On Windows, more than one copy of raw data also needs one, because the data is sent once for each copy.
- **`PrintOptions` settings may have no effect.** The printer follows the commands in the data, so set paper, darkness and similar settings in the data itself.
- **Virtual printers refuse raw data.** Microsoft Print to PDF would silently produce nothing, so Latiprimere refuses with `NotSupportedException` before anything is queued.
- **Text-only printers refuse PDFs.** A Windows printer set up with the Generic / Text Only driver can't print a PDF's pages, and its queue would stop with an error, so Latiprimere refuses with `NotSupportedException`. Send it raw data instead.
- **Some printers or queues don't accept raw data** at all. The job is then rejected with a `PrintException`.

## PDF labels on a custom size

Label stock rarely matches a named paper size. `MediaSize.Custom(width, height)` makes a size in millimetres, which a printer takes when it falls within one of its `CustomMediaSizes`. This prints a PDF on 102 x 152 mm labels:

```csharp
static async Task PrintPdfLabelAsync(IPrinter printer, Stream label)
{
	PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync();
	MediaSize size = MediaSize.Custom(102, 152);

	if (!capabilities.CustomMediaSizes.Any(range => range.Contains(size)))
	{
		Console.WriteLine($"{printer.Info.Name} doesn't take 102 x 152 mm labels.");

		return;
	}

	// IPP printers name label stock "labels"; Windows drivers number their media types
	MediaType? labels = capabilities.MediaTypes.FirstOrDefault(type => type.Id == "labels");

	PrintOptions options = new PrintOptions { MediaSize = size, MediaType = labels };
	IPrintJob job = await printer.SubmitAsync(PrintContent.FromPdf(label), options);

	Console.WriteLine($"Sent the label as job {job.Id}");
}
```

For barcodes and small type on a printer that prints only black dots, add `ColorMode = ColorMode.BiLevel`: each pixel is black or white, without the grey edges that blur when a page is dithered, so bars keep sharp edges and scan. If labels come out upside down for how they are fed or applied, `Orientation = PageOrientation.ReversePortrait` turns them round.

A range with `IsRoll` is a roll: its heights are how long a piece the printer can cut. Network printers and CUPS are sent the size in `media-col`; Windows sets the driver's custom paper size, when its driver lists one and the size is within its limits.

## Darkness, speed and finding each label

A label printer that takes a PDF can be told how dark to print, how fast, and how it finds where each label starts. This prints a label a little darker and slower, finding each label by the gap between them, where the printer takes those settings:

```csharp
static async Task PrintDarkerLabelAsync(IPrinter printer, Stream label)
{
	PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync();
	const double slow = 50.8; // Two inches a second

	PrintOptions options = new PrintOptions
	{
		MediaSize = MediaSize.Custom(102, 152),
		Darkness = capabilities.DarknessLevels is not null ? 20 : null,
		PrintSpeed = capabilities.PrintSpeeds.Any(range => range.Contains(slow)) ? slow : null,
		MediaTracking = capabilities.MediaTrackings.Contains(MediaTracking.Gap) ? MediaTracking.Gap : MediaTracking.PrinterDefault,
	};

	IPrintJob job = await printer.SubmitAsync(PrintContent.FromPdf(label), options);

	Console.WriteLine($"Sent the label as job {job.Id}");
}
```

| Option          | Values                                                                            | Capability       |
| --------------- | --------------------------------------------------------------------------------- | ---------------- |
| `Darkness`      | -100 to 100: lighter or darker than the printer is set to, 0 as it is              | `DarknessLevels`: how many steps it has |
| `PrintSpeed`    | Millimetres per second, up to 10,000                                              | `PrintSpeeds`: the ranges it takes |
| `MediaTracking` | `Continuous`, `Gap`, `Mark` or `Web`: a roll, gaps between labels, black marks, or labels on a backing | `MediaTrackings` |

They go to network printers and CUPS as IPP's `print-darkness`, `print-speed` and `media-tracking`, the last inside `media-col`. A printer that doesn't list one is refused the job before anything is sent, and so is a speed outside its ranges. On Windows they apply only when the job goes to the queue's IPP printer, and are refused otherwise, naming what kept the job off it, such as `OutputFile` or a `windows:` option: see [Charge a job, or release it with a PIN](/docs/guides/print-options-and-jobs/#charge-a-job-or-release-it-with-a-pin) for the list. Raw data such as ZPL carries its own commands, so these change nothing there: set darkness and speed in the data, such as with ZPL's `~SD` and `^PR` through `ZplLabel.Raw`.

## Why a PDF label is printed as dots

How a PDF reaches the printer depends on the print system:

- **CUPS and network printers** are sent the PDF as it is, with its text and shapes, when the printer takes PDF. Latiprimere renders the pages itself only for a printer that doesn't.
- **The Windows spooler** can't take a PDF, so Latiprimere renders each page with PDFium and draws it through the driver as a picture. With `PrintPdfOverIpp` on, a queue's printer that takes PDF over IPP is sent the PDF as it is instead ([PDFs straight to the printer over IPP](/docs/print-systems/cups-and-windows/#pdfs-straight-to-the-printer-over-ipp)).
- **Raw data,** such as ZPL, reaches the printer byte for byte, and the printer draws it with its own fonts and barcodes.

A thermal label printer prints a grid of black dots, 203 or 300 to the inch, whatever it is sent, so a page drawn as a picture can look as good as one the printer draws itself. Labels come out poorly when the picture is made at a lower resolution than the printer's and enlarged, when grey edges are dithered into speckles, or when the page is scaled to fit. Latiprimere avoids all three:

- **Pages are rendered at the printer's resolution,** unless `WindowsOptions.MaxRenderDpi` (or `IppNetworkOptions.MaxRenderDpi`) is set lower. Leave it unset for labels.
- **`ColorMode.BiLevel`** makes each dot black or white, with no smoothing and no dithering, so bars keep sharp edges and small type stays solid. Greys become black or white too, so shading at half grey or lighter disappears: keep labels to black and white, or leave `ColorMode` at its default for a label with shading.
- **A PDF page that fits the label's printable area is printed at its actual size,** not scaled. Make the page no larger than the label, so it isn't shrunk to fit; label printers usually print to the edges.

On Windows, keep `WindowsOptions.PdfRendering` at its default, `Raster`, for label printers. `Vector` hands the driver text and shapes instead of a picture, but a label printer's driver turns them into dots itself, and a Zebra driver did so with thinner, broken small type.

ZPL is still the best choice where you can build it, with `ZplLabel` or by hand: the printer uses its own fonts and draws barcodes at its own dot size, and a job is a few hundred bytes rather than a picture of the page. A document laid out as a page can be [sent as ZPL too](#print-a-document-on-a-label-or-receipt-printer), as an image in the printer's own dots. Use a PDF when the label comes from elsewhere, such as a carrier's shipping label, or when the printer doesn't speak ZPL: [Making documents](/docs/guides/making-documents/#a-shipping-label) lays out a shipping label that prints either way.

## Label printers on the network

Many label and receipt printers sit on the network with no driver installed. If they support IPP, you can print to them directly, without the Windows spooler or CUPS: see [Network printers over IPP](/docs/print-systems/network-printers/).

The code on this page is in [LabelsAndReceipts.cs](https://github.com/bananocraft-miner82/Latiprimere/blob/main/samples/Latiprimere.Examples/LabelsAndReceipts.cs).
