using System.Globalization;
using System.Text;
using Latiprimere.Documents.Designer.Canvas;
using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Models;
using Latiprimere.Documents.Designer.Tests.Builders;
using Latiprimere.Documents.Designer.Tests.Models;
using Latiprimere.Documents.Designer.ViewModels;
using Latiprimere.Documents.Elements;
using Latiprimere.Documents.Templates;
using Xunit;

namespace Latiprimere.Documents.Designer.Tests.ViewModels;

/// <summary>
/// The designer's model (ADR 0081, D9 and D10): the model panel's properties and where they came from, a model
/// description naming the document's model as an edit, sample data showing the pages filled, a property put where
/// it's used or dropped, and the paths not in the model listed and shown.
/// </summary>
public sealed class DesignerModelTests : IDisposable
{
	private readonly CultureInfo culture = CultureInfo.CurrentCulture;

	public DesignerModelTests()
	{
		CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
	}

	public void Dispose()
	{
		CultureInfo.CurrentCulture = this.culture;
	}

	[Fact]
	public void GivenADocumentWhenOpenedThenThePanelOffersTheModelItsPlaceholdersRead()
	{
		// Act
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(SampleDocuments.Containers(), TimeSpan.Zero);

		// Assert
		Assert.Equal(ModelSource.Template, designer.Model.Source);
		Assert.Equal(["Name", "Lines"], designer.ModelPanel.Fields.Select(field => field.Name));
		Assert.Equal(["Description", "Quantity"], designer.ModelPanel.Fields[1].Children.Select(field => field.Name));
		Assert.False(designer.ModelPanel.HasProblems);
		Assert.False(designer.IsFilled);
		Assert.Same(designer.Model, designer.Canvas.View.Model);
	}

	[Fact]
	public void GivenADescriptionWhenOpenedThenItsModelIsOfferedAndNamedAsAnEditThatCanBeUndone()
	{
		// Arrange — the document names Order, so the description's Order is chosen though Invoice comes too
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(SampleDocuments.Containers() with { ModelName = "Invoice" }, TimeSpan.Zero);

		// Act
		designer.OpenModelDescription(DesignerModelTests.Stream(ModelSamples.Order), "shop.lpdm");
		DocumentModelType invoice = designer.Model.Root;
		designer.ModelPanel.ChosenModelName = "Order";

		// Assert
		Assert.Equal("Invoice", invoice.Name);
		Assert.Equal("Order", designer.Document.ModelName);
		Assert.True(designer.ModelPanel.HasModelChoice);
		Assert.Equal(["Number", "Name", "Date", "Logo", "Customer", "Lines"], designer.ModelPanel.Fields.Select(field => field.Name));
		Assert.Equal("From shop.lpdm", designer.ModelPanel.Source);
		Assert.False(designer.ModelPanel.HasProblems);
		Assert.Equal("Order", designer.Document.ToTemplate().ModelName);

		designer.UndoCommand.Execute(null);
		Assert.Equal("Invoice", designer.Document.ModelName);
		Assert.Equal("Invoice", designer.Model.Root.Name);
	}

	[Fact]
	public void GivenAModelAndSampleDataWhenClearedThenTheTemplatesOwnPathsAreTheModelAndNothingIsEdited()
	{
		// Arrange
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(SampleDocuments.Containers() with { ModelName = "Order" }, TimeSpan.Zero);
		designer.OpenModelDescription(DesignerModelTests.Stream(ModelSamples.Order), "shop.lpdm");
		designer.OpenSampleData(DesignerModelTests.Stream("{}"), "order.json");
		bool wasFilled = designer.IsFilled;

		// Act
		designer.ClearModel();

		// Assert
		Assert.True(wasFilled);
		Assert.False(designer.IsFilled);
		Assert.Equal(ModelSource.Template, designer.Model.Source);
		Assert.Null(designer.Model.Sample);
		Assert.False(designer.IsModified);
	}

	[Fact]
	public void GivenADescriptionWithoutATemplatesPathsWhenOpenedThenThePanelListsThemAndChoosingOneChoosesItsElement()
	{
		// Arrange
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(SampleDocuments.Containers(), TimeSpan.Zero);
		string description = ModelSamples.Order.Replace("""{"name":"Name","kind":"value","value":"text"},""", string.Empty, StringComparison.Ordinal);

		// Act
		designer.OpenModelDescription(DesignerModelTests.Stream(description), "shop.lpdm");
		ModelProblemViewModel problem = Assert.Single(designer.ModelPanel.Problems);
		designer.ModelPanel.SelectedProblem = problem;

		// Assert
		Assert.Equal(OutlineTarget.Element(ElementPath.Root(DesignPart.Content).Child(0)), designer.SelectedNode?.Target);
		Assert.Contains("Name", problem.Text, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenSampleDataWhenOpenedThenThePagesAreShownFilledAndTheDataIsTheModel()
	{
		// Arrange
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(SampleDocuments.Containers(), TimeSpan.Zero);

		// Act
		designer.OpenSampleData(DesignerModelTests.Stream("""{"Name":"Ann","Lines":[{"Description":"Tea","Quantity":2}],"Note":"x"}"""), "order.json");

		// Assert
		Assert.True(designer.IsFilled);
		Assert.True(designer.Canvas.View.Filled);
		Assert.Equal(ModelSource.Sample, designer.Model.Source);
		Assert.Contains(designer.ModelPanel.Fields, field => field.Name == "Note");
		Assert.Equal("Filled with the sample data in order.json", designer.ModelPanel.SampleSource);
		Assert.Null(designer.Canvas.MarkOf(ElementPath.Root(DesignPart.Content).Child(3)));
	}

	[Theory]
	[InlineData("[1, 2]")]
	[InlineData("{ not json")]
	public void GivenSampleDataThatIsntAnObjectWhenOpenedThenItIsRefused(string json)
	{
		// Arrange
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(SampleDocuments.Containers(), TimeSpan.Zero);

		// Act & assert
		Assert.Throws<InvalidDataException>(() => designer.OpenSampleData(DesignerModelTests.Stream(json), "bad.json"));
		Assert.False(designer.IsFilled);
	}

	[Fact]
	public void GivenAPropertyAndAnElementChosenWhenUsedThenItIsPutThereWithTheFormatAndCanBeUndone()
	{
		// Arrange
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(SampleDocuments.Containers(), TimeSpan.Zero);
		designer.OpenModelDescription(DesignerModelTests.Stream(ModelSamples.Order), "shop.lpdm");
		ElementPath hello = ElementPath.Root(DesignPart.Content).Child(0);
		designer.SelectedNode = designer.Outline[0].Find(OutlineTarget.Element(hello));
		designer.ModelPanel.SelectedField = designer.ModelPanel.Fields.Single(field => field.Name == "Date");
		designer.ModelPanel.Format = "d";

		// Act
		bool could = designer.UseFieldCommand.CanExecute(null);
		designer.UseFieldCommand.Execute(null);

		// Assert
		Assert.True(could);
		PlaceholderRun run = Assert.IsType<PlaceholderRun>(Assert.IsType<TextElement>(designer.Document.Get(hello)).Runs[^1]);
		Assert.Equal("{{Date:d}}", run.Placeholder.ToString());
		designer.UndoCommand.Execute(null);
		Assert.Equal(2, Assert.IsType<TextElement>(designer.Document.Get(hello)).Runs.Count);
	}

	[Theory]
	[InlineData("Customer.Name", "{{Customer.Name}}")]
	[InlineData("Date", "{{Date:d}}")]
	public void GivenAColumnWhenAValueIsUsedOnItThenItIsATextOfItsOwnAtTheEnd(string path, string expected)
	{
		// Arrange
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(SampleDocuments.Containers(), TimeSpan.Zero);
		designer.OpenModelDescription(DesignerModelTests.Stream(ModelSamples.Order), "shop.lpdm");
		int before = ((PanelElement)designer.Document.Content).Items.Count;

		// Act
		string? refused = designer.UseField(ModelSamples.Field(designer.Model, path), OutlineTarget.Element(ElementPath.Root(DesignPart.Content)));

		// Assert
		Assert.Null(refused);
		IReadOnlyList<DocumentElement> children = ((PanelElement)designer.Document.Content).Children();
		Assert.Equal(before + 1, children.Count);
		Assert.Equal(expected, TextRuns.Format(Assert.IsType<TextElement>(children[^1]).Runs));
		designer.UndoCommand.Execute(null);
		Assert.Equal(before, ((PanelElement)designer.Document.Content).Items.Count);
	}

	[Fact]
	public void GivenAnImageInTheModelWhenUsedOnAColumnThenItIsAnImageOfItsOwnWithTheModelsPicture()
	{
		// Arrange
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(SampleDocuments.Containers(), TimeSpan.Zero);
		designer.OpenModelDescription(DesignerModelTests.Stream(ModelSamples.Order), "shop.lpdm");

		// Act
		string? refused = designer.UseField(ModelSamples.Field(designer.Model, "Logo"), OutlineTarget.Element(ElementPath.Root(DesignPart.Content)));

		// Assert
		Assert.Null(refused);
		SizeElement size = Assert.IsType<SizeElement>(((PanelElement)designer.Document.Content).Children()[^1]);
		Assert.Equal("Logo", Assert.IsType<ImageElement>(size.Content).ImagePlaceholder!.Path);
	}

	[Fact]
	public void GivenNoModelWhenOneAndItsDataAreOpenedThenThePanelStopsOfferingEach()
	{
		// Arrange
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(SampleDocuments.Containers(), TimeSpan.Zero);

		// Act
		(bool, bool) none = (designer.ModelPanel.CanOpenDescription, designer.ModelPanel.CanOpenSample);
		designer.OpenModelDescription(DesignerModelTests.Stream(ModelSamples.Order), "shop.lpdm");
		(bool, bool) described = (designer.ModelPanel.CanOpenDescription, designer.ModelPanel.CanOpenSample);
		designer.OpenSampleData(DesignerModelTests.Stream("{ \"Number\": \"SO-1\" }"), "order.json");
		(bool, bool) filled = (designer.ModelPanel.CanOpenDescription, designer.ModelPanel.CanOpenSample);

		// Assert
		Assert.Equal((true, true), none);
		Assert.Equal((false, true), described);
		Assert.Equal((false, false), filled);
	}

	[Fact]
	public void GivenACollectionDroppedInATablesCellWhenUsedThenItRepeatsTheCellsRow()
	{
		// Arrange
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(SampleDocuments.Containers(), TimeSpan.Zero);
		designer.OpenModelDescription(DesignerModelTests.Stream(ModelSamples.Order), "shop.lpdm");
		ElementPath table = ElementPath.Root(DesignPart.Content).Child(3);

		// Act — the header's second cell
		string? refused = designer.UseFieldAt(ModelSamples.Field(designer.Model, "Lines"), table.Child(1));
		string? outside = designer.UseFieldAt(ModelSamples.Field(designer.Model, "Lines.Quantity"), ElementPath.Root(DesignPart.Header));

		// Assert
		Assert.Null(refused);
		Assert.Equal("Lines", Assert.IsType<TableElement>(designer.Document.Get(table)).Header[0].Repeat);
		Assert.NotNull(outside);
	}

	[Fact]
	public void GivenAnApplicationsModelTypeWhenUsedThenItIsOfferedAndNamed()
	{
		// Arrange
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(SampleDocuments.Containers(), TimeSpan.Zero);
		DocumentModelType type = ModelSamples.Read(ModelSamples.Order, "Invoice").Root;

		// Act
		designer.UseModelType(type);

		// Assert
		Assert.Equal(ModelSource.Type, designer.Model.Source);
		Assert.Equal("Invoice", designer.Document.ModelName);
		Assert.Equal(["Total"], designer.ModelPanel.Fields.Select(field => field.Name));
		Assert.Equal(2, designer.ModelPanel.Problems.Count);
	}

	[Fact]
	public void GivenAnApplicationsModelWithValueTypesAndSummariesWhenUsedThenThePanelShowsThem()
	{
		// Arrange
		DocumentModelType<object> type = new DocumentModelType<object>("Invoice", () =>
		[
			new DocumentModelProperty("Due", DocumentModelPropertyKind.Value, null, static _ => null) { ValueType = typeof(DateOnly?), Summary = "When it's due." },
			new DocumentModelProperty("Total", DocumentModelPropertyKind.Value, null, static _ => null) { ValueType = typeof(decimal) },
			new DocumentModelProperty("Reference", DocumentModelPropertyKind.Value, null, static _ => null),
		]);
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(SampleDocuments.Containers(), TimeSpan.Zero);

		// Act
		designer.UseModelType(type);

		// Assert
		Assert.Equal(["date", "number", "text"], designer.ModelPanel.Fields.Select(field => field.Summary));
		Assert.Equal("When it's due.", designer.ModelPanel.Fields[0].Documentation);
		Assert.Null(designer.ModelPanel.Fields[1].Documentation);
		Assert.Equal(System.Text.Json.JsonValueKind.Number, designer.Model.Data.GetProperty("Total").ValueKind);
	}

	[Fact]
	public void GivenATemplateWithAPathNotInTheModelWhenShownThenItsPlaceholderIsRedAndUnderlined()
	{
		// Arrange
		DesignDocument design = SampleDocuments.Containers();
		DesignModel model = ModelSamples.Read(ModelSamples.Order.Replace("""{"name":"Name","kind":"value","value":"text"},""", string.Empty, StringComparison.Ordinal));

		// Act
		(Document document, _) = DesignView.Build(design, TemplateProblems.Of(design, model));

		// Assert
		PanelElement content = (PanelElement)document.Content;
		PlainTextRun unknown = (PlainTextRun)((TextElement)content.Children()[0]).Runs[1];
		PlainTextRun known = (PlainTextRun)((TextElement)((TableElement)content.Children()[3]).Rows[0].Cells[0].Content).Runs[0];
		Assert.True(unknown.Style!.IsUnderlined);
		Assert.NotEqual(known.Style!.Color, unknown.Style.Color);
		Assert.False(known.Style.IsUnderlined);
	}

	[Fact]
	public void GivenRepeatedAndConditionalElementsWhenShownDesignedThenTheyAreMarked()
	{
		// Arrange
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(
			SampleDocuments.Containers() with { Content = PanelElement.Stacked([SampleDocuments.Text("A") with { When = "IsPaid" }, SampleDocuments.Text("B") with { Repeat = "Lines", Unless = "IsPaid" }, SampleDocuments.Text("C")]) },
			TimeSpan.Zero);
		ElementPath content = ElementPath.Root(DesignPart.Content);

		// Act & assert
		Assert.Equal("?", designer.Canvas.MarkOf(content.Child(0)));
		Assert.Equal("↻ ?", designer.Canvas.MarkOf(content.Child(1)));
		Assert.Null(designer.Canvas.MarkOf(content.Child(2)));
	}

	private static MemoryStream Stream(string text)
	{
		return new MemoryStream(Encoding.UTF8.GetBytes(text));
	}
}
