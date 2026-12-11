---
title: Printing PDFs from other libraries
description: Print invoices, reports and pages made as PDFs by other .NET libraries, such as QuestPDF, PDFsharp, MigraDoc, PuppeteerSharp and Playwright, sized to the printer's paper and margins.
sidebar:
  order: 9
---

`Latiprimere.Documents` lays out print-first documents, such as packing slips, invoices and labels: see [Making documents](/docs/guides/making-documents/). For reports with charts, pages from HTML, text in scripts it doesn't yet cover, or a library you already use, many other .NET libraries make PDFs, and any PDF they make can be printed with `PrintContent.FromPdf`. This page shows a few of them, each making a short invoice on the printer's paper, inside the margins the printer can print.

:::caution[Examples only]
The libraries on this page are named as examples only. Latiprimere doesn't depend on any of them, recommend them, or support them, and we haven't checked whether their licences suit your application. Each has its own licence, and some charge for commercial use or above a revenue limit. **Establish whether a library's licensing is right for you before you use it.** Other libraries that make PDFs work the same way.
:::

Unlike the other guides, the code here isn't in the Examples sample or built with each change, as the sample doesn't reference these libraries. Check it against each library's own documentation for the version you use.

## Size the PDF to the printer

A PDF whose pages are the size of the paper prints as it was laid out. Ask the printer for its paper size, and for where on that paper it can print, before you make the document:

```csharp
static async Task<(MediaSize Size, PageMargins Margins)> GetPageAsync(IPrinter printer)
{
	PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync();
	MediaSize size = capabilities.DefaultMediaSize ?? MediaSize.A4;

	// Where the printer can't print; null where it doesn't say
	PrintableArea? area = await printer.GetPrintableAreaAsync(size);

	return (size, area?.Margins ?? PageMargins.None);
}
```

Then print the PDF with the same size, so the printer doesn't pick another paper or scale the page:

```csharp
static async Task PrintPdfAsync(IPrinter printer, byte[] pdf, MediaSize size)
{
	using MemoryStream document = new MemoryStream(pdf);
	PrintOptions options = new PrintOptions { JobName = "Invoice 1042", MediaSize = size };

	IPrintJob job = await printer.SubmitAsync(PrintContent.FromPdf(document), options);
	Console.WriteLine($"Sent the invoice as job {job.Id}");
}
```

The snippets below keep at least 10 mm from each edge, or the printer's own margin where it's wider. [Reading printer capabilities](/docs/guides/printer-capabilities/#where-the-printer-can-print-and-borderless-printing) says more about the printable area.

## QuestPDF

[QuestPDF](https://www.questpdf.com/) lays documents out in code, with columns, tables and flowing text. It's an example only: read its licence on its site, and establish whether it's right for you. QuestPDF asks for the licence that applies to you to be set in code, as below.

```csharp
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;

static byte[] MakeInvoiceWithQuestPdf(MediaSize size, PageMargins margins)
{
	// Choose the licence that applies to you
	QuestPDF.Settings.License = LicenseType.Community;

	return Document.Create(container =>
	{
		container.Page(page =>
		{
			page.Size((float)size.WidthMillimeters, (float)size.HeightMillimeters, Unit.Millimetre);
			page.MarginTop((float)Math.Max(margins.TopMillimeters, 10), Unit.Millimetre);
			page.MarginBottom((float)Math.Max(margins.BottomMillimeters, 10), Unit.Millimetre);
			page.MarginLeft((float)Math.Max(margins.LeftMillimeters, 10), Unit.Millimetre);
			page.MarginRight((float)Math.Max(margins.RightMillimeters, 10), Unit.Millimetre);

			page.Content().Column(column =>
			{
				column.Item().Text("Invoice 1042").FontSize(20).Bold();
				column.Item().Text("Thank you for your order.");
			});
		});
	}).GeneratePdf();
}
```

## PDFsharp and MigraDoc

[PDFsharp](https://www.pdfsharp.com/) draws on PDF pages at positions you give, and MigraDoc, from the same project, lays out paragraphs, tables and sections on them. They're examples only: read their licence on their site, and establish whether it's right for you. Their cross-platform packages need fonts to be found for them: on Windows, set `GlobalFontSettings.UseWindowsFontsUnderWindows = true`, and elsewhere give PDFsharp a font resolver, as its documentation shows.

With PDFsharp, each line is placed by hand:

```csharp
using PdfSharp.Drawing;
using PdfSharp.Pdf;

static byte[] MakeInvoiceWithPdfSharp(MediaSize size, PageMargins margins)
{
	using PdfDocument document = new PdfDocument();
	PdfPage page = document.AddPage();

	page.Width = XUnit.FromMillimeter(size.WidthMillimeters);
	page.Height = XUnit.FromMillimeter(size.HeightMillimeters);

	double left = XUnit.FromMillimeter(Math.Max(margins.LeftMillimeters, 10)).Point;
	double top = XUnit.FromMillimeter(Math.Max(margins.TopMillimeters, 10)).Point;

	using (XGraphics graphics = XGraphics.FromPdfPage(page))
	{
		// Text is drawn from its baseline, so the first line goes one line down
		graphics.DrawString("Invoice 1042", new XFont("Arial", 20, XFontStyleEx.Bold), XBrushes.Black, left, top + 20);
		graphics.DrawString("Thank you for your order.", new XFont("Arial", 11), XBrushes.Black, left, top + 44);
	}

	using MemoryStream stream = new MemoryStream();
	document.Save(stream, false);

	return stream.ToArray();
}
```

With MigraDoc, the text flows within the margins:

```csharp
using MigraDoc.DocumentObjectModel;
using MigraDoc.Rendering;

static byte[] MakeInvoiceWithMigraDoc(MediaSize size, PageMargins margins)
{
	Document document = new Document();
	Section section = document.AddSection();

	section.PageSetup = document.DefaultPageSetup.Clone();
	section.PageSetup.PageWidth = Unit.FromMillimeter(size.WidthMillimeters);
	section.PageSetup.PageHeight = Unit.FromMillimeter(size.HeightMillimeters);
	section.PageSetup.TopMargin = Unit.FromMillimeter(Math.Max(margins.TopMillimeters, 10));
	section.PageSetup.BottomMargin = Unit.FromMillimeter(Math.Max(margins.BottomMillimeters, 10));
	section.PageSetup.LeftMargin = Unit.FromMillimeter(Math.Max(margins.LeftMillimeters, 10));
	section.PageSetup.RightMargin = Unit.FromMillimeter(Math.Max(margins.RightMillimeters, 10));

	Paragraph title = section.AddParagraph("Invoice 1042");
	title.Format.Font.Size = 20;
	title.Format.Font.Bold = true;
	section.AddParagraph("Thank you for your order.");

	PdfDocumentRenderer renderer = new PdfDocumentRenderer { Document = document };
	renderer.RenderDocument();

	using MemoryStream stream = new MemoryStream();
	renderer.PdfDocument.Save(stream, false);

	return stream.ToArray();
}
```

## HTML, through a headless browser

A page already written as HTML and CSS can be printed to PDF by a browser with no window. [PuppeteerSharp](https://www.puppeteersharp.com/) and [Playwright for .NET](https://playwright.dev/dotnet/) both drive Chromium. They're examples only: read their licences, and those of the browser they download, and establish whether they're right for you.

The browser is a large download, and runs as a separate process for each PDF unless you keep it open. Give it only HTML you made yourself: a page with scripts, or one that loads other files or addresses, runs them in the browser. Turn scripts off where the page doesn't need them, as below.

Both take sizes as CSS lengths, written here with a full stop whatever the culture:

```csharp
using System.Globalization;

static string Millimetres(double value)
{
	return string.Create(CultureInfo.InvariantCulture, $"{value}mm");
}
```

With PuppeteerSharp, which downloads its browser the first time:

```csharp
using PuppeteerSharp;
using PuppeteerSharp.Media;

static async Task<byte[]> MakeInvoiceWithPuppeteerAsync(string html, MediaSize size, PageMargins margins)
{
	await new BrowserFetcher().DownloadAsync();

	await using IBrowser browser = await Puppeteer.LaunchAsync(new LaunchOptions { Headless = true });
	await using IPage page = await browser.NewPageAsync();

	await page.SetJavaScriptEnabledAsync(false);
	await page.SetContentAsync(html);

	return await page.PdfDataAsync(new PdfOptions
	{
		Width = Millimetres(size.WidthMillimeters),
		Height = Millimetres(size.HeightMillimeters),
		PrintBackground = true,
		MarginOptions = new MarginOptions
		{
			Top = Millimetres(Math.Max(margins.TopMillimeters, 10)),
			Bottom = Millimetres(Math.Max(margins.BottomMillimeters, 10)),
			Left = Millimetres(Math.Max(margins.LeftMillimeters, 10)),
			Right = Millimetres(Math.Max(margins.RightMillimeters, 10)),
		},
	});
}
```

With Playwright, whose browsers are installed once with the `playwright.ps1 install chromium` script its package adds to your build output:

```csharp
using Microsoft.Playwright;

static async Task<byte[]> MakeInvoiceWithPlaywrightAsync(string html, MediaSize size, PageMargins margins)
{
	using IPlaywright playwright = await Playwright.CreateAsync();
	await using IBrowser browser = await playwright.Chromium.LaunchAsync();
	IPage page = await browser.NewPageAsync(new BrowserNewPageOptions { JavaScriptEnabled = false });

	await page.SetContentAsync(html);

	return await page.PdfAsync(new PagePdfOptions
	{
		Width = Millimetres(size.WidthMillimeters),
		Height = Millimetres(size.HeightMillimeters),
		PrintBackground = true,
		Margin = new Margin
		{
			Top = Millimetres(Math.Max(margins.TopMillimeters, 10)),
			Bottom = Millimetres(Math.Max(margins.BottomMillimeters, 10)),
			Left = Millimetres(Math.Max(margins.LeftMillimeters, 10)),
			Right = Millimetres(Math.Max(margins.RightMillimeters, 10)),
		},
	});
}
```

A CSS `@page` rule in the HTML can set the size and margins instead. Where it does, the browser uses it in place of the sizes given here.

## Putting it together

Whichever library makes the PDF, printing it is the same:

```csharp
static async Task PrintInvoiceAsync(IPrinter printer)
{
	(MediaSize size, PageMargins margins) = await GetPageAsync(printer);

	byte[] pdf = MakeInvoiceWithQuestPdf(size, margins);

	await PrintPdfAsync(printer, pdf, size);
}
```

For labels on a printer that prints only black dots, add `ColorMode = ColorMode.BiLevel` to the options, as [Labels and receipts](/docs/guides/labels-and-receipts/#pdf-labels-on-a-custom-size) shows. To see the PDF as it will print before printing it, use [Previewing a print](/docs/guides/previewing-a-print/).
