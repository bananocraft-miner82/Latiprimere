using Latiprimere.Documents.Elements;
using Latiprimere.Documents.Templates;
using Xunit;

namespace Latiprimere.Documents.Tests.Templates;

/// <summary>
/// Templates saved in each format version, kept in the tests and loaded by every later release (ADR 0079, T5 and
/// T9). <c>Files/packing-slip-v1.lpdt</c> was saved in format version 1, by the release that introduced it, and
/// rewritten once, its columns as panels, when the format changed while the package was a preview no one used (ADR
/// 0078's amendment of 2026-12-20); it isn't to be saved again. It is also one of the project's
/// <c>AdditionalFiles</c>, so the build checks it against <see cref="TestOrderModels"/>.
/// </summary>
public sealed class FormatVersionTests
{
	private static readonly PageSettings Page = PageSettings.For(MediaSize.A6).WithMargins(Length.FromMillimeters(8));

	[Fact]
	public void GivenAFileSavedInFormatVersion1WhenLoadedAndFilledThenItBuildsTheDocumentItDescribes()
	{
		// Arrange
		using FileStream file = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "Templates", "Files", "packing-slip-v1.lpdt"));
		Document expected = Document.Create(FormatVersionTests.Page, document =>
		{
			document.Information(title: "Packing slip");
			document.Content(content =>
			{
				content.Width(Length.FromMillimeters(15)).Image(DocumentImage.FromBytes(TestModels.Logo));
				content.Text(text => text.Span("Order ").Span("SO-4711", TextStyle.Default.Bold()));
				content.Text("2026-12-10");
				content.Barcode(BarcodeKind.Code128, "SO-4711", Length.FromMillimeters(10));
				content.Table(table =>
				{
					table.Columns(columns => columns.Relative(3).Relative());
					table.Header("Product", "Quantity");
					table.Row("Widget", "2");
					table.Row("Gadget", "1");
				});
				content.Text("Leave at the door", TextStyle.Default.Italic());
				content.Text("Unpaid");
			});
			document.Footer(footer => footer.AlignRight().PageNumber("Page {0} of {1}"));
		});

		// Act
		DocumentTemplate<TestOrder> template = DocumentTemplate.Load(file, TestModels.Order);

		// Assert
		Assert.Equal(1, DocumentTemplate.FormatVersion);
		Assert.Equal("TestOrder", template.ModelName);
		Assert.Equal(expected.ToPdf(), template.Build(TestModels.MakeOrder()).ToPdf());
	}

	/// <summary>
	/// Describes the packing slip the file holds, as it was described when the file was saved.
	/// </summary>
	/// <param name="document">The document's builder.</param>
	internal static void DescribeSlip(DocumentBuilder document)
	{
		document.Information(title: "Packing slip");
		document.Content(content =>
		{
			content.Width(Length.FromMillimeters(15)).Image(Placeholder.For("Logo"));
			content.Text(text => text.Span("Order ").Value(Placeholder.For("Number"), TextStyle.Default.Bold()));
			content.Text(Placeholder.For("Date", "yyyy-MM-dd"));
			content.Barcode(BarcodeKind.Code128, Placeholder.For("Number"), Length.FromMillimeters(10));
			content.Table(table =>
			{
				table.Columns(columns => columns.Relative(3).Relative());
				table.Header("Product", "Quantity");
				table.RowsFor("Lines", row => row.Cells(Placeholder.For("Product"), Placeholder.For("Quantity")));
			});
			content.When("Note").Text(Placeholder.For("Note"), TextStyle.Default.Italic());
			content.Unless("IsPaid").Text("Unpaid");
		});
		document.Footer(footer => footer.AlignRight().PageNumber("Page {0} of {1}"));
	}
}
