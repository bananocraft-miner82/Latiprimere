using System.Text.Json;
using Latiprimere.Documents.Designer.Canvas;
using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Models;
using Latiprimere.Documents.Designer.Tests.Builders;
using Latiprimere.Documents.Elements;
using Latiprimere.Documents.Templates;
using Xunit;

namespace Latiprimere.Documents.Designer.Tests.Models;

/// <summary>
/// The model a template is designed for (ADR 0081, D9 and D10): guessed from its placeholders or sample data, its
/// properties put into elements with the paths the filler reads, the paths not in it, values made up for it, and the
/// template filled with them.
/// </summary>
public sealed class ModelUseTests
{
	/// <summary>The content's column.</summary>
	private static readonly ElementPath Content = ElementPath.Root(DesignPart.Content);

	/// <summary>The table, the column's fourth element.</summary>
	private static readonly ElementPath Table = ModelUseTests.Content.Child(3);

	[Fact]
	public void GivenATemplateWhenItsModelIsGuessedThenItHasThePropertiesItsPlaceholdersAndRepeatsRead()
	{
		// Act
		DesignModel model = ModelInference.FromTemplate(SampleDocuments.Containers());

		// Assert
		Assert.Equal(ModelSource.Template, model.Source);
		Assert.False(model.NamesModel);
		Assert.Equal("Order", model.Root.Name);
		Assert.Equal(["Name", "Lines"], model.Root.Properties.Select(property => property.Name));
		DocumentModelProperty lines = model.Root.Find("Lines")!;
		Assert.Equal(DocumentModelPropertyKind.Collection, lines.Kind);
		Assert.Equal(["Description", "Quantity"], lines.Type!.Properties.Select(property => property.Name));
	}

	[Fact]
	public void GivenSampleDataWhenItsModelIsGuessedThenItHasTheDataShapeWithSorts()
	{
		// Arrange
		using JsonDocument json = JsonDocument.Parse("""{"Name":"Ann","Paid":true,"Total":12.5,"Due":"2026-12-24","Lines":[{"Description":"Tea","Quantity":2}]}""");

		// Act
		DesignModel model = ModelInference.FromSample(json.RootElement.Clone(), "order.json", SampleDocuments.Containers());

		// Assert
		Assert.Equal(ModelSource.Sample, model.Source);
		Assert.Equal("order.json", model.SampleName);
		Assert.Equal(ModelValueSort.Boolean, ModelValueSorts.Of(model.Root.Find("Paid")!.ValueType));
		Assert.Equal(ModelValueSort.Number, ModelValueSorts.Of(model.Root.Find("Total")!.ValueType));
		Assert.Equal(ModelValueSort.Date, ModelValueSorts.Of(model.Root.Find("Due")!.ValueType));
		Assert.Equal(["Description", "Quantity"], model.Root.Find("Lines")!.Type!.Properties.Select(property => property.Name));
		Assert.Equal("Ann", model.Data.GetProperty("Name").GetString());
	}

	[Fact]
	public void GivenAModelWhenValuesAreMadeUpThenEachSortHasOneAndCollectionsHaveThreeItems()
	{
		// Arrange
		DesignModel model = ModelSamples.Read(ModelSamples.Order);

		// Act
		JsonElement data = model.Data;

		// Assert
		Assert.Equal("Number", data.GetProperty("Number").GetString());
		Assert.Equal(JsonValueKind.String, data.GetProperty("Date").ValueKind);
		Assert.True(DateTime.TryParse(data.GetProperty("Date").GetString(), System.Globalization.CultureInfo.InvariantCulture, out _));
		Assert.False(string.IsNullOrEmpty(data.GetProperty("Logo").GetString()));
		Assert.Equal(JsonValueKind.Object, data.GetProperty("Customer").ValueKind);
		JsonElement[] lines = data.GetProperty("Lines").EnumerateArray().ToArray();
		Assert.Equal(3, lines.Length);
		Assert.Equal(JsonValueKind.Number, lines[1].GetProperty("Quantity").ValueKind);
		Assert.NotEqual(lines[0].GetProperty("Description").GetString(), lines[1].GetProperty("Description").GetString());
	}

	[Fact]
	public void GivenAValueUsedOnTextWhenPutThereThenAPlaceholderRunWithItsFormatIsAddedInTheLastRunsStyle()
	{
		// Arrange
		DesignDocument document = SampleDocuments.Containers();
		DesignModel model = ModelSamples.Read(ModelSamples.Order);

		// Act
		EditResult result = ModelUse.Use(document, OutlineTarget.Element(ModelUseTests.Content.Child(0)), model, ModelSamples.Field(model, "Date"), " d ");

		// Assert
		TextElement text = Assert.IsType<TextElement>(result.Document.Get(ModelUseTests.Content.Child(0)));
		PlaceholderRun run = Assert.IsType<PlaceholderRun>(text.Runs[^1]);
		Assert.Equal("Date", run.Placeholder.Path);
		Assert.Equal("d", run.Placeholder.Format);
		Assert.Equal(3, text.Runs.Count);
	}

	[Fact]
	public void GivenPropertiesUsedInARepeatedRowWhenPutThereThenTheirPathsAreTheItemsOrTheRoots()
	{
		// Arrange — the row's cells 2 and 3 repeat for Lines
		DesignDocument document = SampleDocuments.Containers();
		DesignModel model = ModelSamples.Read(ModelSamples.Order);
		OutlineTarget cell = OutlineTarget.Element(ModelUseTests.Table.Child(2));

		// Act
		EditResult item = ModelUse.Use(document, cell, model, ModelSamples.Field(model, "Lines.Quantity"), null);
		EditResult root = ModelUse.Use(document, cell, model, ModelSamples.Field(model, "Customer.Name"), null);

		// Assert
		Assert.Equal("Quantity", ModelUseTests.LastPath(item.Document, ModelUseTests.Table.Child(2)));
		Assert.Equal("$root.Customer.Name", ModelUseTests.LastPath(root.Document, ModelUseTests.Table.Child(2)));
	}

	[Fact]
	public void GivenAnItemsPropertyUsedOutsideItsRepeatWhenPutThereThenItIsRefused()
	{
		// Arrange
		DesignDocument document = SampleDocuments.Containers();
		DesignModel model = ModelSamples.Read(ModelSamples.Order);

		// Act & assert
		Assert.Throws<InvalidOperationException>(() => ModelUse.Use(document, OutlineTarget.Element(ModelUseTests.Content.Child(0)), model, ModelSamples.Field(model, "Lines.Quantity"), null));
		Assert.Throws<InvalidOperationException>(() => ModelUse.Use(document, OutlineTarget.Element(ModelUseTests.Content.Child(0)), model, ModelSamples.Field(model, "Customer"), null));
		Assert.Throws<InvalidOperationException>(() => ModelUse.Use(document, OutlineTarget.Element(ModelUseTests.Content.Child(0)), model, ModelSamples.Field(model, "Logo"), null));
	}

	[Fact]
	public void GivenANewTextWhenAValueIsPutInItThenItTakesTheTextsPlaceInTheFormatForItsKind()
	{
		// Arrange
		DesignModel model = ModelSamples.Read(ModelSamples.Order);
		DesignDocument document = SampleDocuments.Containers() with { Content = PanelElement.Stacked([NewElements.Make(NewElementKind.Text), SampleDocuments.Text("Dated ")]) };

		// Act
		EditResult made = ModelUse.Use(document, OutlineTarget.Element(ModelUseTests.Content.Child(0)), model, ModelSamples.Field(model, "Date"), null);
		EditResult typed = ModelUse.Use(document, OutlineTarget.Element(ModelUseTests.Content.Child(1)), model, ModelSamples.Field(model, "Date"), null);

		// Assert
		Assert.Equal("{{Date:d}}", TextRuns.Format(((TextElement)made.Document.Get(ModelUseTests.Content.Child(0))).Runs));
		Assert.Equal("Dated {{Date:d}}", TextRuns.Format(((TextElement)typed.Document.Get(ModelUseTests.Content.Child(1))).Runs));
	}

	[Fact]
	public void GivenACollectionUsedOnAColumnOrARowWhenPutThereThenItRepeatsThem()
	{
		// Arrange
		DesignDocument document = SampleDocuments.Containers();
		DesignModel model = ModelSamples.Read(ModelSamples.Order);
		ModelField lines = ModelSamples.Field(model, "Lines");

		// Act
		EditResult column = ModelUse.Use(document, OutlineTarget.Element(ModelUseTests.Content), model, lines, null);
		EditResult row = ModelUse.Use(document, OutlineTarget.TableRow(ModelUseTests.Table, TableSection.Header, 0), model, lines, null);

		// Assert
		Assert.Equal("Lines", Assert.IsType<PanelElement>(column.Document.Get(ModelUseTests.Content)).Repeat);
		Assert.Equal("Lines", Assert.IsType<TableElement>(row.Document.Get(ModelUseTests.Table)).Header[0].Repeat);
		Assert.Throws<InvalidOperationException>(() => ModelUse.Use(document, OutlineTarget.Element(ModelUseTests.Content.Child(0)), model, lines, null));
	}

	[Fact]
	public void GivenADescriptionWithoutATemplatesPathWhenCheckedThenTheElementUsingItIsNamed()
	{
		// Arrange — the description's Line has no "Quantity" here, and its Order has no "Name"
		DesignModel model = ModelSamples.Read(ModelSamples.Order.Replace("""{"name":"Quantity","kind":"value","value":"number"}""", """{"name":"Count","kind":"value"}""", StringComparison.Ordinal).Replace("""{"name":"Name","kind":"value","value":"text"},""", string.Empty, StringComparison.Ordinal));

		// Act
		IReadOnlyList<TemplateProblem> problems = TemplateProblems.Of(SampleDocuments.Containers(), model);

		// Assert
		Assert.Equal(2, problems.Count);
		Assert.Contains(problems, problem => problem.Target == OutlineTarget.Element(ModelUseTests.Content.Child(0)) && problem.Run == 1);
		Assert.Contains(problems, problem => problem.Target == OutlineTarget.Element(ModelUseTests.Table.Child(3)) && problem.Run == 0);
	}

	[Fact]
	public void GivenAModelWhenTheTemplateIsFilledThenItsRowsRepeatAndEachFilledElementKnowsItsDesignedOne()
	{
		// Arrange
		DesignDocument design = SampleDocuments.Containers();
		DesignModel model = ModelInference.FromTemplate(design);

		// Act
		(Document filled, IReadOnlyDictionary<DocumentElement, ElementPath> paths) = FilledView.Build(design, model);

		// Assert — three lines, each cell's text from the line it's filled from, mapped back to the one cell
		TableElement table = Assert.IsType<TableElement>(Assert.IsType<PanelElement>(filled.Content).Children()[3]);
		Assert.Equal(3, table.Rows.Count);
		Assert.Equal(3, paths.Values.Count(path => path.Equals(ModelUseTests.Table.Child(3))));
		Assert.Equal(ModelUseTests.Content.Child(0), paths[Assert.IsType<PanelElement>(filled.Content).Children()[0]]);
	}

	[Fact]
	public void GivenSampleDataWithoutAnImageTheTemplateShowsWhenFilledThenTheStandInPictureIsShown()
	{
		// Arrange — an image inserted into a template whose sample data has no picture for it
		DesignDocument containers = SampleDocuments.Containers();
		PanelElement content = Assert.IsType<PanelElement>(containers.Content);
		DesignDocument design = containers with
		{
			Content = content with { Items = [.. content.Items, new PanelItem { Content = new ImageElement { ImagePlaceholder = Placeholder.For("Image") } }] },
		};
		using JsonDocument json = JsonDocument.Parse("""{"Name":"Ann","Lines":[{"Description":"Tea","Quantity":2}]}""");
		DesignModel model = ModelInference.FromSample(json.RootElement.Clone(), "order.json", design);

		// Act
		(Document filled, _) = FilledView.Build(design, model);

		// Assert — the sample's values kept, and the image filled
		Assert.Equal("Ann", model.Data.GetProperty("Name").GetString());
		Assert.False(model.Data.GetProperty("Image").GetString() is null or "");
		ImageElement image = Assert.IsType<ImageElement>(Assert.IsType<PanelElement>(filled.Content).Children()[^1]);
		Assert.NotNull(image.Image);
	}

	[Fact]
	public void GivenSampleDataWithoutAnImageInARepeatedRowWhenFilledThenEachItemGetsTheStandInPicture()
	{
		// Arrange — a picture in each line, which the sample's lines don't have
		DesignDocument containers = SampleDocuments.Containers();
		PanelElement content = Assert.IsType<PanelElement>(containers.Content);
		TableElement table = Assert.IsType<TableElement>(content.Children()[3]);
		TableRow row = table.Rows[0] with { Cells = [.. table.Rows[0].Cells.Take(1), new TableCell { Content = new ImageElement { ImagePlaceholder = Placeholder.For("Photo") } }] };
		DesignDocument design = containers with { Content = content with { Items = [.. content.Items.Take(3), new PanelItem { Content = table with { Rows = [row] } }] } };
		using JsonDocument json = JsonDocument.Parse("""{"Name":"Ann","Lines":[{"Description":"Tea"},{"Description":"Cake"}]}""");
		DesignModel model = ModelInference.FromSample(json.RootElement.Clone(), "order.json", design);

		// Act
		(Document filled, _) = FilledView.Build(design, model);

		// Assert
		JsonElement[] lines = model.Data.GetProperty("Lines").EnumerateArray().ToArray();
		Assert.Equal(["Tea", "Cake"], lines.Select(line => line.GetProperty("Description").GetString()));
		Assert.All(lines, line => Assert.Equal(JsonValueKind.String, line.GetProperty("Photo").ValueKind));
		TableElement filledTable = Assert.IsType<TableElement>(Assert.IsType<PanelElement>(filled.Content).Children()[3]);
		Assert.Equal(2, filledTable.Rows.Count);
		Assert.All(filledTable.Rows, filledRow => Assert.NotNull(Assert.IsType<ImageElement>(filledRow.Cells[1].Content).Image));
	}

	private static string LastPath(DesignDocument document, ElementPath path)
	{
		return Assert.IsType<PlaceholderRun>(Assert.IsType<TextElement>(document.Get(path)).Runs[^1]).Placeholder.Path;
	}
}
