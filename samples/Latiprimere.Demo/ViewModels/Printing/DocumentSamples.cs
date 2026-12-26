using System.Globalization;
using System.Text.Json;
using Latiprimere.Demo.Resources;
using Latiprimere.Documents;
using Latiprimere.Documents.Elements;
using Latiprimere.Documents.Templates;

namespace Latiprimere.Demo.ViewModels.Printing;

/// <summary>
/// The documents the demo offers, laid out with Latiprimere.Documents (ADR 0078, D13, and ADR 0079, T10): a packing
/// slip, made from a template filled from JSON, and an invoice, a shipping label, a receipt on a roll (ADR 0090) and a
/// thank-you note in Greek, Russian and Chinese, in embedded fonts (ADR 0089, D14), laid out in code.
/// </summary>
internal static class DocumentSamples
{
	/// <summary>The packing slip's name.</summary>
	public const string PackingSlip = "packing-slip";

	/// <summary>The invoice's name.</summary>
	public const string Invoice = "invoice";

	/// <summary>The shipping label's name.</summary>
	public const string ShippingLabel = "shipping-label";

	/// <summary>The receipt's name.</summary>
	public const string Receipt = "receipt";

	/// <summary>The thank-you note's name.</summary>
	public const string ThankYouNote = "thank-you-note";

	/// <summary>Noto Sans, with Noto Sans SC for Chinese, loaded from the executable's resources when first used.</summary>
	private static readonly Lazy<FontFamily> NotoSans = new Lazy<FontFamily>(DocumentSamples.LoadNotoSans);

	/// <summary>
	/// The order the samples are made for, as JSON, which also fills a template file opened without data of its own.
	/// </summary>
	public const string SampleJson = """
		{
		  "Number": "DEMO-1042",
		  "Date": "10 December 2026",
		  "ShipTo": { "Name": "Ann Example", "Street": "1 High Street", "City": "Leeds", "Postcode": "LS1 4AP", "Country": "United Kingdom" },
		  "Lines": [
		    { "Sku": "PAP-080", "Product": "Paper roll, 80 mm", "Quantity": 4, "Price": 1.00 },
		    { "Sku": "LBL-102", "Product": "Label stock, 102 x 152 mm", "Quantity": 2, "Price": 2.50 }
		  ],
		  "Note": "Leave at the door"
		}
		""";

	/// <summary>What the invoice and the receipt are for.</summary>
	private static readonly (string Product, int Quantity, decimal Price)[] Lines = [("Paper roll, 80 mm", 4, 1.00m), ("Label stock, 102 x 152 mm", 2, 2.50m)];

	/// <summary>Gets the choices: a template file of the user's own, or one of the samples.</summary>
	public static IReadOnlyList<OptionChoice> Choices { get; } =
	[
		new OptionChoice(DemoStrings.DocumentFromTemplateFile, null),
		new OptionChoice(DemoStrings.DocumentSamplePackingSlip, DocumentSamples.PackingSlip),
		new OptionChoice(DemoStrings.DocumentSampleInvoice, DocumentSamples.Invoice),
		new OptionChoice(DemoStrings.DocumentSampleShippingLabel, DocumentSamples.ShippingLabel),
		new OptionChoice(DemoStrings.DocumentSampleReceipt, DocumentSamples.Receipt),
		new OptionChoice(DemoStrings.DocumentSampleThankYouNote, DocumentSamples.ThankYouNote)
	];

	/// <summary>
	/// Builds a sample.
	/// </summary>
	/// <param name="name">The sample's name.</param>
	/// <returns>The document.</returns>
	/// <exception cref="ArgumentOutOfRangeException">There's no sample of that name.</exception>
	public static Document Build(string name)
	{
		return name switch
		{
			DocumentSamples.PackingSlip   => DocumentSamples.Fill(DocumentSamples.CreateTemplate(), DocumentSamples.SampleJson),
			DocumentSamples.Invoice       => DocumentSamples.BuildInvoice(),
			DocumentSamples.ShippingLabel => DocumentSamples.BuildShippingLabel(),
			DocumentSamples.Receipt       => DocumentSamples.BuildReceipt(),
			DocumentSamples.ThankYouNote  => DocumentSamples.BuildThankYouNote(),
			_                             => throw new ArgumentOutOfRangeException(nameof(name), name, null)
		};
	}

	/// <summary>
	/// Makes the packing slip as a template, with a placeholder for each of the order's values.
	/// </summary>
	/// <returns>The template.</returns>
	public static DocumentTemplate CreateTemplate()
	{
		return DocumentTemplate.Create(PageSettings.For(MediaSize.A4), document =>
		{
			document.Information(title: "Packing slip", author: "Latiprimere Demo");
			document.DefaultTextStyle(TextStyle.Default.WithSize(10));
			document.Header(header =>
			{
				header.StackHorizontally(row =>
				{
					row.RelativeItem(1).AlignMiddle().Text("Latiprimere Demo", TextStyle.Default.WithSize(18).Bold());
					row.Item(Length.FromMillimeters(60)).Barcode(BarcodeKind.Code128, Placeholder.For("Number"), Length.FromMillimeters(12));
				});
				header.Spacing(Length.FromMillimeters(2));
				header.HorizontalLine();
			});
			document.Content(content =>
			{
				content.Spacing(Length.FromMillimeters(6));
				content.Text(text => text.Span("Packing slip ", TextStyle.Default.WithSize(14).Bold()).Value(Placeholder.For("Number"), TextStyle.Default.WithSize(14)));
				content.Text(text => text.Span("Ordered ").Value(Placeholder.For("Date")));
				content.Spacing(Length.FromMillimeters(6));
				content.Text("Ship to", TextStyle.Default.Bold());
				content.Text(Placeholder.For("ShipTo.Name"));
				content.Text(Placeholder.For("ShipTo.Street"));
				content.Text(text => text.Value(Placeholder.For("ShipTo.City")).Span(" ").Value(Placeholder.For("ShipTo.Postcode")));
				content.Text(Placeholder.For("ShipTo.Country"));
				content.Spacing(Length.FromMillimeters(6));
				content.Table(table =>
				{
					table.Columns(columns => columns.Fixed(Length.FromMillimeters(30)).Relative().Auto());
					table.HeaderStyle(TextStyle.Default.Bold());
					table.AlternateRowBackground(Color.FromGray(240));
					table.Header("Item", "Description", "Quantity");
					table.RowsFor("Lines", row => row.Cells(Placeholder.For("Sku"), Placeholder.For("Product"), Placeholder.For("Quantity")));
				});
				content.When("Note").StackVertically(note =>
				{
					note.Spacing(Length.FromMillimeters(6));
					note.Border(Length.FromPoints(0.5)).Padding(Length.FromMillimeters(3)).Text(Placeholder.For("Note"), TextStyle.Default.Italic());
				});
			});
			document.Footer(footer => footer.AlignCenter().PageNumber("Page {0} of {1}"));
		});
	}

	/// <summary>
	/// Fills a template from JSON.
	/// </summary>
	/// <param name="template">The template.</param>
	/// <param name="json">The data.</param>
	/// <returns>The document.</returns>
	/// <exception cref="JsonException">The data isn't JSON.</exception>
	/// <exception cref="DocumentTemplateException">The data doesn't fill the template.</exception>
	public static Document Fill(DocumentTemplate template, string json)
	{
		using JsonDocument data = JsonDocument.Parse(json);

		return template.Build(DocumentModel.FromJson(data.RootElement));
	}

	/// <summary>
	/// Builds the invoice: who from and who to, the lines with their amounts and a total, and a QR code to pay by.
	/// </summary>
	/// <returns>The invoice.</returns>
	private static Document BuildInvoice()
	{
		(string Product, int Quantity, decimal Price)[] lines = DocumentSamples.Lines;
		TextStyle bold = TextStyle.Default.Bold();

		return Document.Create(PageSettings.For(MediaSize.A4).WithMargins(Length.FromMillimeters(20)), document =>
		{
			document.Information(title: "Invoice INV-1042", author: "Latiprimere Demo");
			document.DefaultTextStyle(TextStyle.Default.WithSize(10));
			document.Content(content =>
			{
				content.StackHorizontally(row =>
				{
					row.RelativeItem(1).Text("Latiprimere Demo", TextStyle.Default.WithSize(16).Bold());
					row.RelativeItem(1).Text("Invoice INV-1042", TextStyle.Default.WithSize(16).Bold(), TextAlignment.Right);
				});
				content.Spacing(Length.FromMillimeters(10));
				content.Table(table =>
				{
					table.Columns(columns => columns.Relative().Auto().Fixed(Length.FromMillimeters(25)));
					table.HeaderStyle(bold);
					table.Header(row =>
					{
						row.Cell().Text("Description");
						row.Cell().Text("Quantity", alignment: TextAlignment.Right);
						row.Cell().Text("Amount", alignment: TextAlignment.Right);
					});

					foreach ((string product, int quantity, decimal price) in lines)
					{
						table.Row(row =>
						{
							row.Cell().Text(product);
							row.Cell().Text(quantity.ToString(CultureInfo.InvariantCulture), alignment: TextAlignment.Right);
							row.Cell().Text(DocumentSamples.Money(quantity * price), alignment: TextAlignment.Right);
						});
					}

					table.Footer(row =>
					{
						row.Cell(columnSpan: 2).Text("Total", bold, TextAlignment.Right);
						row.Cell().Text(DocumentSamples.Money(lines.Sum(line => line.Quantity * line.Price)), bold, TextAlignment.Right);
					});
				});
				content.Spacing(Length.FromMillimeters(10));
				content.StackHorizontally(row =>
				{
					row.RelativeItem(1).AlignMiddle().Text("Scan the code to pay online.");
					row.Item(Length.FromMillimeters(25)).QrCode("https://example.com/pay/INV-1042");
				}, spacing: Length.FromMillimeters(5));
			});
			document.Footer(footer => footer.AlignRight().PageNumber("Page {0} of {1}", TextStyle.Default.WithSize(8)));
		});
	}

	/// <summary>
	/// Builds the shipping label, 102 x 152 mm: who to in large type, the tracking number's barcode and a Data Matrix.
	/// </summary>
	/// <returns>The label.</returns>
	private static Document BuildShippingLabel()
	{
		return Document.Create(PageSettings.For(MediaSize.Custom(102, 152)).WithMargins(Length.FromMillimeters(4)), document => document.Content(content =>
		{
			content.Text("From Latiprimere Demo", TextStyle.Default.WithSize(8));
			content.Spacing(Length.FromMillimeters(3));
			content.HorizontalLine(Length.FromPoints(2));
			content.Spacing(Length.FromMillimeters(3));
			content.Text("Ann Example", TextStyle.Default.WithSize(16).Bold());
			content.Text("1 High Street", TextStyle.Default.WithSize(14));
			content.Text("Leeds", TextStyle.Default.WithSize(14));
			content.Text("LS1 4AP", TextStyle.Default.WithSize(20).Bold());
			content.Spacing(Length.FromMillimeters(3));
			content.HorizontalLine(Length.FromPoints(2));
			content.Spacing(Length.FromMillimeters(5));
			content.AlignCenter().Barcode(BarcodeKind.Code128, "1Z999AA10123456784", Length.FromMillimeters(22));
			content.Spacing(Length.FromMillimeters(5));
			content.StackHorizontally(row =>
			{
				row.Item(Length.FromMillimeters(18)).DataMatrix("DEMO-1042");
				row.RelativeItem(1).AlignMiddle().Text("Order DEMO-1042, 6 items");
			}, spacing: Length.FromMillimeters(4));
		}));
	}

	/// <summary>
	/// Builds the receipt, on 80 mm paper on a roll, as long as what is on it: the lines with their amounts, a total and
	/// a QR code.
	/// </summary>
	/// <returns>The receipt.</returns>
	private static Document BuildReceipt()
	{
		TextStyle bold = TextStyle.Default.WithSize(12).Bold();

		return Document.Create(PageSettings.ForRoll(Length.FromMillimeters(80)), document =>
		{
			document.Information(title: "Receipt DEMO-1042", author: "Latiprimere Demo");
			document.DefaultTextStyle(TextStyle.Default.WithSize(10));
			document.Content(content =>
			{
				content.Text("Latiprimere Demo", TextStyle.Default.WithSize(18).Bold(), TextAlignment.Center);
				content.Spacing(Length.FromMillimeters(3));
				content.HorizontalLine();
				content.Spacing(Length.FromMillimeters(3));
				content.Table(table =>
				{
					table.Columns(columns => columns.Relative().Auto());

					foreach ((string product, int quantity, decimal price) in DocumentSamples.Lines)
					{
						table.Row(row =>
						{
							row.Cell().Text($"{quantity} x {product}");
							row.Cell().Text(DocumentSamples.Money(quantity * price), alignment: TextAlignment.Right);
						});
					}

					table.Footer(row =>
					{
						row.Cell().Text("Total", bold);
						row.Cell().Text(DocumentSamples.Money(DocumentSamples.Lines.Sum(line => line.Quantity * line.Price)), bold, TextAlignment.Right);
					});
				});
				content.Spacing(Length.FromMillimeters(5));
				content.AlignCenter().Width(Length.FromMillimeters(25)).QrCode("https://example.com/orders/DEMO-1042");
				content.Spacing(Length.FromMillimeters(3));
				content.Text("Thank you for visiting", alignment: TextAlignment.Center);
			});
		});
	}

	/// <summary>
	/// Builds the thank-you note, A5: thanks in English, Greek, Russian and Chinese, in Noto Sans, which falls back to
	/// Noto Sans SC for the Chinese, each embedded.
	/// </summary>
	/// <returns>The note.</returns>
	private static Document BuildThankYouNote()
	{
		(string Thanks, string Help)[] languages =
		[
			("Thank you for your order", "If you have any questions, write to us and we'll answer as soon as we can."),
			("Ευχαριστούμε για την παραγγελία σας", "Αν έχετε απορίες, γράψτε μας και θα σας απαντήσουμε το συντομότερο."),
			("Спасибо за ваш заказ", "Если у вас есть вопросы, напишите нам, и мы ответим как можно скорее."),
			("感谢您的订购", "如有任何问题，请随时联系我们，我们会尽快回复。")
		];

		TextStyle text = TextStyle.Default.WithFamily(DocumentSamples.NotoSans.Value).WithSize(11);

		return Document.Create(PageSettings.For(MediaSize.A5), document =>
		{
			document.Information(title: "Thank you", author: "Latiprimere Demo");
			document.DefaultTextStyle(text);
			document.Content(content =>
			{
				content.Text("Latiprimere Demo", text.WithSize(18).Bold());
				content.Spacing(Length.FromMillimeters(6));

				foreach ((string thanks, string help) in languages)
				{
					content.Text(thanks, text.WithSize(14).Bold());
					content.Text(help);
					content.Spacing(Length.FromMillimeters(4));
				}

				content.Text("Order DEMO-1042", text.Italic());
			});
		});
	}

	/// <summary>
	/// Loads Noto Sans, regular and bold, with Noto Sans SC for the Chinese it hasn't, from the executable's resources,
	/// where the project puts samples/Fonts.
	/// </summary>
	/// <returns>The family.</returns>
	private static FontFamily LoadNotoSans()
	{
		FontFamily chinese = FontFamily.Create("Noto Sans SC", DocumentSamples.Face("NotoSansSC-Subset.otf"));

		return FontFamily.Create("Noto Sans", DocumentSamples.Face("NotoSans-Regular.ttf"), bold: DocumentSamples.Face("NotoSans-Bold.ttf")).WithFallbacks(chinese);
	}

	/// <summary>
	/// Loads a face from the executable's resources.
	/// </summary>
	/// <param name="file">The font's file name.</param>
	/// <returns>The face.</returns>
	private static FontFace Face(string file)
	{
		using Stream stream = typeof(DocumentSamples).Assembly.GetManifestResourceStream("Fonts." + file) ?? throw new InvalidOperationException("The demo is built without its font " + file + ".");

		return FontFace.FromStream(stream);
	}

	/// <summary>
	/// Writes an amount in euros.
	/// </summary>
	/// <param name="amount">The amount.</param>
	/// <returns>The text.</returns>
	private static string Money(decimal amount)
	{
		return "\u20AC" + amount.ToString("0.00", CultureInfo.InvariantCulture);
	}
}
