using System.Globalization;
using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Elements;
using Latiprimere.Documents.Templates;

namespace Latiprimere.Documents.Designer.Tests.Builders;

/// <summary>
/// Documents for the designer's tests: one with each kind of container, and the packing slip the documents' tests
/// keep as a file of the format's version 1.
/// </summary>
internal static class SampleDocuments
{
	/// <summary>The packing slip's file, beside the tests.</summary>
	public static readonly string PackingSlipPath = Path.Combine(AppContext.BaseDirectory, "Files", "packing-slip-v1.lpdt");

	/// <summary>
	/// Loads the packing slip.
	/// </summary>
	/// <returns>The template.</returns>
	public static DocumentTemplate PackingSlip()
	{
		using FileStream stream = File.OpenRead(SampleDocuments.PackingSlipPath);

		return DocumentTemplate.Load(stream);
	}

	/// <summary>
	/// Makes a document with each kind of container, in this shape:
	/// <code>
	/// Content: Column
	///   0 Text "Hello {{Name}}"
	///   1 Row
	///     0 Text "Left"
	///     1 Padding
	///       0 Barcode Code 128 "123"
	///   2 Absolute
	///     0 Box (at 5 mm, 10 mm)
	///   3 Table, 2 columns: one header row of 2 cells, one body row of 2 cells repeated for Lines
	///     0 Text "Item", 1 Text "Qty", 2 Text "{{Description}}", 3 Text "{{Quantity}}"
	/// Header: Text "Header"
	/// </code>
	/// </summary>
	/// <returns>The document.</returns>
	public static DesignDocument Containers()
	{
		TableElement table = new TableElement
		{
			Columns = [TableColumn.Relative(3), TableColumn.Relative(1)],
			Header = [new TableRow { Cells = [SampleDocuments.Cell(SampleDocuments.Text("Item")), SampleDocuments.Cell(SampleDocuments.Text("Qty"))] }],
			Rows =
			[
				new TableRow
				{
					Repeat = "Lines",
					Cells = [SampleDocuments.Cell(SampleDocuments.Placeholder("Description")), SampleDocuments.Cell(SampleDocuments.Placeholder("Quantity"))],
				},
			],
		};

		return new DesignDocument
		{
			Page = PageSettings.For(MediaSize.A4),
			Header = SampleDocuments.Text("Header"),
			Content = PanelElement.Stacked(
			[
				new TextElement { Runs = [new PlainTextRun { Text = "Hello " }, new PlaceholderRun { Placeholder = Documents.Placeholder.For("Name", null, "friend") }] },
				new PanelElement
				{
					Mode = PanelMode.StackHorizontally,
					Items =
					[
						new PanelItem { Content = SampleDocuments.Text("Left") },
						new PanelItem { Width = ItemWidth.Fixed(Length.FromMillimeters(40)), Content = new PaddingElement { Content = new BarcodeElement { Kind = BarcodeKind.Code128, Data = "123" } } },
					],
				},
				new PanelElement
				{
					Mode = PanelMode.Absolute,
					Items = [new PanelItem { X = Length.FromMillimeters(5), Y = Length.FromMillimeters(10), Width = ItemWidth.Fixed(Length.FromMillimeters(20)), Height = Length.FromMillimeters(10), Content = new BoxElement { Stroke = Color.Black } }],
				},
				table,
			]),
			ModelName = "Order",
			Culture = CultureInfo.GetCultureInfo("nl-NL"),
		};
	}

	/// <summary>
	/// Makes plain text.
	/// </summary>
	/// <param name="text">The text.</param>
	/// <returns>The element.</returns>
	public static TextElement Text(string text)
	{
		return new TextElement { Runs = [new PlainTextRun { Text = text }] };
	}

	/// <summary>
	/// Makes text of one placeholder.
	/// </summary>
	/// <param name="path">The placeholder's path.</param>
	/// <returns>The element.</returns>
	private static TextElement Placeholder(string path)
	{
		return new TextElement { Runs = [new PlaceholderRun { Placeholder = Documents.Placeholder.For(path) }] };
	}

	/// <summary>
	/// Makes a table's cell.
	/// </summary>
	/// <param name="content">What it holds.</param>
	/// <returns>The cell.</returns>
	private static TableCell Cell(DocumentElement content)
	{
		return new TableCell { Content = content };
	}
}
