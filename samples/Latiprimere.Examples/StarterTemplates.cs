using System;
using System.Globalization;
using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using System.Threading;
using System.Threading.Tasks;
using Latiprimere;
using Latiprimere.Documents;
using Latiprimere.Documents.Elements;
using Latiprimere.Documents.Templates;
using Latiprimere.Preview;
using Microsoft.Extensions.DependencyInjection;

namespace LatiprimereExamples;

/// <summary>
/// The templates Latiprimere Designer offers to start from: an invoice, a packing slip and a shipping label. Each is
/// saved in the Templates folder with its model's description, sample data and a picture, which the app carries.
/// <c>dotnet run -- save-starters Templates</c> writes them again after a change here.
/// </summary>
internal static class StarterTemplates
{
	/// <summary>The width of a template's picture, in pixels.</summary>
	private const int PictureWidth = 300;

	/// <summary>The colour of the headings and the lines.</summary>
	private static readonly Color Accent = Color.FromRgb(0x1F, 0x4E, 0x79);

	/// <summary>How the sample data is written: indented, with a property for each of the model's.</summary>
	private static readonly SampleDataJson SampleJson = new SampleDataJson(new JsonSerializerOptions { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });

	/// <summary>Gets the invoice the sample data is.</summary>
	public static Invoice SampleInvoice { get; } = new Invoice(
		"INV-2041",
		new DateTime(2026, 12, 10),
		new DateTime(2027, 1, 9),
		new Company("Corner Shop", "12 Market Place", "York", "YO1 8AA", "United Kingdom", "accounts@example.com", "GB 123 4567 89", "Sort code 00-00-00, account 12345678"),
		new Address("Ann Example", "1 High Street", "Leeds", "LS1 4AP", "United Kingdom"),
		[
			new InvoiceLine("Widget", 20, 4.50m),
			new InvoiceLine("Gadget, boxed", 3, 12.00m),
			new InvoiceLine("Sprocket, large", 150, 0.85m),
			new InvoiceLine("Fitting, per hour", 2, 45.00m),
		],
		0.20m,
		"Please pay within 30 days, quoting the invoice's number.");

	/// <summary>Gets the parcel the sample data is.</summary>
	public static Shipment SampleShipment { get; } = new Shipment(
		"1Z999AA10123456784",
		"SO-4711",
		"48",
		new Address("Corner Shop", "12 Market Place", "York", "YO1 8AA", "United Kingdom"),
		new Address("Ann Example", "1 High Street", "Leeds", "LS1 4AP", "United Kingdom"),
		1.4m);

	/// <summary>
	/// Makes the invoice's template.
	/// </summary>
	/// <param name="logo">The seller's logo.</param>
	/// <returns>The template.</returns>
	public static DocumentTemplate Invoice(DocumentImage logo)
	{
		PageSettings page = PageSettings.For(MediaSize.A4).WithMargins(Length.FromMillimeters(20));

		return DocumentTemplate.Create(InvoiceModels.Default.Invoice, page, document => StarterTemplates.DescribeInvoice(document, logo)).WithCulture(CultureInfo.GetCultureInfo("en-GB"));
	}

	/// <summary>
	/// Makes the packing slip's template, the one from "Document templates".
	/// </summary>
	/// <returns>The template.</returns>
	public static DocumentTemplate PackingSlip()
	{
		return DocumentTemplate.Create(OrderModels.Default.Order, PageSettings.For(MediaSize.A4), DocumentTemplates.DescribePackingSlip).WithCulture(CultureInfo.GetCultureInfo("en-GB"));
	}

	/// <summary>
	/// Makes the shipping label's template, 102 by 152 mm.
	/// </summary>
	/// <returns>The template.</returns>
	public static DocumentTemplate ShippingLabel()
	{
		PageSettings page = PageSettings.For(MediaSize.Custom(102, 152)).WithMargins(Length.FromMillimeters(4));

		return DocumentTemplate.Create(ShipmentModels.Default.Shipment, page, StarterTemplates.DescribeShippingLabel).WithCulture(CultureInfo.GetCultureInfo("en-GB"));
	}

	/// <summary>
	/// Writes every template, with its model's description, sample data and picture.
	/// </summary>
	/// <param name="folder">The folder, which has the logo.</param>
	/// <returns>A task that completes when they're written.</returns>
	public static async Task SaveAllAsync(string folder)
	{
		using ServiceProvider services = PreviewingAPrint.BuildServiceProvider();
		PrintPreview preview = services.GetRequiredService<PrintPreview>();

		await StarterTemplates.SaveAsync(preview, folder, "invoice", StarterTemplates.Invoice(DocumentImage.FromFile(Path.Combine(folder, "logo.png"))), nameof(InvoiceModels), InvoiceModels.Default.Invoice, StarterTemplates.SampleInvoice);
		await StarterTemplates.SaveAsync(preview, folder, "packing-slip", StarterTemplates.PackingSlip(), nameof(OrderModels), OrderModels.Default.Order, MakingDocuments.SampleOrder);
		await StarterTemplates.SaveAsync(preview, folder, "shipping-label", StarterTemplates.ShippingLabel(), nameof(ShipmentModels), ShipmentModels.Default.Shipment, StarterTemplates.SampleShipment);
	}

	/// <summary>
	/// Writes sample data as JSON.
	/// </summary>
	/// <typeparam name="TModel">The model.</typeparam>
	/// <param name="sample">The data.</param>
	/// <returns>The JSON.</returns>
	public static string ToJson<TModel>(TModel sample)
	{
		JsonTypeInfo<TModel> type = StarterTemplates.SampleJson.GetTypeInfo(typeof(TModel)) as JsonTypeInfo<TModel>
			?? throw new NotSupportedException($"{typeof(TModel).Name} isn't in {nameof(SampleDataJson)}.");

		return JsonSerializer.Serialize(sample, type) + Environment.NewLine;
	}

	/// <summary>
	/// Gets where the build wrote a model context's description.
	/// </summary>
	/// <param name="context">The context's name.</param>
	/// <returns>The <c>.lpdm</c> file's path.</returns>
	public static string DescriptionPath(string context)
	{
		return Path.Combine(AppContext.BaseDirectory, $"{nameof(LatiprimereExamples)}.{context}{DocumentModelDescription.FileExtension}");
	}

	/// <summary>
	/// Writes a template, its model's description, its sample data and a picture of its first page, filled.
	/// </summary>
	/// <typeparam name="TModel">The model.</typeparam>
	/// <param name="preview">Draws the picture.</param>
	/// <param name="folder">Where they go.</param>
	/// <param name="name">The files' name.</param>
	/// <param name="template">The template.</param>
	/// <param name="context">The model's context.</param>
	/// <param name="model">The model's type.</param>
	/// <param name="sample">The sample data.</param>
	/// <returns>A task that completes when they're written.</returns>
	private static async Task SaveAsync<TModel>(PrintPreview preview, string folder, string name, DocumentTemplate template, string context, DocumentModelType<TModel> model, TModel sample)
	{
		string path = Path.Combine(folder, name);

		using (FileStream file = File.Create(path + DocumentTemplate.FileExtension))
		{
			template.Save(file);
		}

		await File.WriteAllTextAsync(path + ".json", StarterTemplates.ToJson(sample));
		File.Copy(StarterTemplates.DescriptionPath(context), path + DocumentModelDescription.FileExtension, overwrite: true);

		using MemoryStream pdf = new MemoryStream(template.Build(DocumentModel.From(sample, model)).ToPdf());
		using PreviewDocument document = await preview.OpenAsync(PrintContent.FromPdf(pdf), new PrintOptions { MediaSize = template.Page.Size }, null, CancellationToken.None);
		await File.WriteAllBytesAsync(path + ".png", document.RenderPage(0, StarterTemplates.PictureWidth).ToPng());

		Console.WriteLine($"Saved {path}");
	}

	/// <summary>
	/// Describes the invoice: a logo and the invoice's number at the top of every page, who it's from and for side by
	/// side, its lines, its totals, and how to pay.
	/// </summary>
	/// <param name="document">The document's builder.</param>
	/// <param name="logo">The seller's logo.</param>
	private static void DescribeInvoice(DocumentBuilder document, DocumentImage logo)
	{
		TextStyle bold = TextStyle.Default.Bold();
		TextStyle heading = bold.WithColor(StarterTemplates.Accent);

		document.Information(title: "Invoice", author: "Corner Shop");
		document.DefaultTextStyle(TextStyle.Default.WithSize(10));

		document.Header(header =>
		{
			header.StackHorizontally(row =>
			{
				row.Item(Length.FromMillimeters(18)).Image(logo);
				row.RelativeItem(1).AlignMiddle().Text(Placeholder.For("Seller.Name"), TextStyle.Default.WithSize(18).Bold());
				row.RelativeItem(1).AlignMiddle().StackVertically(title =>
				{
					title.Text("Invoice", heading.WithSize(20), TextAlignment.Right);
					title.Text(Placeholder.For("Number"), alignment: TextAlignment.Right);
				});
			}, spacing: Length.FromMillimeters(4));
			header.Spacing(Length.FromMillimeters(8));
		});

		document.Content(content =>
		{
			content.StackHorizontally(row =>
			{
				row.RelativeItem(1).StackVertically(from =>
				{
					from.Text("From", heading);
					from.Text(Placeholder.For("Seller.Name"));
					from.Text(Placeholder.For("Seller.Street"));
					from.Text(text => text.Value(Placeholder.For("Seller.City")).Span(" ").Value(Placeholder.For("Seller.Postcode")));
					from.Text(Placeholder.For("Seller.Email"));
					from.Text(text => text.Span("VAT number ").Value(Placeholder.For("Seller.VatNumber")));
				});
				row.RelativeItem(1).StackVertically(to =>
				{
					to.Text("Bill to", heading);
					to.Text(Placeholder.For("Customer.Name"));
					to.Text(Placeholder.For("Customer.Street"));
					to.Text(text => text.Value(Placeholder.For("Customer.City")).Span(" ").Value(Placeholder.For("Customer.Postcode")));
					to.Text(Placeholder.For("Customer.Country"));
				});
				row.RelativeItem(1).StackVertically(dates =>
				{
					dates.Text("Date", heading, TextAlignment.Right);
					dates.Text(Placeholder.For("Date", "d MMMM yyyy"), alignment: TextAlignment.Right);
					dates.Spacing(Length.FromMillimeters(3));
					dates.Text("Pay by", heading, TextAlignment.Right);
					dates.Text(Placeholder.For("DueDate", "d MMMM yyyy"), alignment: TextAlignment.Right);
				});
			}, spacing: Length.FromMillimeters(6));
			content.Spacing(Length.FromMillimeters(10));

			content.Table(table =>
			{
				Length amounts = Length.FromMillimeters(28);
				table.Columns(columns => columns.Relative().Fixed(Length.FromMillimeters(20), HorizontalAlignment.Right).Fixed(amounts, HorizontalAlignment.Right).Fixed(amounts, HorizontalAlignment.Right));
				table.CellPadding(Length.FromMillimeters(1.5));
				table.HeaderStyle(bold.WithSize(10).WithColor(Color.White));
				table.HeaderBackground(StarterTemplates.Accent);
				table.Lines(new TableLines { Outer = true, BetweenRows = true, Color = Color.FromGray(190) });
				table.Header("Description", "Quantity", "Unit price", "Amount");
				table.RowsFor("Lines", row => row.Cells(Placeholder.For("Description"), Placeholder.For("Quantity"), Placeholder.For("UnitPrice", "C"), Placeholder.For("Amount", "C")));
			});
			content.Spacing(Length.FromMillimeters(6));

			content.KeepTogether().StackHorizontally(row =>
			{
				row.RelativeItem(1).StackVertically(payment =>
				{
					payment.Text("Payment", heading);
					payment.Text(Placeholder.For("PaymentTerms"));
					payment.Text(Placeholder.For("Seller.BankAccount"));
				});
				row.Item(Length.FromMillimeters(76)).Table(totals =>
				{
					totals.Columns(columns => columns.Relative(1, HorizontalAlignment.Right).Fixed(Length.FromMillimeters(28), HorizontalAlignment.Right));
					totals.CellPadding(Length.FromMillimeters(1.5));
					totals.Lines(new TableLines { BetweenRows = true, Color = Color.FromGray(190) });
					totals.Row(row =>
					{
						row.Cell().Text("Subtotal");
						row.Cell().Text(Placeholder.For("Subtotal", "C"));
					});
					totals.Row(row =>
					{
						row.Cell().Text(text => text.Span("VAT at ").Value(Placeholder.For("VatRate", "P0")));
						row.Cell().Text(Placeholder.For("Vat", "C"));
					});
					totals.Row(row =>
					{
						row.Cell().Text("Total", bold.WithSize(12));
						row.Cell().Text(Placeholder.For("Total", "C"), bold.WithSize(12));
					});
				});
			}, spacing: Length.FromMillimeters(6));
		});

		document.Footer(footer => footer.PageNumber("Page {0} of {1}", TextStyle.Default.WithSize(8), TextAlignment.Right));
	}

	/// <summary>
	/// Describes the shipping label: who sends it and the service, who it's for in large letters, and its tracking
	/// number as a barcode.
	/// </summary>
	/// <param name="document">The document's builder.</param>
	private static void DescribeShippingLabel(DocumentBuilder document)
	{
		document.Information(title: "Shipping label", author: "Corner Shop");

		document.Content(content =>
		{
			content.StackHorizontally(row =>
			{
				row.RelativeItem(1).StackVertically(from =>
				{
					TextStyle small = TextStyle.Default.WithSize(8);
					from.Text("From", TextStyle.Default.WithSize(7));
					from.Text(Placeholder.For("ShipFrom.Name"), small);
					from.Text(Placeholder.For("ShipFrom.Street"), small);
					from.Text(text => text.Value(Placeholder.For("ShipFrom.City"), small).Span(" ", small).Value(Placeholder.For("ShipFrom.Postcode"), small));
				});
				row.AutoItem().Background(Color.Black).Padding(Length.FromMillimeters(2)).Text(Placeholder.For("Service"), TextStyle.Default.WithSize(28).Bold().WithColor(Color.White));
			}, spacing: Length.FromMillimeters(3));
			content.Spacing(Length.FromMillimeters(3));
			content.HorizontalLine(Length.FromPoints(2));
			content.Spacing(Length.FromMillimeters(3));

			content.Text("To", TextStyle.Default.WithSize(8));
			content.Text(Placeholder.For("ShipTo.Name"), TextStyle.Default.WithSize(16).Bold());
			content.Text(Placeholder.For("ShipTo.Street"), TextStyle.Default.WithSize(14));
			content.Text(Placeholder.For("ShipTo.City"), TextStyle.Default.WithSize(14));
			content.Text(Placeholder.For("ShipTo.Postcode"), TextStyle.Default.WithSize(20).Bold());
			content.Text(Placeholder.For("ShipTo.Country"), TextStyle.Default.WithSize(12));
			content.Spacing(Length.FromMillimeters(3));
			content.HorizontalLine(Length.FromPoints(2));
			content.Spacing(Length.FromMillimeters(6));

			content.AlignCenter().Barcode(BarcodeKind.Code128, Placeholder.For("TrackingNumber"), Length.FromMillimeters(24));
			content.Spacing(Length.FromMillimeters(6));

			content.StackHorizontally(row =>
			{
				row.RelativeItem(1).Text(text => text.Span("Order ").Value(Placeholder.For("OrderNumber")));
				row.RelativeItem(1).Text(text => text.Value(Placeholder.For("Weight", "0.0")).Span(" kg").Align(TextAlignment.Right));
			});
		});
	}
}
