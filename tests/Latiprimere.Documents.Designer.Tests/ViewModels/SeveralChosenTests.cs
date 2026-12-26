using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Designer.Tests.Builders;
using Latiprimere.Documents.Designer.ViewModels;
using Latiprimere.Documents.Elements;
using Xunit;

namespace Latiprimere.Documents.Designer.Tests.ViewModels;

/// <summary>
/// Choosing several elements and editing them together, without a window (ADR 0081 as amended on 2026-12-26). The
/// sample's content is a text, a row of two, placed items and a table.
/// </summary>
public sealed class SeveralChosenTests
{
	private static readonly ElementPath Content = ElementPath.Root(DesignPart.Content);

	private static readonly ElementPath Text = SeveralChosenTests.Content.Child(0);

	private static readonly ElementPath Row = SeveralChosenTests.Content.Child(1);

	private static readonly ElementPath Table = SeveralChosenTests.Content.Child(3);

	[Fact]
	public void GivenOneChosenWhenAnotherIsAddedAndTakenOutThenTheStatusLineAndThePanelFollow()
	{
		// Arrange
		DocumentDesignerViewModel designer = SeveralChosenTests.Designer();
		designer.Choose(SeveralChosenTests.Text);

		// Act
		designer.Toggle(SeveralChosenTests.Table);
		(IReadOnlyList<ElementPath> two, string? said, bool ownText) = (designer.ChosenElements, designer.Canvas.Status, SeveralChosenTests.ShowsText(designer));
		designer.Toggle(SeveralChosenTests.Table);

		// Assert
		Assert.Equal([SeveralChosenTests.Text, SeveralChosenTests.Table], two);
		Assert.Equal(DesignerStrings.FormatSeveralChosen(2), said);
		Assert.False(ownText);
		Assert.Equal([SeveralChosenTests.Text], designer.ChosenElements);
		Assert.False(designer.AreSeveralChosen);
		Assert.Null(designer.Canvas.Status);
		Assert.True(SeveralChosenTests.ShowsText(designer));
	}

	[Fact]
	public void GivenTheOnlyOneChosenWhenTakenOutThenTheDocumentIsChosen()
	{
		// Arrange
		DocumentDesignerViewModel designer = SeveralChosenTests.Designer();
		designer.Choose(SeveralChosenTests.Text);

		// Act
		designer.Toggle(SeveralChosenTests.Text);

		// Assert
		Assert.Equal(OutlineTarget.Document, designer.SelectedNode?.Target);
	}

	[Fact]
	public void GivenAnElementInAPanelChosenWhenThePanelIsAddedThenItTakesItsPlaceAndTheOtherWayRound()
	{
		// Arrange
		DocumentDesignerViewModel designer = SeveralChosenTests.Designer();
		designer.Choose(SeveralChosenTests.Text);
		designer.Toggle(SeveralChosenTests.Row.Child(0));

		// Act
		designer.Toggle(SeveralChosenTests.Row);
		IReadOnlyList<ElementPath> withPanel = designer.ChosenElements;
		designer.Toggle(SeveralChosenTests.Row.Child(0));

		// Assert
		Assert.Equal([SeveralChosenTests.Text, SeveralChosenTests.Row], withPanel);
		Assert.Equal([SeveralChosenTests.Text, SeveralChosenTests.Row.Child(0)], designer.ChosenElements);
	}

	[Fact]
	public void GivenThreeChosenWhenOneIsChosenAloneThenOnlyItIs()
	{
		// Arrange
		DocumentDesignerViewModel designer = SeveralChosenTests.Designer();
		designer.ChooseAll([SeveralChosenTests.Text, SeveralChosenTests.Row, SeveralChosenTests.Table], add: false);

		// Act
		designer.Choose(SeveralChosenTests.Table);

		// Assert: also when it was the one chosen last
		Assert.Equal([SeveralChosenTests.Table], designer.ChosenElements);
		Assert.Empty(designer.Canvas.AlsoSelected);
	}

	[Fact]
	public void GivenSeveralWhenDeletedAndUndoneThenItIsOneStepAndTheyAreChosenAgain()
	{
		// Arrange
		DocumentDesignerViewModel designer = SeveralChosenTests.Designer();
		DesignDocument before = designer.Document;
		designer.ChooseAll([SeveralChosenTests.Text, SeveralChosenTests.Table], add: false);

		// Act
		designer.DeleteCommand.Execute(null);
		int left = SeveralChosenTests.Count(designer);
		designer.UndoCommand.Execute(null);

		// Assert
		Assert.Equal(2, left);
		Assert.Same(before, designer.Document);
		Assert.False(designer.UndoCommand.CanExecute(null));
		Assert.Equal([SeveralChosenTests.Text, SeveralChosenTests.Table], designer.ChosenElements);
		Assert.Equal([SeveralChosenTests.Text], designer.Canvas.AlsoSelected);
	}

	[Fact]
	public void GivenSeveralWhenCopiedAndPastedThenTheCopiesGoAfterTheLastAndNotIntoIt()
	{
		// Arrange: the row last, which one element copied would be pasted into
		DocumentDesignerViewModel designer = SeveralChosenTests.Designer();
		designer.ChooseAll([SeveralChosenTests.Text, SeveralChosenTests.Row], add: false);

		// Act
		designer.CopyCommand.Execute(null);
		string? said = designer.Canvas.Status;
		designer.PasteCommand.Execute(null);

		// Assert
		PanelElement content = (PanelElement)designer.Document.Content;
		Assert.Equal(DesignerStrings.FormatClipboardCopied(DesignerStrings.FormatSeveralName(2)), said);
		Assert.Equal(6, content.Items.Count);
		Assert.Equal(content.Items[0].Content, content.Items[2].Content);
		Assert.IsType<PanelElement>(content.Items[3].Content);
		Assert.Equal([SeveralChosenTests.Content.Child(2), SeveralChosenTests.Content.Child(3)], designer.ChosenElements);
	}

	[Fact]
	public void GivenSeveralWhenAskedThenOnlyWhatWorksOnThemAllCanRun()
	{
		// Arrange
		DocumentDesignerViewModel designer = SeveralChosenTests.Designer();

		// Act
		designer.ChooseAll([SeveralChosenTests.Text, SeveralChosenTests.Row], add: false);

		// Assert
		Assert.All([designer.CopyCommand, designer.CutCommand, designer.DuplicateCommand, designer.DeleteCommand, designer.MoveUpCommand, designer.MoveDownCommand, designer.MoveToCommand, designer.ChooseParentCommand],
			command => Assert.True(command.CanExecute(null)));
		Assert.False(designer.InsertBeforeCommand.CanExecute(new NewElementSource(NewElementKind.Text)));
		Assert.False(designer.InsertIntoCommand.CanExecute(new NewElementSource(NewElementKind.Text)));
		Assert.True(designer.ArrangeCommand.CanExecute(Arrangement.Left));
		Assert.False(designer.ArrangeCommand.CanExecute(Arrangement.SameWidth));
		Assert.False(designer.InsertRowAboveCommand.CanExecute(null));
	}

	[Fact]
	public void GivenEscWithSeveralWhenInOnePanelThenThePanelIsChosenAndInTwoWhatHoldsBoth()
	{
		// Arrange
		DocumentDesignerViewModel designer = SeveralChosenTests.Designer();

		// Act
		designer.ChooseAll([SeveralChosenTests.Row.Child(0), SeveralChosenTests.Row.Child(1)], add: false);
		designer.ChooseParentCommand.Execute(null);
		OutlineTarget? one = designer.SelectedNode?.Target;
		designer.ChooseAll([SeveralChosenTests.Text, SeveralChosenTests.Row.Child(1)], add: false);
		designer.ChooseParentCommand.Execute(null);
		OutlineTarget? two = designer.SelectedNode?.Target;
		designer.ChooseAll([ElementPath.Root(DesignPart.Header), SeveralChosenTests.Text], add: false);
		designer.ChooseParentCommand.Execute(null);

		// Assert
		Assert.Equal(OutlineTarget.Element(SeveralChosenTests.Row), one);
		Assert.Equal(OutlineTarget.Element(SeveralChosenTests.Content), two);
		Assert.Equal(OutlineTarget.Document, designer.SelectedNode?.Target);
	}

	[Fact]
	public void GivenChooseAllWhenInARowThenTheRowsItemsAreChosenAndFromTheDocumentTheContents()
	{
		// Arrange
		DocumentDesignerViewModel designer = SeveralChosenTests.Designer();

		// Act
		designer.Choose(SeveralChosenTests.Row.Child(0));
		designer.ChooseAllCommand.Execute(null);
		IReadOnlyList<ElementPath> inRow = designer.ChosenElements;
		designer.SelectedNode = designer.Outline[0];
		designer.ChooseAllCommand.Execute(null);

		// Assert: the barcode, not the padding round it
		Assert.Equal([SeveralChosenTests.Row.Child(0), SeveralChosenTests.Row.Child(1).Child(0)], inRow);
		Assert.Equal(4, designer.ChosenElements.Count);
	}

	[Fact]
	public void GivenARangeWhenTakenDownThenUpThenItGrowsAndShrinksFromWhereItStarted()
	{
		// Arrange
		DocumentDesignerViewModel designer = SeveralChosenTests.Designer();
		designer.Choose(SeveralChosenTests.Row);

		// Act
		designer.StepRange(1);
		designer.StepRange(1);
		IReadOnlyList<ElementPath> three = designer.ChosenElements;
		designer.StepRange(1);
		int atTheEnd = designer.ChosenElements.Count;
		designer.StepRange(-1);
		int back = designer.ChosenElements.Count;
		designer.StepRange(-1);
		designer.StepRange(-1);

		// Assert: past where it started, it goes the other way
		Assert.Equal([SeveralChosenTests.Row, SeveralChosenTests.Content.Child(2), SeveralChosenTests.Table], three);
		Assert.Equal(3, atTheEnd);
		Assert.Equal(2, back);
		Assert.Equal([SeveralChosenTests.Text, SeveralChosenTests.Row], designer.ChosenElements);
	}

	[Fact]
	public void GivenAnElementOfAnotherPanelWhenARangeIsTakenToItThenItIsAdded()
	{
		// Arrange
		DocumentDesignerViewModel designer = SeveralChosenTests.Designer();
		designer.Choose(SeveralChosenTests.Text);

		// Act
		designer.ChooseTo(SeveralChosenTests.Row.Child(0));

		// Assert
		Assert.Equal([SeveralChosenTests.Text, SeveralChosenTests.Row.Child(0)], designer.ChosenElements);
	}

	[Fact]
	public void GivenWhatACtrlClickAddsWhenAPanelIsChosenThenItIsThePanelBesideItAndOtherwiseTheInnermost()
	{
		// Arrange
		DocumentDesignerViewModel designer = SeveralChosenTests.Designer();
		ElementPath left = SeveralChosenTests.Row.Child(0);

		// Act
		designer.Choose(SeveralChosenTests.Text);
		ElementPath? besideText = designer.ToAdd(left);
		designer.Choose(SeveralChosenTests.Table);
		ElementPath? besideTable = designer.ToAdd(left);
		designer.Choose(SeveralChosenTests.Row);
		ElementPath? inside = designer.ToAdd(left);
		designer.Choose(SeveralChosenTests.Content);
		ElementPath? afterBlank = designer.ToAdd(left);

		// Assert
		Assert.Equal(left, besideText);
		Assert.Equal(SeveralChosenTests.Row, besideTable);
		Assert.Equal(SeveralChosenTests.Row, inside);
		Assert.Equal(left, afterBlank);
		Assert.Null(designer.ToAdd(SeveralChosenTests.Content));
	}

	[Fact]
	public void GivenSeveralWhenMovedFromTheKeyboardThenTheyGoTogetherInOneStep()
	{
		// Arrange
		DocumentDesignerViewModel designer = SeveralChosenTests.Designer();
		designer.ChooseAll([SeveralChosenTests.Text, SeveralChosenTests.Row], add: false);

		// Act: to the last place
		bool started = designer.StartPlacing(null);
		designer.StepPlacingTo(last: true);
		bool finished = designer.FinishPlacing();

		// Assert
		PanelElement content = (PanelElement)designer.Document.Content;
		Assert.True(started && finished);
		Assert.IsType<TextElement>(content.Items[2].Content);
		Assert.Equal(PanelMode.StackHorizontally, Assert.IsType<PanelElement>(content.Items[3].Content).Mode);
		designer.UndoCommand.Execute(null);
		Assert.False(designer.UndoCommand.CanExecute(null));
	}

	private static DocumentDesignerViewModel Designer()
	{
		return new DocumentDesignerViewModel(SampleDocuments.Containers(), TimeSpan.FromHours(1));
	}

	private static bool ShowsText(DocumentDesignerViewModel designer)
	{
		return designer.PropertyGroups.SelectMany(group => group.Editors).Any(editor => editor.Name == DesignerStrings.PropertyText);
	}

	private static int Count(DocumentDesignerViewModel designer)
	{
		return ((PanelElement)designer.Document.Content).Items.Count;
	}
}
