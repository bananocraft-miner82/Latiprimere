---
title: Making documents
description: Lay out packing slips, invoices, shipping labels and receipts in code, with text, tables, images and barcodes, and print them or save them as PDF.
sidebar:
  order: 6
---

`Latiprimere.Documents` lays out documents in code: text that wraps and flows across pages, rows and columns, tables whose header repeats on each page, lines and boxes, images, and barcodes and QR codes drawn as shapes. It writes them as PDF, which every print system Latiprimere supports can print, and which you can save, email or [preview](/docs/guides/previewing-a-print/).

```sh
dotnet add package Latiprimere.Documents --prerelease
```

It has no other dependencies, and like the rest of Latiprimere it works with trimming and Native AOT. A document is a value you build, not a service, so there's nothing to register.

The code on this page is in the [Examples sample](https://github.com/bananocraft-miner82/Latiprimere/tree/main/samples/Latiprimere.Examples), in `MakingDocuments.cs`, and is built with every change. The documents are made for this order:

```csharp
internal sealed record Order(string Number, DateTime Date, Address ShipTo, IReadOnlyList<OrderLine> Lines, string? Note);

internal sealed record OrderLine(string Sku, string Product, int Quantity, decimal UnitPrice);

internal sealed record Address(string Name, string Street, string City, string Postcode, string Country);
```

## A packing slip

`Document.Create` takes the page and a description of the document: a header and a footer, which go on every page, and the content between them, which takes as many pages as it needs.

```csharp
public static Document PackingSlip(PageSettings page, Order order)
{
	return Document.Create(page, document =>
	{
		document.Information(title: "Packing slip", author: "Corner Shop");
		document.DefaultTextStyle(TextStyle.Default.WithSize(10));

		document.Header(header =>
		{
			header.StackHorizontally(row =>
			{
				row.RelativeItem(1).AlignMiddle().Text("Corner Shop", TextStyle.Default.WithSize(18).Bold());
				row.Item(Length.FromMillimeters(60)).Barcode(BarcodeKind.Code128, order.Number, Length.FromMillimeters(12));
			});
			header.Spacing(Length.FromMillimeters(2));
			header.HorizontalLine();
		});

		document.Content(content =>
		{
			content.Spacing(Length.FromMillimeters(6));
			content.Text(text => text.Span("Packing slip ", TextStyle.Default.WithSize(14).Bold()).Span(order.Number, TextStyle.Default.WithSize(14)));
			content.Text("Ordered " + order.Date.ToString("d MMMM yyyy", CultureInfo.InvariantCulture));
			content.Spacing(Length.FromMillimeters(6));

			content.Text("Ship to", TextStyle.Default.Bold());
			content.Text(order.ShipTo.Name);
			content.Text(order.ShipTo.Street);
			content.Text(order.ShipTo.City + " " + order.ShipTo.Postcode);
			content.Text(order.ShipTo.Country);
			content.Spacing(Length.FromMillimeters(6));

			content.Table(table =>
			{
				table.Columns(columns => columns.Fixed(Length.FromMillimeters(30)).Relative().Auto());
				table.HeaderStyle(TextStyle.Default.Bold());
				table.AlternateRowBackground(Color.FromGray(240));
				table.Header("Item", "Description", "Quantity");

				foreach (OrderLine line in order.Lines)
				{
					table.Row(line.Sku, line.Product, line.Quantity.ToString(CultureInfo.InvariantCulture));
				}
			});

			if (order.Note is not null)
			{
				content.StackVertically(note =>
				{
					note.Spacing(Length.FromMillimeters(6));
					note.Border(Length.FromPoints(0.5)).Padding(Length.FromMillimeters(3)).Text(order.Note, TextStyle.Default.Italic());
				});
			}
		});

		document.Footer(footer => footer.AlignCenter().PageNumber("Page {0} of {1}"));
	});
}
```

Print it as any other content, on the paper it was laid out for:

```csharp
public static async Task PrintPackingSlipAsync(IPrinter printer, Order order)
{
	PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync();
	PageSettings page = PageSettings.ForPrinter(capabilities, MediaSize.A4);
	Document slip = MakingDocuments.PackingSlip(page, order);

	IPrintJob job = await printer.PrintAsync(slip);

	Console.WriteLine($"Sent the packing slip for {order.Number}, {slip.CountPages()} page(s), as job {job.Id}");
}
```

`PrintAsync` prints a document on its page's paper; give it `PrintOptions` and a cancellation token for anything else, such as copies, or call `SubmitAsync` with `ToPrintContent()` yourself. `PageSettings.ForPrinter` gives 10 mm margins, widened to the printer's own where it can't print that close to the edge, so nothing falls where it can't print; where the printer doesn't list its margins for the paper, 5 mm is assumed. `PageSettings.For(size)` is for a document that isn't made for one printer, with 10 mm margins. `WithMargins` changes them, never narrower than the printer's, and `Landscape()` turns the page. Lengths come from `Length.FromMillimeters`, `FromPoints`, `FromCentimeters` and `FromInches`.

## How a page is laid out

Each element is given a width, and takes the height it needs:

- **A panel** holds elements, placing them as its mode says. `StackVertically` puts them one under another, with `Spacing` between them; `Content`, the header and the footer are stacked vertically. `StackHorizontally` puts them side by side: `RelativeItem(share)` takes a share of the width the other items leave, `AutoItem()` is as wide as its content, and `Item(width)` is as wide as you say. `Absolute` places each at a position of its own, with `At(x, y)`, or over the whole panel, with `Fill()`; where they overlap, the last is drawn on top. `FlowHorizontally` puts them along a line and starts a new one when the next doesn't fit, as for [a page of cards](#a-page-of-cards); `FlowVertically` puts them down a column and starts a new one to its right, at the height a `Height` around it gives or at the bottom of the page. A flow never splits an item: it goes on on the next page with the next line or column.
- **Decorations** wrap one element: `Padding`, `Border`, `Background`, `AlignCenter` and the other alignments, `Width`, `Height` and their minimums and maximums. Each returns a builder for what goes inside, so they chain: `note.Border(...).Padding(...).Text(...)`.
- **A table** has fixed, relative or automatic columns, each with an optional alignment, such as `Relative(1, HorizontalAlignment.Right)` for money. Its header rows repeat at the top of each page it continues on, with `HeaderStyle` and `HeaderBackground`. `Lines(TableLines.Grid)` draws every line, or a `TableLines` chooses those around the table, between rows, between columns and under the header. A row is never split: it moves to the next page whole.
- **Text** wraps at spaces and after hyphens, and breaks a word longer than the line between its characters. A paragraph split across pages leaves at least two lines at the bottom and carries at least two to the top, unless you set `MinimumLinesAtPageBreak`. `MaxLines` and `Ellipsis` cut it short.
- **`PageNumber("Page {0} of {1}")`** writes the page and the total. The whole document is laid out before anything is written, so the total is known on page 1.

`KeepTogether()` moves an element to the next page whole rather than splitting it, unless it's taller than a page; `ShowOnce()` shows an element in the header or footer on the first page only.

Something that can never fit, such as a table row taller than the page, throws `DocumentLayoutException`. So does a document longer than `Document.MaxPages`, 10,000 pages, so a mistake in a loop can't fill memory.

## An invoice, saved as PDF

`WritePdf` writes the document to a stream, such as a file or an email attachment, writing as it goes, and `ToPdf()` gives the bytes. ASP.NET Core's response body refuses synchronous writes: use `await document.WritePdfAsync(response.Body, cancellationToken)`, or return `Results.File(document.ToPdf(), "application/pdf")`.

```csharp
public static void SaveInvoice(Order order, string path)
{
	Document invoice = MakingDocuments.Invoice(order);

	using FileStream file = File.Create(path);
	invoice.WritePdf(file);

	Console.WriteLine($"Saved the invoice for {order.Number} as {path}");
}
```

The invoice puts two columns side by side, aligns the amounts to the right, adds a total in the table's footer, and a QR code to pay by:

```csharp
public static Document Invoice(Order order)
{
	string invoiceNumber = "INV-" + order.Number[3..];
	decimal total = order.Lines.Sum(line => line.Quantity * line.UnitPrice);
	TextStyle bold = TextStyle.Default.Bold();

	return Document.Create(PageSettings.For(MediaSize.A4).WithMargins(Length.FromMillimeters(20)), document =>
	{
		document.Information(title: "Invoice " + invoiceNumber, author: "Corner Shop");
		document.DefaultTextStyle(TextStyle.Default.WithSize(10));

		document.Content(content =>
		{
			content.StackHorizontally(row =>
			{
				row.RelativeItem(1).StackVertically(from =>
				{
					from.Text("Corner Shop", TextStyle.Default.WithSize(16).Bold());
					from.Text("12 Market Place");
					from.Text("York YO1 8AA");
				});
				row.RelativeItem(1).StackVertically(heading =>
				{
					heading.Text("Invoice", TextStyle.Default.WithSize(20).Bold(), TextAlignment.Right);
					heading.Text(invoiceNumber, alignment: TextAlignment.Right);
					heading.Text(order.Date.ToString("d MMMM yyyy", CultureInfo.InvariantCulture), alignment: TextAlignment.Right);
				});
			});
			content.Spacing(Length.FromMillimeters(10));

			content.Text("Bill to", bold);
			content.Text(order.ShipTo.Name);
			content.Text(order.ShipTo.Street);
			content.Text(order.ShipTo.City + " " + order.ShipTo.Postcode);
			content.Spacing(Length.FromMillimeters(8));

			content.Table(table =>
			{
				table.Columns(columns => columns.Relative().Auto().Fixed(Length.FromMillimeters(25)).Fixed(Length.FromMillimeters(25)));
				table.HeaderStyle(bold);
				table.Header(row =>
				{
					row.Cell().Text("Description");
					row.Cell().Text("Quantity", alignment: TextAlignment.Right);
					row.Cell().Text("Unit price", alignment: TextAlignment.Right);
					row.Cell().Text("Amount", alignment: TextAlignment.Right);
				});

				foreach (OrderLine line in order.Lines)
				{
					table.Row(row =>
					{
						row.Cell().Text(line.Product);
						row.Cell().Text(line.Quantity.ToString(CultureInfo.InvariantCulture), alignment: TextAlignment.Right);
						row.Cell().Text(MakingDocuments.Money(line.UnitPrice), alignment: TextAlignment.Right);
						row.Cell().Text(MakingDocuments.Money(line.Quantity * line.UnitPrice), alignment: TextAlignment.Right);
					});
				}

				table.Footer(row =>
				{
					row.Cell(columnSpan: 3).Text("Total", bold, TextAlignment.Right);
					row.Cell().Text(MakingDocuments.Money(total), bold, TextAlignment.Right);
				});
			});
			content.Spacing(Length.FromMillimeters(10));

			content.StackHorizontally(row =>
			{
				row.RelativeItem(1).AlignMiddle().Text("Please pay within 30 days, quoting " + invoiceNumber + ", or scan the code to pay online.");
				row.Item(Length.FromMillimeters(25)).QrCode("https://example.com/pay/" + invoiceNumber);
			}, spacing: Length.FromMillimeters(5));
		});

		document.Footer(footer => footer.AlignRight().PageNumber("Page {0} of {1}", TextStyle.Default.WithSize(8)));
	});
}
```

## A shipping label

A label is a document on the label's size, here 102 x 152 mm, with margins to suit it. Printed on a label printer with a driver or one that takes PDF, it's sized to the label; [PDF labels on a custom size](/docs/guides/labels-and-receipts/#pdf-labels-on-a-custom-size) says how to check the printer takes the size, and why `ColorMode.BiLevel` keeps barcodes sharp.

```csharp
public static async Task PrintShippingLabelAsync(IPrinter printer, Order order, string trackingNumber)
{
	Document label = MakingDocuments.ShippingLabel(order, trackingNumber);

	IPrintJob job = await printer.PrintAsync(label);

	Console.WriteLine($"Sent the shipping label for {order.Number} as job {job.Id}");
}
```

```csharp
public static Document ShippingLabel(Order order, string trackingNumber)
{
	PageSettings page = PageSettings.For(MediaSize.Custom(102, 152)).WithMargins(Length.FromMillimeters(4));

	return Document.Create(page, document => document.Content(content =>
	{
		content.StackHorizontally(row =>
		{
			row.RelativeItem(1).StackVertically(from =>
			{
				from.Text("From", TextStyle.Default.WithSize(7));
				from.Text("Corner Shop, 12 Market Place, York YO1 8AA", TextStyle.Default.WithSize(8));
			});
			row.AutoItem().Background(Color.Black).Padding(Length.FromMillimeters(2)).Text("48", TextStyle.Default.WithSize(28).Bold().WithColor(Color.White));
		}, spacing: Length.FromMillimeters(3));
		content.Spacing(Length.FromMillimeters(3));
		content.HorizontalLine(Length.FromPoints(2));
		content.Spacing(Length.FromMillimeters(3));

		content.Text("To", TextStyle.Default.WithSize(8));
		content.Text(order.ShipTo.Name, TextStyle.Default.WithSize(16).Bold());
		content.Text(order.ShipTo.Street, TextStyle.Default.WithSize(14));
		content.Text(order.ShipTo.City, TextStyle.Default.WithSize(14));
		content.Text(order.ShipTo.Postcode, TextStyle.Default.WithSize(20).Bold());
		content.Spacing(Length.FromMillimeters(3));
		content.HorizontalLine(Length.FromPoints(2));
		content.Spacing(Length.FromMillimeters(5));

		content.AlignCenter().Barcode(BarcodeKind.Code128, trackingNumber, Length.FromMillimeters(22));
		content.Spacing(Length.FromMillimeters(5));

		content.StackHorizontally(row =>
		{
			row.Item(Length.FromMillimeters(18)).DataMatrix(order.Number);
			row.RelativeItem(1).AlignMiddle().Text($"Order {order.Number}, {order.Lines.Sum(line => line.Quantity)} items");
		}, spacing: Length.FromMillimeters(4));
	}));
}
```

For a label printer you'd rather send its own language, the same document can be sent as ZPL, in the printer's own dots: see [Print a document on a label or receipt printer](/docs/guides/labels-and-receipts/#print-a-document-on-a-label-or-receipt-printer).

## A receipt on a roll

A receipt is as long as what is on it. `PageSettings.ForRoll(width)` is a page on paper from a roll: it has a width, and ends after its content:

```csharp
public static Document Receipt(Order order)
{
	TextStyle bold = TextStyle.Default.WithSize(12).Bold();

	return Document.Create(PageSettings.ForRoll(Length.FromMillimeters(80)), document =>
	{
		document.Information(title: "Receipt " + order.Number, author: "Corner Shop");
		document.DefaultTextStyle(TextStyle.Default.WithSize(10));

		document.Content(content =>
		{
			content.Text("Corner Shop", TextStyle.Default.WithSize(18).Bold(), TextAlignment.Center);
			content.Text("12 Market Place, York YO1 8AA", alignment: TextAlignment.Center);
			content.Spacing(Length.FromMillimeters(3));
			content.HorizontalLine();
			content.Spacing(Length.FromMillimeters(3));

			content.Table(table =>
			{
				table.Columns(columns => columns.Relative().Auto());

				foreach (OrderLine line in order.Lines)
				{
					table.Row(row =>
					{
						row.Cell().Text($"{line.Quantity} x {line.Product}");
						row.Cell().Text(MakingDocuments.Money(line.Quantity * line.UnitPrice), alignment: TextAlignment.Right);
					});
				}

				table.Footer(row =>
				{
					row.Cell().Text("Total", bold);
					row.Cell().Text(MakingDocuments.Money(order.Lines.Sum(line => line.Quantity * line.UnitPrice)), bold, TextAlignment.Right);
				});
			});
			content.Spacing(Length.FromMillimeters(5));

			content.AlignCenter().Width(Length.FromMillimeters(25)).QrCode("https://example.com/orders/" + order.Number);
			content.Spacing(Length.FromMillimeters(3));
			content.Text("Thank you for visiting", alignment: TextAlignment.Center);
		});
	});
}
```

Give the roll the paper's full width, such as 80 or 58 mm. Its margins are 5 mm unless you choose others with `WithMargins`; a receipt printer usually can't print the outer few millimetres of its paper, 4 mm at each side of an 80 mm roll.

- **A document on a roll is one page,** its header at the top and its footer after the content. It starts another page only at a page break, or past 5,080 mm, the most the printers' paper settings allow for.
- **A roll can't be landscape,** and `FlowVertically` without a height makes one column, as there is no bottom of the page to turn at.
- **`document.GetPaper()`** gives the paper to print on, with the length the document came to. `PrintAsync` prints on that paper, so give another `MediaSize` for a printer that doesn't take custom sizes. `Page.Size` has the greatest length a page can be, not this one's.

To print it on an ESC/POS receipt printer, which takes no PDF, see [Print a document on a label or receipt printer](/docs/guides/labels-and-receipts/#print-a-document-on-a-label-or-receipt-printer).

## A page of cards

For the same small thing many times, such as shelf cards, badges or a sheet of labels, let the items flow. As many go across as fit, and each line is as tall as its tallest card:

```csharp
public static Document ShelfCards(PageSettings page, IReadOnlyList<OrderLine> products)
{
	return Document.Create(page, document => document.Content(content => content.FlowHorizontally(flow =>
	{
		foreach (OrderLine product in products)
		{
			flow.Item(Length.FromMillimeters(55)).Border(Length.FromPoints(0.5)).Padding(Length.FromMillimeters(3)).StackVertically(card =>
			{
				card.Text(product.Product, TextStyle.Default.WithSize(12).Bold());
				card.Text(MakingDocuments.Money(product.UnitPrice), TextStyle.Default.WithSize(18));
				card.Barcode(BarcodeKind.Code128, product.Sku, Length.FromMillimeters(10));
			}, spacing: Length.FromMillimeters(2));
		}
	}, spacing: Length.FromMillimeters(5), lineSpacing: Length.FromMillimeters(5))));
}
```

An item without a width is as wide as its content. `spacing` is between the items on a line, and `lineSpacing` between lines. In a [template](/docs/guides/document-templates/), repeat the card for each item of a list: `flow.Item(width).Repeat("Products")`.

## Barcodes and QR codes

`Barcode(kind, data)` draws Code 128, Code 39, EAN-13, EAN-8, UPC-A, Interleaved 2 of 5, QR codes, Data Matrix and PDF417; `QrCode(data)` and `DataMatrix(data)` are shorthands. They're drawn as filled rectangles, each bar a whole number of modules, with the quiet zone each symbology needs kept clear, so they scan from any printer. Linear codes print their text underneath unless `showText: false` is given.

The data is checked when the barcode is added, by the same rules, with the same messages, as `Latiprimere.Documents.Commands` uses for ZPL and ESC/POS barcodes.

Give a barcode a module width, or let it fit the width it's given, rounded down to whole modules. A barcode fitted to its space takes all the space it's offered, so in a row give it `Item(width)` rather than `AutoItem()`, as the packing slip does; in an `AutoItem` it would take the whole row.

## Images

`Image(DocumentImage.FromFile(path))` draws a JPEG or a PNG, fitted to its space unless `ImageFit.Cover` or `ImageFit.Stretch` is chosen; put it in a `Width` or `Height` to size it. JPEGs are written as they are, without being decoded. A PNG's transparency is laid over white. An image used on every page, such as a logo in the header, is written into the PDF once.

## Fonts and characters

Choose a font with `TextStyle.WithFamily`, and the rest of the style with `WithSize`, `Bold()`, `Italic()`, `WithColor`, `Underline()`, `WithLineHeight` and `WithLetterSpacing`. Kerning is on unless `WithKerning(false)` turns it off. A document's `DefaultTextStyle` is the style of text that gives none of its own; text with a style of its own has that whole style, so make each from one, as the thank-you note below does.

### The standard fonts

PDF's standard fonts are in every PDF reader and printer, so nothing is embedded: `FontFamily.Helvetica`, `Times` and `Courier`, each regular, bold, italic and bold italic, and `Symbol` and `ZapfDingbats`. Helvetica is the default.

They have the characters of Western European languages, as Windows-1252 has them: the accented Latin letters, the euro and pound signs, and typographic quotes and dashes. A character outside them throws an `ArgumentException` when the text is added, naming it and where it is. `TextStyle.WithMissingCharacter('?')` prints a character of your choice in its place instead, for text from data you don't control.

### Your own fonts

For other scripts, or your own typeface, load a TrueType or OpenType font, a `.ttf`, `.otf`, `.ttc` or `.otc` file, and make a family of it. Each face is a `FontFace`, from `FontFace.FromFile`, `FromStream`, `FromStreamAsync` or `FromBytes`; a collection's other faces are chosen by their number, from 0. `FontFamily.Create` takes a name and the regular face, with bold, italic and bold italic if you have them:

```csharp
public static FontFamily NotoSans(string folder)
{
	FontFamily chinese = FontFamily.Create("Noto Sans SC", FontFace.FromFile(Path.Combine(folder, "NotoSansSC-Subset.otf")));

	return FontFamily.Create(
		"Noto Sans",
		FontFace.FromFile(Path.Combine(folder, "NotoSans-Regular.ttf")),
		bold: FontFace.FromFile(Path.Combine(folder, "NotoSans-Bold.ttf")))
		.WithFallbacks(chinese);
}
```

Load each font once and keep the family, as loading reads the whole file; a family is immutable, and can be used by many documents at once. Its name is yours, but can't be one of the standard families'.

Each document embeds only the glyphs it uses of each face, so a PDF in a large font stays small. Its text copies and searches as it was written, in any PDF reader. Kerning comes from the font's `GPOS` or `kern` table.

**A face you haven't got is made from the regular one,** as word processors do: bold by drawing the outlines thicker, italic by slanting them 12°. A real face looks better; a made one prints the same everywhere.

**Fallbacks** give a family the characters it hasn't. `WithFallbacks` lists other families, and each character the family has no glyph for is taken from the first that has one, in the same bold or italic. The family above takes its Chinese from Noto Sans SC. A character none of them has throws an `ArgumentException` naming every font tried, unless the style has a missing character. A standard family can have fallbacks too: `FontFamily.Helvetica.WithFallbacks(notoSansSC)`. A family can have at most 32 fallbacks, and their own fallbacks, which text doesn't use, can go at most 8 families deep.

The thank-you note in the Examples sample, in English, Greek, Russian and Chinese:

```csharp
public static Document ThankYouNote(FontFamily family, Order order)
{
	(string Thanks, string Help)[] languages =
	[
		("Thank you for your order", "If you have any questions, write to us and we'll answer as soon as we can."),
		("Ευχαριστούμε για την παραγγελία σας", "Αν έχετε απορίες, γράψτε μας και θα σας απαντήσουμε το συντομότερο."),
		("Спасибо за ваш заказ", "Если у вас есть вопросы, напишите нам, и мы ответим как можно скорее."),
		("感谢您的订购", "如有任何问题，请随时联系我们，我们会尽快回复。"),
	];
	TextStyle text = TextStyle.Default.WithFamily(family).WithSize(11);

	return Document.Create(PageSettings.For(MediaSize.A5), document =>
	{
		document.Information(title: "Thank you", author: "Corner Shop");
		document.DefaultTextStyle(text);
		document.Content(content =>
		{
			content.Text("Corner Shop", text.WithSize(18).Bold());
			content.Spacing(Length.FromMillimeters(6));

			foreach ((string thanks, string help) in languages)
			{
				content.Text(thanks, text.WithSize(14).Bold());
				content.Text(help);
				content.Spacing(Length.FromMillimeters(4));
			}

			content.Text("Order " + order.Number, text.Italic());
		});
	});
}
```

Its headings are in Noto Sans Bold, its Chinese heading in a bold made from Noto Sans SC, and its last line in an italic made from Noto Sans Regular. The fonts are in the sample's [Fonts folder](https://github.com/bananocraft-miner82/Latiprimere/tree/main/samples/Fonts), under the SIL Open Font License.

**Scripts:** Latin, Greek and Cyrillic, and Chinese, Japanese and Korean, whose lines break between characters, but not before closing punctuation or small kana, nor after opening brackets. A letter written as a base letter and combining accents prints as the accented letter, where the font has it. Characters outside the Basic Multilingual Plane, such as emoji and rarer CJK ideographs, print when the font has them.

**Fonts are files from outside your code,** so they're read as untrusted: a face is at most 64 MB, and a damaged or hostile font throws an `ArgumentException` when it's loaded, rather than reaching the PDF. A font whose licence doesn't allow embedding, as its `OS/2` table says, is refused the same way, as is one with only bitmaps. Check each font's licence for what else it allows: whether it may be shipped with your application, for one.

A [template](/docs/guides/document-templates/) carries its fonts, so it prints the same on any computer.

## Previewing

A document prints, previews and saves as a PDF does, as `ToPrintContent()` is a PDF: pass it to [`PrintPreview`](/docs/guides/previewing-a-print/) to show its pages before printing.

## What it doesn't do

- **Scripts that need shaping,** such as Arabic, Hebrew, Devanagari and Thai, as well as ligatures, a font's other glyph substitutions, and vertical text. Each character prints as the font's glyph for it, by its character map.
- **Justified Chinese and Japanese lines don't fill their width:** justifying widens the spaces, and these lines have none.
- **Right-to-left text, hyphenation, hyperlinks and text that runs on from one column to the next,** none of which print-first documents usually need.
- **Reports with charts, or documents laid out from HTML.** For those, make the PDF with another library and print it, as [Printing PDFs from other libraries](/docs/guides/printing-pdfs-from-other-libraries/) shows.
- **Pages of different sizes in one document,** and cells whose content flows across a page break.
- **CMYK and spot colours.** Colours are RGB or grey.

To fill the same layout with different data, or to let someone change the layout without changing code, save it as a [template](/docs/guides/document-templates/).
