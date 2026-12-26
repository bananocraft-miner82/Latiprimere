using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Latiprimere;
using Latiprimere.Documents;
using Latiprimere.Documents.Elements;

namespace LatiprimereExamples;

/// <summary>
/// The examples from "Making documents": a packing slip, an invoice, a shipping label and a receipt, laid out in code and printed
/// or saved as PDF.
/// </summary>
internal static class MakingDocuments
{
	/// <summary>
	/// Gets an order to make the documents for.
	/// </summary>
	public static Order SampleOrder { get; } = new Order(
		"SO-4711",
		new DateTime(2026, 12, 10),
		new Address("Ann Example", "1 High Street", "Leeds", "LS1 4AP", "United Kingdom"),
		[
			new OrderLine("WID-001", "Widget", 2, 4.50m),
			new OrderLine("GAD-007", "Gadget, boxed", 1, 12.00m),
			new OrderLine("SPR-030", "Sprocket, large", 10, 0.85m),
		],
		"Leave with a neighbour if no one is in");

	/// <summary>
	/// Prints a packing slip for an order on A4, within the margins the printer can print.
	/// </summary>
	/// <param name="printer">The printer.</param>
	/// <param name="order">The order.</param>
	/// <returns>A task that completes when the slip has been sent.</returns>
	public static async Task PrintPackingSlipAsync(IPrinter printer, Order order)
	{
		PrinterCapabilities capabilities = await printer.GetCapabilitiesAsync();
		PageSettings page = PageSettings.ForPrinter(capabilities, MediaSize.A4);
		Document slip = MakingDocuments.PackingSlip(page, order);

		IPrintJob job = await printer.PrintAsync(slip);

		Console.WriteLine($"Sent the packing slip for {order.Number}, {slip.CountPages()} page(s), as job {job.Id}");
	}

	/// <summary>
	/// Lays out a packing slip: the shop and a barcode of the order's number at the top of every page, where it goes,
	/// a table of what is in the parcel, the courier's note in a box, and page numbers.
	/// </summary>
	/// <param name="page">The paper and margins.</param>
	/// <param name="order">The order.</param>
	/// <returns>The slip.</returns>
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

	/// <summary>
	/// Saves an invoice for an order as a PDF file, to email or keep.
	/// </summary>
	/// <param name="order">The order.</param>
	/// <param name="path">The file to write.</param>
	public static void SaveInvoice(Order order, string path)
	{
		Document invoice = MakingDocuments.Invoice(order);

		using FileStream file = File.Create(path);
		invoice.WritePdf(file);

		Console.WriteLine($"Saved the invoice for {order.Number} as {path}");
	}

	/// <summary>
	/// Lays out an invoice: who from and who to side by side, the lines with their amounts and a total, and a QR code
	/// to pay by.
	/// </summary>
	/// <param name="order">The order.</param>
	/// <returns>The invoice.</returns>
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

	/// <summary>
	/// Prints a shipping label for an order, 102 x 152 mm, on a printer with a driver or one that takes PDF.
	/// </summary>
	/// <param name="printer">The label printer.</param>
	/// <param name="order">The order.</param>
	/// <param name="trackingNumber">The courier's tracking number.</param>
	/// <returns>A task that completes when the label has been sent.</returns>
	public static async Task PrintShippingLabelAsync(IPrinter printer, Order order, string trackingNumber)
	{
		Document label = MakingDocuments.ShippingLabel(order, trackingNumber);

		IPrintJob job = await printer.PrintAsync(label);

		Console.WriteLine($"Sent the shipping label for {order.Number} as job {job.Id}");
	}

	/// <summary>
	/// Lays out a shipping label: who from, a service mark, who to in large type, the tracking number's barcode and a
	/// Data Matrix of the order's number.
	/// </summary>
	/// <param name="order">The order.</param>
	/// <param name="trackingNumber">The courier's tracking number.</param>
	/// <returns>The label.</returns>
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

	/// <summary>
	/// Lays out a receipt for an order on 80 mm paper on a roll, as long as what is on it: the shop, the lines with their
	/// amounts, a total and a QR code.
	/// </summary>
	/// <param name="order">The order.</param>
	/// <returns>The receipt.</returns>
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

	/// <summary>
	/// Lays out cards for a shop's shelves, as many across the page as fit, each with a product's name, price and barcode.
	/// A card is never split between two pages.
	/// </summary>
	/// <param name="page">The paper and margins.</param>
	/// <param name="products">The products.</param>
	/// <returns>The cards.</returns>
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

	/// <summary>
	/// Loads Noto Sans, which has Latin, Greek and Cyrillic, with Noto Sans SC for the Chinese it hasn't, from the
	/// folder the font files are in.
	/// </summary>
	/// <param name="folder">The folder.</param>
	/// <returns>The family.</returns>
	public static FontFamily NotoSans(string folder)
	{
		FontFamily chinese = FontFamily.Create("Noto Sans SC", FontFace.FromFile(Path.Combine(folder, "NotoSansSC-Subset.otf")));

		return FontFamily.Create(
			"Noto Sans",
			FontFace.FromFile(Path.Combine(folder, "NotoSans-Regular.ttf")),
			bold: FontFace.FromFile(Path.Combine(folder, "NotoSans-Bold.ttf")))
			.WithFallbacks(chinese);
	}

	/// <summary>
	/// Lays out a thank-you note to go in the parcel, in English, Greek, Russian and Chinese, in a family of embedded
	/// fonts.
	/// </summary>
	/// <param name="family">The family, such as <see cref="NotoSans"/>'s.</param>
	/// <param name="order">The order.</param>
	/// <returns>The note.</returns>
	public static Document ThankYouNote(FontFamily family, Order order)
	{
		(string Thanks, string Help)[] languages =
		[
			("Thank you for your order", "If you have any questions, write to us and we'll answer as soon as we can."),
			("Ευχαριστούμε για την παραγγελία σας", "Αν έχετε απορίες, γράψτε μας και θα σας απαντήσουμε το συντομότερο."),
			("Спасибо за ваш заказ", "Если у вас есть вопросы, напишите нам, и мы ответим как можно скорее."),
			("感谢您的订购", "如有任何问题，请随时联系我们，我们会尽快回复。")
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

	/// <summary>
	/// Writes an amount in pounds.
	/// </summary>
	/// <param name="amount">The amount.</param>
	/// <returns>The text.</returns>
	private static string Money(decimal amount)
	{
		return "\u00A3" + amount.ToString("#,##0.00", CultureInfo.InvariantCulture);
	}
}
