using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Designer.Tests.Builders;
using Latiprimere.Documents.Designer.ViewModels;
using Latiprimere.Documents.Elements;
using Xunit;

namespace Latiprimere.Documents.Designer.Tests.ViewModels;

/// <summary>
/// Cut, copy and paste of elements (ADR 0081, D7 as amended, VD-7c), in the designer only: an element kept with its
/// decorations, pasted where a new element would go, each paste a copy of its own, and each one step to undo.
/// </summary>
public sealed class ClipboardTests
{
	/// <summary>The content's column.</summary>
	private static readonly ElementPath Content = ElementPath.Root(DesignPart.Content);

	/// <summary>The sample's first text.</summary>
	private static readonly ElementPath First = ClipboardTests.Content.Child(0);

	[Fact]
	public void GivenNothingCopiedWhenAskedThenPasteCantRunAndCopyNeedsAnElement()
	{
		// Arrange
		DocumentDesignerViewModel designer = ClipboardTests.Designer(SampleDocuments.Containers());

		// Act
		designer.SelectedNode = designer.Outline[0];

		// Assert
		Assert.False(designer.PasteCommand.CanExecute(null));
		Assert.False(designer.CopyCommand.CanExecute(null));
		Assert.False(designer.CutCommand.CanExecute(null));
	}

	[Fact]
	public void GivenTextCopiedWhenPastedTwiceThenEachCopyGoesAfterTheChosenAndIsItsOwn()
	{
		// Arrange
		DocumentDesignerViewModel designer = ClipboardTests.Designer(SampleDocuments.Containers());
		DocumentElement text = designer.Document.Get(ClipboardTests.First);
		int count = ClipboardTests.Count(designer);
		designer.Choose(ClipboardTests.First);

		// Act
		designer.CopyCommand.Execute(null);
		string? said = designer.Canvas.Status;
		designer.PasteCommand.Execute(null);
		OutlineTarget? afterFirst = designer.SelectedNode?.Target;
		designer.PasteCommand.Execute(null);

		// Assert: the second paste went after the first, which was chosen; each equal to the text, not it
		PanelElement column = (PanelElement)designer.Document.Get(ClipboardTests.Content);
		Assert.Equal(count + 2, column.Children().Count);
		Assert.Equal(DesignerStrings.FormatClipboardCopied(DropPlaces.Label(text)), said);
		Assert.Equal(OutlineTarget.Element(ClipboardTests.Content.Child(1)), afterFirst);
		Assert.Equal(OutlineTarget.Element(ClipboardTests.Content.Child(2)), designer.SelectedNode?.Target);
		Assert.Same(text, column.Children()[0]);
		Assert.Equal(text, column.Children()[1]);
		Assert.NotSame(text, column.Children()[1]);
		Assert.NotSame(column.Children()[1], column.Children()[2]);
	}

	[Fact]
	public void GivenAnElementInDecorationsWhenCopiedAndPastedThenItsDecorationsComeAndNothingIsShared()
	{
		// Arrange: a row whose barcode is in padding, the row in a border
		DesignDocument document = Decorate.In(SampleDocuments.Containers(), ClipboardTests.Content.Child(1), Decorate.Border);
		DocumentDesignerViewModel designer = ClipboardTests.Designer(document);
		ElementPath row = ClipboardTests.Content.Child(1).Child(0);
		designer.Choose(row);

		// Act: copied, then pasted with the first text chosen, after it; with the row chosen, it would go into the row
		designer.CopyCommand.Execute(null);
		designer.Choose(ClipboardTests.First);
		designer.PasteCommand.Execute(null);

		// Assert: a bordered copy after the text; the barcode in the copy isn't the one in the row
		PanelElement column = (PanelElement)designer.Document.Get(ClipboardTests.Content);
		BorderElement copy = Assert.IsType<BorderElement>(column.Children()[1]);
		Assert.Equal(((PanelElement)((BorderElement)column.Children()[2]).Content).Items.Count, ((PanelElement)copy.Content).Items.Count);
		DocumentElement original = ClipboardTests.Barcode(column.Children()[2]);
		DocumentElement pasted = ClipboardTests.Barcode(copy);
		Assert.Equal(original, pasted);
		Assert.NotSame(original, pasted);
		Assert.Equal(OutlineTarget.Element(ClipboardTests.Content.Child(1).Child(0)), designer.SelectedNode?.Target);
	}

	[Fact]
	public void GivenTextCutWhenUndoneAndPastedThenEachIsOneStep()
	{
		// Arrange
		DocumentDesignerViewModel designer = ClipboardTests.Designer(SampleDocuments.Containers());
		DocumentElement text = designer.Document.Get(ClipboardTests.First);
		int count = ClipboardTests.Count(designer);
		designer.Choose(ClipboardTests.First);

		// Act: cut, paste into the content, then undo the paste and the cut
		designer.CutCommand.Execute(null);
		int afterCut = ClipboardTests.Count(designer);
		designer.Choose(ClipboardTests.Content);
		designer.PasteCommand.Execute(null);
		DocumentElement last = ((PanelElement)designer.Document.Get(ClipboardTests.Content)).Children()[^1];
		designer.UndoCommand.Execute(null);
		int afterUndo = ClipboardTests.Count(designer);
		designer.UndoCommand.Execute(null);

		// Assert: cut took it away; pasted into the chosen column, last; each undone in one step
		Assert.Equal(count - 1, afterCut);
		Assert.Equal(text, last);
		Assert.Equal(count - 1, afterUndo);
		Assert.Same(text, designer.Document.Get(ClipboardTests.First));
	}

	[Fact]
	public void GivenTextCopiedWhenItsChangedThenAPasteIsAsItWasWhenCopied()
	{
		// Arrange
		DocumentDesignerViewModel designer = ClipboardTests.Designer(SampleDocuments.Containers());
		DocumentElement text = designer.Document.Get(ClipboardTests.First);
		designer.Choose(ClipboardTests.First);
		designer.CopyCommand.Execute(null);

		// Act: the text deleted, then the copy pasted into the content, last
		designer.DeleteCommand.Execute(null);
		designer.Choose(ClipboardTests.Content);
		designer.PasteCommand.Execute(null);

		// Assert
		Assert.Equal(text, ((PanelElement)designer.Document.Get(ClipboardTests.Content)).Children()[^1]);
	}

	/// <summary>
	/// Makes a designer for a document.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <returns>The designer.</returns>
	private static DocumentDesignerViewModel Designer(DesignDocument document)
	{
		return new DocumentDesignerViewModel(document, TimeSpan.FromHours(1));
	}

	/// <summary>
	/// Counts the content's elements.
	/// </summary>
	/// <param name="designer">The designer.</param>
	/// <returns>How many there are.</returns>
	private static int Count(DocumentDesignerViewModel designer)
	{
		return ((PanelElement)designer.Document.Get(ClipboardTests.Content)).Children().Count;
	}

	/// <summary>
	/// Gets the barcode in the sample's row, in its border.
	/// </summary>
	/// <param name="bordered">The row in its border.</param>
	/// <returns>The barcode.</returns>
	private static DocumentElement Barcode(DocumentElement bordered)
	{
		PanelElement row = (PanelElement)((BorderElement)bordered).Content;

		return ((PaddingElement)row.Items[1].Content).Content;
	}
}
