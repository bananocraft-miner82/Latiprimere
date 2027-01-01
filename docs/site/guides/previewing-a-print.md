---
title: Previewing a print
description: Show each page of a PDF, image or text as it would print, as PNG or pixels, from a web app, a service or a desktop control, with no UI framework.
sidebar:
  order: 11
---

`Latiprimere.Preview` shows the pages a job would print, without printing them: each page on its paper, in the printer's margins, turned and coloured as it prints. It lays the document out with the code that prints it, so the preview of a PDF, an image or text is Latiprimere's own layout, not a copy of it. It gives pixels and PNG files, and no UI types, so a web app can send the pages to a browser, a service can return them to its client, and a desktop app can draw them in its own control.

```sh
dotnet add package Latiprimere.Preview --prerelease
dotnet add package Latiprimere.Rendering.Pdfium --prerelease
```

Every preview needs a PDF renderer, even of an image or text, as both are laid out as a PDF, as they are when they print. `Latiprimere.Rendering.Pdfium` is the one Latiprimere has.

## Set it up

Register the renderer and the preview:

```csharp
ServiceCollection services = new ServiceCollection();

services.AddLatiprimere();
services.AddLatiprimereCups();
services.AddLatiprimereWindows();
services.AddLatiprimereIpp();
services.AddLatiprimerePdfium();   // The renderer the preview draws with
services.AddLatiprimerePreview();  // PrintPreview
```

Then take `PrintPreview` from the container. Registered without a renderer, it can't be made, and the message says to add `AddLatiprimerePdfium()`. Without dependency injection, make one yourself: `new PrintPreview(new PdfiumRasterizer())`.

## Preview a document for a printer

Open the preview with the content and options the job would have, and the printer it is for, then draw its pages:

```csharp
using FileStream pdf = File.OpenRead(pdfPath);
PrintOptions options = new PrintOptions { Orientation = PageOrientation.Landscape, PageRanges = [new PageRange(1, 2)] };

// The printer's default paper, as no paper is given, and the margins it can't print in
using PreviewDocument document = await preview.OpenAsync(PrintContent.FromPdf(pdf), printer, options, CancellationToken.None);

Directory.CreateDirectory(folder);
Console.WriteLine($"{document.PageCount} pages on {document.Paper.DisplayName}");

for (int pageIndex = 0; pageIndex < document.PageCount; pageIndex++)
{
	// Every page is in the preview; IsPrinted says which ones the page ranges include
	if (!document.IsPrinted(pageIndex))
	{
		Console.WriteLine($"Page {pageIndex + 1} doesn't print");
		continue;
	}

	// 800 pixels wide; the height follows from the page, shown upright
	PreviewImage image = document.RenderPage(pageIndex, 800);
	string path = Path.Combine(folder, $"page-{pageIndex + 1}.png");

	using FileStream output = File.Create(path);
	image.WritePng(output);

	Console.WriteLine($"Page {pageIndex + 1}: {image.Width} by {image.Height} pixels, {path}");
}
```

`OpenAsync` reads the printer's capabilities, for its default paper, its margins on that paper and whether it prints in colour. It reads the content too, so the stream can be closed once it returns. Opening is asynchronous; drawing is synchronous, as it is CPU work. Dispose the document when you have finished with it.

`RenderPage` gives the whole page at the width you ask for, in `document.PixelFormat`: `Bgra32` for a job in colour, `Gray8` for one in grey or black and white only. `WritePng` and `ToPng()` make a PNG of it, which a browser shows as it is.

### Before a printer is chosen

Pass the capabilities you have, or none, instead of a printer. With none, the paper must be in the options, as Latiprimere won't guess one:

```csharp
PrintContent content = PrintContent.FromText("Packing list\n\n3 x Blue mug\n1 x Teapot\n");
PrintOptions options = new PrintOptions { MediaSize = MediaSize.A4 };

// No printer, so no capabilities: the paper must be given
using PreviewDocument document = await preview.OpenAsync(content, options, null, CancellationToken.None);
```

Without capabilities, the preview knows no printer margins: an image or text is placed inside Latiprimere's own 5 mm and half-inch margins, as it is for a printer that doesn't say.

## From a web app

An endpoint that takes a PDF and answers with one of its pages as a PNG, and the page count in a header. `MaxDocumentBytes` is 20 MiB and `PreviewWidth` 800 pixels:

```csharp
WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

builder.Services.AddLatiprimere();
builder.Services.AddLatiprimereCups();
builder.Services.AddLatiprimereWindows();
builder.Services.AddLatiprimerePdfium();
builder.Services.AddLatiprimerePreview();

await using WebApplication app = builder.Build();

app.MapPost("/preview/{page:int}", PreviewPageAsync);

await app.RunAsync();
```

```csharp
static async Task<IResult> PreviewPageAsync(int page, string printer, HttpRequest request, IPrinterCatalog catalog, PrintPreview preview, HttpResponse response, CancellationToken cancellationToken)
{
	// Check the document before reading it: the renderer parses whatever it's given
	if (request.ContentType?.StartsWith("application/pdf", StringComparison.OrdinalIgnoreCase) != true)
	{
		return Results.StatusCode(StatusCodes.Status415UnsupportedMediaType);
	}

	if (request.ContentLength is not long length || length > MaxDocumentBytes)
	{
		return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
	}

	using MemoryStream pdf = new MemoryStream();
	await request.Body.CopyToAsync(pdf, cancellationToken);
	pdf.Position = 0;

	IPrinter target;

	try
	{
		target = await catalog.GetPrinterAsync(printer, cancellationToken);
	}
	catch (PrinterNotFoundException)
	{
		return Results.NotFound();
	}

	using PreviewDocument document = await preview.OpenAsync(PrintContent.FromPdf(pdf), target, PrintOptions.Default, cancellationToken);

	if (page < 1 || page > document.PageCount)
	{
		return Results.NotFound();
	}

	response.Headers["X-Page-Count"] = document.PageCount.ToString(CultureInfo.InvariantCulture);

	return Results.File(document.RenderPage(page - 1, PreviewWidth).ToPng(), "image/png");
}
```

The width is the server's, 800 pixels here, not the client's: a page drawn as wide as a request asks could take gigabytes. `RenderPage` refuses an image over `PreviewDocument.MaxImageBytes`, 64 MiB, whatever it is asked. Read [Security and performance](#security-and-performance) before previewing uploads.

## In a desktop app

In an Avalonia app, `PrintPreviewView`, from `Latiprimere.Dialogs.Avalonia`, does all of this for you: see [A print dialog in Avalonia](/docs/guides/print-dialog-in-avalonia/#a-preview-of-your-own). The rest of this section is for other frameworks, or a control of your own.

`PreviewDocument` is an `IRasterDocument`, so it draws any part of a page, a band of rows at a time, into memory you give it, such as a bitmap's. A band can be asked for in `Bgra32` whatever the job's colour, and a grey page is widened to it, so the bitmap's format never changes:

```csharp
PageSize size = document.GetPageSize(pageIndex);
int height = (int)Math.Round(width * size.HeightPoints / size.WidthPoints);

// BGRA whatever the job's colour: a grey page is widened, so the bitmap's format never changes
int stride = width * 4;
byte[] pixels = new byte[stride * height];

for (int top = 0; top < height; top += 256)
{
	int rows = Math.Min(256, height - top);
	RasterBand band = RasterBand.Create(width, height, top, rows, RasterPixelFormat.Bgra32);

	document.RenderBand(pageIndex, band, pixels.AsSpan(top * stride, rows * stride));
}
```

Copy the pixels into a WPF or Avalonia `WriteableBitmap`, or draw straight into its locked buffer. Bands keep memory small however large the page, and a band is where a long drawing can stop when the user turns the page. Draw off the UI thread, as the demo app's Print tab does.

`GetPrinterMargins(pageIndex)` gives the margins the printer can't print in, turned with the page, or `null` when the printer doesn't say, so a control can mark them. The preview doesn't draw them: a PDF's content there is cut off on paper, but the preview shows the page as the application made it.

## What a preview shows

- **The paper:** the job's `MediaSize`, else the printer's default. Without either, `OpenAsync` throws `ArgumentException`.
- **A PDF's pages** fitted on the paper, centred, shrunk if larger and never enlarged, as Latiprimere places them when it renders them for a printer.
- **Images and text** laid out as they print: in the printer's margins for the paper, an image to the edge when `Borderless` is set, as `Scaling` says, and text in Courier.
- **Each page upright,** as the reader holds it: a landscape page is shown on landscape paper, not turned on portrait paper as the printer receives it. `GetPageSize` gives the paper as shown. The reverse orientations, which change only which edge feeds first, look the same as their forward ones.
- **Every page,** whatever the page ranges: `IsPrinted(pageIndex)` says which ones print, so a dialog can dim the others.
- **Colour as the job prints:** in grey for `Monochrome`, or for the printer's default when it prints only in grey; black and white only, without smoothing, for `BiLevel`; colour otherwise.
- **Not shown:** copies, collation, two-sided printing, finishings, the output bin and the paper's type, which don't change how a page looks.

A preview fails as printing would: `NotSupportedException` for raw data, which is in the printer's own language, and for a format Latiprimere can't lay out; `PrintException` for a PDF that can't be read or whose password is wrong; and the errors printing gives an image too large or text with a character Courier can't show. A preview that opens is a job Latiprimere can print.

## How exact it is

The preview is Latiprimere's layout. Whether that is the printout depends on who lays the document out:

| Content | Windows | Network printers (IPP) | CUPS |
|---|---|---|---|
| PDF | Latiprimere places it; the driver draws it | Latiprimere, when sent as raster; the printer, when it takes PDF | CUPS |
| Image | Latiprimere lays it out | Latiprimere, when the printer doesn't take the format; otherwise the printer | CUPS |
| Text | Latiprimere lays it out | Latiprimere, when the printer doesn't take text; otherwise the printer | CUPS |

- **Exact, pixel for pixel,** where Latiprimere renders the pages for a network printer as PWG raster: a preview drawn at the printer's resolution is the raster it receives. Latiprimere's tests compare the two for PDFs, images and text, in each orientation, in colour, grey and black and white only.
- **The same layout on Windows,** where Latiprimere places each page and the driver draws it at its own resolution.
- **Close where CUPS or the printer lays the document out,** as they fit pages much the same way, but not to the pixel. The API has no flag for this: the route depends on the printer and the format, and can change as printers do.

PDFium smooths the edges of text a little differently depending on where a band starts. So a page drawn whole and the same page drawn in bands can differ in a few pixels along text edges, under 0.02% of them at 600 dpi: drawn in the bands printing uses, the preview is the printout to the pixel.

## Security and performance

- **Untrusted documents:** a preview parses what printing parses, with the same limits: PDFium's memory budget, and the checks on images' sizes and on PNG files. A web app that previews uploads exposes PDFium to them, as printing them would. Check the type and size first, as the endpoint above does, and preview only for users you'd let print.
- **Image sizes:** choose the width on the server. `RenderPage` refuses an image over 64 MiB, about a letter-size page at 400 dpi in colour; draw larger ones in bands.
- **One page at a time:** PDFium takes one call at a time in a process, so previews and PDF jobs wait for each other. On a server with many users, keep widths small and keep the PNGs you've made, by document and page, rather than drawing them again.
- **Threads:** `PrintPreview` can be shared; a `PreviewDocument` is used by one thread at a time, as any `IRasterDocument` is.

## Tracing

Opening a preview is traced as `latiprimere.preview.open` under `LatiprimereTelemetry.Name`, with the document's format and the number of pages, and `error.type` when it fails. Drawing isn't traced, as it is called for each band. See [Tracing, metrics and health checks](/docs/guides/tracing-metrics-and-health-checks/).
