using System.Text.Json;
using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Models;
using Latiprimere.Documents.Designer.Tests.Builders;
using Latiprimere.Documents.Elements;
using Xunit;

namespace Latiprimere.Documents.Designer.Tests.Models;

/// <summary>
/// A table made from a model's list (ADR 0081, VD-8 step 4): its headings, columns, formats and repeated row.
/// </summary>
public sealed class TableFromListTests
{
	/// <summary>An invoice of lines, each with values of every kind and a product.</summary>
	private const string Invoice = """
		{"formatVersion":1,"context":"Shop.ShopModels","models":["Invoice"],"types":[
		{"name":"Invoice","properties":[{"name":"Lines","kind":"collection","type":"Line"}]},
		{"name":"Line","properties":[
			{"name":"Description","kind":"value","value":"text"},
			{"name":"UnitPrice","kind":"value","value":"number"},
			{"name":"VATRate","kind":"value","value":"number"},
			{"name":"Quantity","kind":"value","value":"number"},
			{"name":"DueDate","kind":"value","value":"date"},
			{"name":"Product","kind":"object","type":"Product"},
			{"name":"Parts","kind":"collection","type":"Product"}]},
		{"name":"Product","properties":[{"name":"Code","kind":"value","value":"text"}]}]}
		""";

	[Fact]
	public void GivenAListWhenItsValuesAreOfferedThenItsOwnComeFirstWithReadableHeadings()
	{
		// Arrange
		ModelField lines = ModelSamples.Field(ModelSamples.Read(TableFromListTests.Invoice), "Lines");

		// Act
		IReadOnlyList<(ModelField Field, bool IsOwn)> values = TableFromList.Values(lines);

		// Assert
		Assert.Equal(["Description", "Unit price", "VAT rate", "Quantity", "Due date", "Product code"], values.Select(value => TableFromList.Heading(lines, value.Field)));
		Assert.Equal([true, true, true, true, true, false], values.Select(value => value.IsOwn));
	}

	[Fact]
	public void GivenAListWhenATableIsMadeThenItsRowRepeatsWithNumbersAtTheRightAndFormats()
	{
		// Arrange
		using JsonDocument sample = JsonDocument.Parse("""{"Lines":[{"Description":"Tea","UnitPrice":2.5,"VATRate":9,"Quantity":3,"DueDate":"2026-12-22","Product":{"Code":"T1"},"Parts":[]}]}""");
		DesignModel model = ModelSamples.Read(TableFromListTests.Invoice).WithSample(sample.RootElement, "sample.json");
		ModelField lines = ModelSamples.Field(model, "Lines");
		DesignDocument document = SampleDocuments.Containers();
		ElementPath content = ElementPath.Root(DesignPart.Content);

		// Act
		EditResult result = TableFromList.Make(document, content, model, lines, TableFromList.Values(lines).Select(value => value.Field).ToList());

		// Assert: last in the content, chosen
		Assert.Equal(OutlineTarget.Element(content.Child(4)), result.Selection);
		TableElement table = (TableElement)result.Document.Get(content.Child(4));
		TableRow body = Assert.Single(table.Rows);
		Assert.Equal("Lines", body.Repeat);
		Assert.Equal(
			["{{Description}}", "{{UnitPrice:N2}}", "{{VATRate:N0}}", "{{Quantity:N0}}", "{{DueDate:d}}", "{{Product.Code}}"],
			body.Cells.Select(cell => ((PlaceholderRun)((TextElement)cell.Content).Runs[0]).Placeholder.ToString()));
		HorizontalAlignment? right = HorizontalAlignment.Right;
		Assert.Equal([null, right, right, right, null, null], table.Columns.Select(column => column.Alignment));
		Assert.True(table.HeaderStyle?.IsBold);
		result.Document.Validate(DesignPart.Content);
	}

	[Fact]
	public void GivenAListInsideAnotherWhenATableIsMadeOutsideItThenItSaysWhy()
	{
		// Arrange
		DesignModel model = ModelSamples.Read(TableFromListTests.Invoice);
		ModelField parts = ModelSamples.Field(model, "Lines.Parts");
		DesignDocument document = SampleDocuments.Containers();
		List<ModelField> values = TableFromList.Values(parts).Select(value => value.Field).ToList();

		// Act and assert
		Assert.Throws<InvalidOperationException>(() => TableFromList.Make(document, ElementPath.Root(DesignPart.Content), model, parts, values));
		Assert.Throws<InvalidOperationException>(() => TableFromList.Make(document, ElementPath.Root(DesignPart.Content), model, ModelSamples.Field(model, "Lines"), []));
	}
}
