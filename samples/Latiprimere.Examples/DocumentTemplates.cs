using System;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using Latiprimere;
using Latiprimere.Documents;
using Latiprimere.Documents.Elements;
using Latiprimere.Documents.Templates;

namespace LatiprimereExamples;

/// <summary>
/// The examples from "Document templates": the packing slip from "Making documents" saved as an <c>.lpdt</c> template,
/// filled from an <see cref="Order"/>, filled from JSON, and loaded from a file someone else sent.
/// </summary>
internal static class DocumentTemplates
{
	/// <summary>
	/// Saves the packing slip as a template for orders.
	/// </summary>
	/// <param name="path">The <c>.lpdt</c> file to write.</param>
	public static void SavePackingSlipTemplate(string path)
	{
		DocumentTemplate<Order> template = DocumentTemplate.Create(OrderModels.Default.Order, PageSettings.For(MediaSize.A4), DocumentTemplates.DescribePackingSlip);

		using FileStream file = File.Create(path);
		template.Save(file);

		Console.WriteLine($"Saved the template with the placeholders {string.Join(", ", template.Paths)}");
	}

	/// <summary>
	/// Describes the packing slip with placeholders where "Making documents" puts an order's values.
	/// </summary>
	/// <param name="document">The document's builder.</param>
	public static void DescribePackingSlip(DocumentBuilder document)
	{
		document.Information(title: "Packing slip", author: "Corner Shop");
		document.DefaultTextStyle(TextStyle.Default.WithSize(10));

		document.Header(header =>
		{
			header.StackHorizontally(row =>
			{
				row.RelativeItem(1).AlignMiddle().Text("Corner Shop", TextStyle.Default.WithSize(18).Bold());
				row.Item(Length.FromMillimeters(60)).Barcode(BarcodeKind.Code128, Placeholder.For("Number"), Length.FromMillimeters(12));
			});
			header.Spacing(Length.FromMillimeters(2));
			header.HorizontalLine();
		});

		document.Content(content =>
		{
			content.Spacing(Length.FromMillimeters(6));
			content.Text(text => text.Span("Packing slip ", TextStyle.Default.WithSize(14).Bold()).Value(Placeholder.For("Number"), TextStyle.Default.WithSize(14)));
			content.Text(text => text.Span("Ordered ").Value(Placeholder.For("Date", "d MMMM yyyy")));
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
	}

	/// <summary>
	/// Loads the template and prints a packing slip for an order from it.
	/// </summary>
	/// <param name="printer">The printer.</param>
	/// <param name="path">The <c>.lpdt</c> file.</param>
	/// <param name="order">The order.</param>
	/// <returns>A task that completes when the slip has been sent.</returns>
	public static async Task PrintFromTemplateAsync(IPrinter printer, string path, Order order)
	{
		using FileStream file = File.OpenRead(path);
		DocumentTemplate<Order> template = DocumentTemplate.Load(file, OrderModels.Default.Order);

		Document slip = template.Build(order);
		IPrintJob job = await printer.SubmitAsync(slip.ToPrintContent(), new PrintOptions { MediaSize = slip.Page.Size });

		Console.WriteLine($"Sent the packing slip for {order.Number} as job {job.Id}");
	}

	/// <summary>
	/// Fills the template from an order and saves the slip as PDF.
	/// </summary>
	/// <param name="path">The <c>.lpdt</c> file.</param>
	/// <param name="order">The order.</param>
	/// <param name="pdfPath">The PDF to write.</param>
	public static void SaveFromTemplate(string path, Order order, string pdfPath)
	{
		using FileStream file = File.OpenRead(path);
		DocumentTemplate<Order> template = DocumentTemplate.Load(file, OrderModels.Default.Order);

		using FileStream pdf = File.Create(pdfPath);
		template.Build(order).WritePdf(pdf);
	}

	/// <summary>
	/// Fills the template from a JSON file, with no type for its data, and saves the slip as PDF.
	/// </summary>
	/// <param name="path">The <c>.lpdt</c> file.</param>
	/// <param name="jsonPath">The order, as JSON.</param>
	/// <param name="pdfPath">The PDF to write.</param>
	public static void SaveFromJson(string path, string jsonPath, string pdfPath)
	{
		using FileStream file = File.OpenRead(path);
		DocumentTemplate template = DocumentTemplate.Load(file);

		using JsonDocument data = JsonDocument.Parse(File.ReadAllText(jsonPath));
		Document slip = template.Build(DocumentModel.FromJson(data.RootElement));

		using FileStream pdf = File.Create(pdfPath);
		slip.WritePdf(pdf);

		Console.WriteLine($"Filled {path} from {jsonPath}: {slip.CountPages()} page(s) in {pdfPath}");
	}

	/// <summary>
	/// Loads a template someone uploaded, within limits tighter than the defaults, and says what is wrong with it
	/// rather than throwing.
	/// </summary>
	/// <param name="upload">The uploaded file.</param>
	/// <returns>The template, or <see langword="null"/> if it can't be used.</returns>
	public static DocumentTemplate<Order>? LoadUpload(Stream upload)
	{
		DocumentTemplateLimits limits = DocumentTemplateLimits.Default with { MaxSize = 4 * 1024 * 1024, MaxEntries = 50 };

		try
		{
			return DocumentTemplate.Load(upload, OrderModels.Default.Order, limits);
		}
		catch (DocumentTemplateException exception)
		{
			foreach (DocumentTemplateProblem problem in exception.Problems)
			{
				Console.WriteLine($"{problem.Location}: {problem.Message}");
			}

			return null;
		}
	}
}
