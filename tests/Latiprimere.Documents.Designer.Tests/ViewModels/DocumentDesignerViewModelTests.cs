using System.Globalization;
using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Designer.Tests.Builders;
using Latiprimere.Documents.Designer.ViewModels;
using Latiprimere.Documents.Elements;
using Xunit;

namespace Latiprimere.Documents.Designer.Tests.ViewModels;

/// <summary>
/// The designer's view model (ADR 0081, D7): the outline of the document's parts and elements, with a table's rows
/// between it and its cells; the chosen item's properties under their headings; and changes made, shown in place, or
/// refused when they couldn't print.
/// </summary>
public sealed class DocumentDesignerViewModelTests : IDisposable
{
	private readonly CultureInfo culture = CultureInfo.CurrentCulture;

	public DocumentDesignerViewModelTests()
	{
		CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
	}

	public void Dispose()
	{
		CultureInfo.CurrentCulture = this.culture;
	}

	[Fact]
	public void GivenADocumentWhenOpenedThenTheOutlineShowsItsPartsElementsAndTableRows()
	{
		// Act
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(SampleDocuments.Containers());

		// Assert
		OutlineNodeViewModel document = Assert.Single(designer.Outline);
		Assert.Equal(DesignerStrings.OutlineDocument, document.Title);
		Assert.Equal(["Header: Text", "Content"], document.Children.Select(child => child.Title));
		OutlineNodeViewModel table = document.Children[1].Children[3];
		Assert.Equal(DesignerStrings.ElementTable, table.Title);
		Assert.Equal(["Column 1", "Column 2", "Header row 1", "Row 1"], table.Children.Select(row => row.Title));
		Assert.Equal("share 3", table.Children[0].Summary);
		Assert.Equal("for each Lines", table.Children[3].Summary);
		OutlineNodeViewModel cell = table.Children[3].Children[1];
		Assert.Equal(("Cell 2: Text", "{{Quantity}}"), (cell.Title, cell.Summary));
		Assert.Equal(DesignerStrings.ElementText, Assert.Single(cell.Children).Title);
		Assert.Same(document, designer.SelectedNode);
		Assert.Contains(designer.PropertyGroups, group => group.Name == DesignerStrings.GroupPage);
	}

	[Fact]
	public void GivenAChosenElementWhenAPropertyIsCommittedThenTheDocumentAndOutlineChangeInPlace()
	{
		// Arrange
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(SampleDocuments.Containers());
		OutlineNodeViewModel text = designer.Outline[0].Children[1].Children[0];
		int changes = 0;
		designer.DocumentChanged += (sender, e) => changes++;
		designer.SelectedNode = text;
		TextPropertyEditorViewModel editor = DocumentDesignerViewModelTests.Editor<TextPropertyEditorViewModel>(designer, DesignerStrings.PropertyText);

		// Act
		editor.Text = "Changed";
		editor.CommitCommand.Execute(null);

		// Assert
		Assert.Null(editor.Error);
		Assert.True(designer.IsModified);
		Assert.Equal(1, changes);
		Assert.Same(text, designer.Outline[0].Children[1].Children[0]);
		Assert.Equal("Changed", text.Summary);
		Assert.Same(text, designer.SelectedNode);
		Assert.Equal("Changed", TextRuns.Format(((Elements.TextElement)designer.Document.Get(text.Target.Path!)).Runs));
	}

	[Fact]
	public void GivenAValueThatCantPrintWhenCommittedThenItIsRefusedAndTheDocumentStays()
	{
		// Arrange
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(SampleDocuments.Containers());
		DesignDocument before = designer.Document;
		designer.SelectedNode = designer.Outline[0].Children[1].Children[0];
		TextPropertyEditorViewModel editor = DocumentDesignerViewModelTests.Editor<TextPropertyEditorViewModel>(designer, DesignerStrings.PropertyText);

		// Act
		editor.Text = "Ā";
		editor.CommitCommand.Execute(null);

		// Assert
		Assert.NotNull(editor.Error);
		Assert.StartsWith("Not changed:", editor.Error, StringComparison.Ordinal);
		Assert.Same(before, designer.Document);
		Assert.False(designer.IsModified);
	}

	[Fact]
	public void GivenTextThatIsNoLengthWhenCommittedThenItIsRefusedAndShownAgainWhenRefreshed()
	{
		// Arrange
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(SampleDocuments.Containers());
		designer.SelectedNode = designer.Outline[0].Children[1];
		TextPropertyEditorViewModel spacing = DocumentDesignerViewModelTests.Editor<TextPropertyEditorViewModel>(designer, DesignerStrings.PropertySpacing);

		// Act
		spacing.Text = "wide";
		spacing.CommitCommand.Execute(null);
		string? error = spacing.Error;
		spacing.Refresh(designer.Document);

		// Assert
		Assert.NotNull(error);
		Assert.Null(spacing.Error);
		Assert.Equal("0", spacing.Text);
	}

	[Fact]
	public void GivenAChoiceAndATickWhenChangedThenTheDocumentChangesAtOnce()
	{
		// Arrange
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(SampleDocuments.Containers());
		designer.SelectedNode = designer.Outline[0];
		BooleanPropertyEditorViewModel landscape = DocumentDesignerViewModelTests.Editor<BooleanPropertyEditorViewModel>(designer, DesignerStrings.PropertyLandscape);
		ChoicePropertyEditorViewModel paper = DocumentDesignerViewModelTests.Editor<ChoicePropertyEditorViewModel>(designer, DesignerStrings.PropertyPaper);

		// Act
		landscape.Value = true;
		paper.SelectedIndex = paper.Choices.ToList().IndexOf(MediaSize.A5.DisplayName);

		// Assert
		Assert.True(designer.Document.Page.IsLandscape);
		Assert.Equal(MediaSize.A5.Name, designer.Document.Page.Size.Name);
		Assert.Equal(MediaSize.A5.DisplayName, designer.Outline[0].Summary);
	}

	[Fact]
	public void GivenARollChosenWhenItsWidthIsChangedAndUndoneThenThePanelShowsWhatItsPaperHas()
	{
		// Arrange
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(SampleDocuments.Containers());
		designer.SelectedNode = designer.Outline[0];
		ChoicePropertyEditorViewModel paper = DocumentDesignerViewModelTests.Editor<ChoicePropertyEditorViewModel>(designer, DesignerStrings.PropertyPaper);

		// Act
		paper.SelectedIndex = paper.Choices.ToList().IndexOf("Roll, 80 mm wide");
		TextPropertyEditorViewModel width = DocumentDesignerViewModelTests.Editor<TextPropertyEditorViewModel>(designer, DesignerStrings.PropertyRollWidth);
		width.Text = "70";
		width.CommitCommand.Execute(null);

		// Assert
		ChoicePropertyEditorViewModel changed = DocumentDesignerViewModelTests.Editor<ChoicePropertyEditorViewModel>(designer, DesignerStrings.PropertyPaper);
		Assert.Equal("Roll, 70 mm wide", changed.Choices[changed.SelectedIndex]);
		Assert.Equal("Roll, 70 mm wide", designer.Outline[0].Summary);
		designer.UndoCommand.Execute(null);
		designer.UndoCommand.Execute(null);
		Assert.False(designer.Document.Page.IsRoll);
		Assert.NotNull(DocumentDesignerViewModelTests.Editor<BooleanPropertyEditorViewModel>(designer, DesignerStrings.PropertyLandscape));
	}

	[Fact]
	public void GivenAChangedDocumentWhenAnotherIsOpenedThenItIsShownUnchangedWithTheDocumentChosen()
	{
		// Arrange
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(SampleDocuments.Containers());
		designer.SelectedNode = designer.Outline[0].Children[1];
		designer.Change(document => document with { Title = "Changed" });

		// Act
		designer.Open(DesignDocument.FromTemplate(SampleDocuments.PackingSlip()));

		// Assert
		Assert.False(designer.IsModified);
		Assert.Same(designer.Outline[0], designer.SelectedNode);
		Assert.NotEqual("Changed", designer.Document.Title);
	}

	[Fact]
	public async Task GivenTheCanvasWhenAnElementIsClickedThenItIsChosenInTheOutlineAndOutlined()
	{
		// Arrange
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(SampleDocuments.Containers(), TimeSpan.Zero);
		await designer.Canvas.RedrawAsync(TimeSpan.Zero);
		ElementPath barcode = new ElementPath(DesignPart.Content, [1, 1, 0]);
		Designer.Canvas.ElementBox box = designer.Canvas.Pages[0].Boxes.Single(found => found.Path.Equals(barcode));

		// Act
		designer.Canvas.ChooseAt(0, box.X + (box.Width / 2), box.Y + (box.Height / 2));

		// Assert
		Assert.Equal(OutlineTarget.Element(barcode), designer.SelectedNode!.Target);
		Assert.Equal(barcode, designer.Canvas.Selected);
		Assert.Contains(designer.PropertyGroups.SelectMany(group => group.Editors), editor => editor.Name == DesignerStrings.PropertyBarcodeKind);
	}

	[Fact]
	public void GivenTheDocumentChosenWhenShownThenNothingIsOutlinedOnTheCanvas()
	{
		// Arrange
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(SampleDocuments.Containers(), TimeSpan.FromHours(1));
		designer.SelectedNode = designer.Outline[0].Children[1];

		// Act
		designer.SelectedNode = designer.Outline[0];

		// Assert
		Assert.Null(designer.Canvas.Selected);
	}

	private static T Editor<T>(DocumentDesignerViewModel designer, string name)
		where T : PropertyEditorViewModel
	{
		return designer.PropertyGroups.SelectMany(group => group.Editors).OfType<T>().First(editor => editor.Name == name);
	}

	[Fact]
	public void GivenTheContentChosenWhenAnElementIsInsertedThenItIsChosenAndCanBeUndoneAndRedone()
	{
		// Arrange
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(SampleDocuments.Containers(), TimeSpan.FromHours(1));
		DocumentDesignerViewModelTests.Select(designer, ElementPath.Root(DesignPart.Content));
		DesignDocument before = designer.Document;
		ElementPath inserted = new ElementPath(DesignPart.Content, [4]);

		// Act
		designer.InsertCommand.Execute(new NewElementSource(NewElementKind.Text));
		OutlineTarget? afterInsert = designer.SelectedNode?.Target;
		designer.UndoCommand.Execute(null);
		DesignDocument undone = designer.Document;
		OutlineTarget? afterUndo = designer.SelectedNode?.Target;
		designer.RedoCommand.Execute(null);

		// Assert
		Assert.Equal(OutlineTarget.Element(inserted), afterInsert);
		Assert.Same(before, undone);
		Assert.Equal(OutlineTarget.Element(ElementPath.Root(DesignPart.Content)), afterUndo);
		Assert.IsType<TextElement>(designer.Document.Get(inserted));
		Assert.Equal(OutlineTarget.Element(inserted), designer.SelectedNode?.Target);
		Assert.True(designer.IsModified);
		Assert.False(designer.RedoCommand.CanExecute(null));
	}

	[Fact]
	public void GivenAnEditUndoneWhenItIsBackToTheSavedDocumentThenItIsNotModified()
	{
		// Arrange
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(SampleDocuments.Containers(), TimeSpan.FromHours(1));
		DocumentDesignerViewModelTests.Select(designer, new ElementPath(DesignPart.Content, [0]));

		// Act
		designer.DeleteCommand.Execute(null);
		bool modified = designer.IsModified;
		designer.UndoCommand.Execute(null);

		// Assert
		Assert.True(modified);
		Assert.False(designer.IsModified);
		Assert.False(designer.UndoCommand.CanExecute(null));
	}

	[Fact]
	public void GivenTheDocumentChosenWhenTheCommandsAreAskedThenOnlyThoseForTheDocumentCanRun()
	{
		// Arrange
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(SampleDocuments.Containers(), TimeSpan.FromHours(1));

		// Act
		designer.SelectedNode = designer.Outline[0];

		// Assert
		Assert.True(designer.InsertCommand.CanExecute(new NewElementSource(NewElementKind.Text)));
		Assert.False(designer.AddHeaderCommand.CanExecute(null));
		Assert.True(designer.AddFooterCommand.CanExecute(null));
		Assert.False(designer.DeleteCommand.CanExecute(null));
		Assert.False(designer.MoveUpCommand.CanExecute(null));
		Assert.False(designer.InsertRowBelowCommand.CanExecute(null));
	}

	[Fact]
	public void GivenATableRowChosenWhenARowAndThenAColumnIsInsertedThenEachIsChosen()
	{
		// Arrange
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(SampleDocuments.Containers(), TimeSpan.FromHours(1));
		ElementPath table = new ElementPath(DesignPart.Content, [3]);
		OutlineTarget row = OutlineTarget.TableRow(table, TableSection.Body, 0);
		designer.Outline[0].Reveal(row);
		designer.SelectedNode = designer.Outline[0].Find(row);

		// Act
		designer.InsertRowBelowCommand.Execute(null);
		OutlineTarget? inserted = designer.SelectedNode?.Target;
		designer.InsertColumnRightCommand.Execute(null);

		// Assert
		TableElement result = (TableElement)designer.Document.Get(table);
		Assert.Equal(2, result.Rows.Count);
		Assert.Equal(3, result.Columns.Count);
		Assert.Equal(OutlineTarget.TableRow(table, TableSection.Body, 1), inserted);
		Assert.Equal(OutlineTarget.TableColumn(table, 2), designer.SelectedNode?.Target);
	}

	[Fact]
	public void GivenAChosenElementWhenTheMenuInsertsThenEachGoesBeforeAfterOrIntoAndCanBeUndone()
	{
		// Arrange
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(SampleDocuments.Containers(), TimeSpan.FromHours(1));
		ElementPath content = ElementPath.Root(DesignPart.Content);
		ElementPath text = content.Child(0);
		designer.SelectedNode = DocumentDesignerViewModelTests.Node(designer, text);

		// Act and assert — text isn't a list, so nothing goes into it
		Assert.False(designer.InsertIntoCommand.CanExecute(new NewElementSource(NewElementKind.Box)));
		designer.InsertBeforeCommand.Execute(new NewElementSource(NewElementKind.Spacer));
		Assert.IsType<SpacerElement>(designer.Document.Get(text));
		Assert.Equal(OutlineTarget.Element(text), designer.SelectedNode?.Target);

		designer.SelectedNode = DocumentDesignerViewModelTests.Node(designer, content);
		Assert.True(designer.InsertIntoCommand.CanExecute(new NewElementSource(NewElementKind.Box)));
		designer.InsertIntoCommand.Execute(new NewElementSource(NewElementKind.Line));
		Assert.IsType<LineElement>(designer.Document.Get(content.Child(5)));

		designer.SelectedNode = DocumentDesignerViewModelTests.Node(designer, content.Child(1));
		designer.InsertAfterCommand.Execute(new NewElementSource(NewElementKind.PageBreak));
		Assert.IsType<PageBreakElement>(designer.Document.Get(content.Child(2)));

		designer.UndoCommand.Execute(null);
		designer.UndoCommand.Execute(null);
		designer.UndoCommand.Execute(null);
		Assert.IsType<TextElement>(designer.Document.Get(text));
		Assert.Equal(4, ((PanelElement)designer.Document.Get(content)).Children().Count);
	}

	[Fact]
	public void GivenAnElementOrATableRowChosenWhenItsParentIsChosenThenWhatHoldsItIs()
	{
		// Arrange
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(SampleDocuments.Containers(), TimeSpan.FromHours(1));
		ElementPath table = new ElementPath(DesignPart.Content, [3]);
		OutlineTarget row = OutlineTarget.TableRow(table, TableSection.Body, 0);
		designer.Outline[0].Reveal(row);
		designer.SelectedNode = designer.Outline[0].Find(row);

		// Act and assert
		designer.ChooseParentCommand.Execute(null);
		Assert.Equal(OutlineTarget.Element(table), designer.SelectedNode?.Target);
		designer.ChooseParentCommand.Execute(null);
		Assert.Equal(OutlineTarget.Element(ElementPath.Root(DesignPart.Content)), designer.SelectedNode?.Target);
		Assert.False(designer.ChooseParentCommand.CanExecute(null));
	}

	[Fact]
	public void GivenATableRowChosenWhenARowIsAddedAboveThenTheNewRowIsBeforeItChosen()
	{
		// Arrange
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(SampleDocuments.Containers(), TimeSpan.FromHours(1));
		ElementPath table = new ElementPath(DesignPart.Content, [3]);
		OutlineTarget row = OutlineTarget.TableRow(table, TableSection.Body, 0);
		designer.Outline[0].Reveal(row);
		designer.SelectedNode = designer.Outline[0].Find(row);
		TableRow repeated = ((TableElement)designer.Document.Get(table)).Rows[0];

		// Act
		designer.InsertRowAboveCommand.Execute(null);

		// Assert
		TableElement result = (TableElement)designer.Document.Get(table);
		Assert.Equal(2, result.Rows.Count);
		Assert.Same(repeated, result.Rows[1]);
		Assert.Equal(OutlineTarget.TableRow(table, TableSection.Body, 0), designer.SelectedNode?.Target);
	}

	[Fact]
	public void GivenAnElementWhenItIsDroppedInTheOutlineThenItGoesWhereItWasDropped()
	{
		// Arrange
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(SampleDocuments.Containers(), TimeSpan.FromHours(1));
		OutlineNodeViewModel text = DocumentDesignerViewModelTests.Node(designer, new ElementPath(DesignPart.Content, [0]));
		OutlineNodeViewModel row = DocumentDesignerViewModelTests.Node(designer, new ElementPath(DesignPart.Content, [1]));
		OutlineNodeViewModel table = DocumentDesignerViewModelTests.Node(designer, new ElementPath(DesignPart.Content, [3]));

		// Act
		bool intoTable = designer.Drop(text, table, DropPosition.Into);
		bool ontoItself = designer.Drop(row, row, DropPosition.Into);
		bool intoRow = designer.Drop(text, row, DropPosition.Into);

		// Assert
		Assert.False(intoTable);
		Assert.False(ontoItself);
		Assert.True(intoRow);
		PanelElement moved = (PanelElement)designer.Document.Get(new ElementPath(DesignPart.Content, [0]));
		Assert.Equal(3, moved.Items.Count);
		Assert.Equal(OutlineTarget.Element(new ElementPath(DesignPart.Content, [0, 2])), designer.SelectedNode?.Target);
	}

	[Fact]
	public void GivenAPlacedItemWhenDraggedThenItSnapsToTheGridOrNotAndOnlyItHasMoveHandles()
	{
		// Arrange
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(SampleDocuments.Containers(), TimeSpan.FromHours(1));
		ElementPath box = new ElementPath(DesignPart.Content, [2, 0]);
		PanelItem before = ((PanelElement)designer.Document.Get(box.Parent())).Items[0];

		// Act
		designer.Move(box, Length.FromMillimeters(5.3).Points, 0, snap: true);
		PanelItem snapped = ((PanelElement)designer.Document.Get(box.Parent())).Items[0];
		designer.Move(box, Length.FromMillimeters(0.26).Points, 0, snap: false);
		PanelItem free = ((PanelElement)designer.Document.Get(box.Parent())).Items[0];
		designer.Size(box, Length.FromMillimeters(42.3).Points, null, snap: true);
		PanelItem sized = ((PanelElement)designer.Document.Get(box.Parent())).Items[0];

		// Assert
		Assert.Equal(Math.Round(before.X!.Value.Millimeters + 5.3), snapped.X!.Value.Millimeters, 6);
		Assert.Equal(snapped.X!.Value.Millimeters + 0.3, free.X!.Value.Millimeters, 6);
		Assert.Equal(Math.Round(free.X!.Value.Millimeters + 42.3) - free.X!.Value.Millimeters, sized.Width!.Value.FixedWidth.Millimeters, 6);
		Assert.Equal(CanvasHandles.Move | CanvasHandles.Reorder | CanvasHandles.Width | CanvasHandles.Height, designer.HandlesOf(box));
		Assert.Equal(CanvasHandles.Columns | CanvasHandles.Width | CanvasHandles.Height | CanvasHandles.Reorder, designer.HandlesOf(new ElementPath(DesignPart.Content, [3])));
		Assert.Equal(CanvasHandles.Width | CanvasHandles.Height | CanvasHandles.Reorder, designer.HandlesOf(new ElementPath(DesignPart.Content, [0])));
		Assert.Equal(CanvasHandles.None, designer.HandlesOf(ElementPath.Root(DesignPart.Content)));
	}

	[Fact]
	public async Task GivenAPlacedItemChosenOnTheCanvasWhenNudgedThenItMovesHalfAMillimetre()
	{
		// Arrange
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(SampleDocuments.Containers(), TimeSpan.Zero);
		await designer.Canvas.RedrawAsync(TimeSpan.Zero);
		ElementPath box = new ElementPath(DesignPart.Content, [2, 0]);
		designer.Choose(box);
		PanelItem before = ((PanelElement)designer.Document.Get(box.Parent())).Items[0];

		// Act
		bool moved = designer.Canvas.NudgeSelected(0, 0.5);

		// Assert
		PanelItem after = ((PanelElement)designer.Document.Get(box.Parent())).Items[0];
		Assert.True(moved);
		Assert.Equal(before.Y!.Value.Millimeters + 0.5, after.Y!.Value.Millimeters, 6);
		Assert.Equal(OutlineTarget.Element(box), designer.SelectedNode?.Target);
	}

	[Fact]
	public void GivenAnEditThatCantBeMadeWhenTriedThenItIsRefusedWithAReasonAndTheDocumentStays()
	{
		// Arrange
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(SampleDocuments.Containers(), TimeSpan.FromHours(1));
		DesignDocument before = designer.Document;

		// Act
		string? error = designer.Edit(document => EditCommands.AddPart(document, DesignPart.Header));

		// Assert
		Assert.Contains(DesignerStrings.EditPartExists, error, StringComparison.Ordinal);
		Assert.Equal(error, designer.EditError);
		Assert.True(designer.HasEditError);
		Assert.Same(before, designer.Document);
		Assert.False(designer.UndoCommand.CanExecute(null));
		designer.DismissEditErrorCommand.Execute(null);
		Assert.False(designer.HasEditError);
	}

	private static OutlineNodeViewModel Node(DocumentDesignerViewModel designer, ElementPath path)
	{
		OutlineTarget target = OutlineTarget.Element(path);
		designer.Outline[0].Reveal(target);

		return designer.Outline[0].Find(target) ?? throw new InvalidOperationException(path.ToString());
	}

	private static void Select(DocumentDesignerViewModel designer, ElementPath path)
	{
		designer.SelectedNode = DocumentDesignerViewModelTests.Node(designer, path);
	}
}
