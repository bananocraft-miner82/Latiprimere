using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Designer.Tests.Builders;
using Latiprimere.Documents.Designer.ViewModels;
using Latiprimere.Documents.Elements;
using Xunit;

namespace Latiprimere.Documents.Designer.Tests.ViewModels;

/// <summary>
/// Only elements are chosen (ADR 0081, D7 as amended on 2026-12-20, decorations as properties, step 2): the outline
/// has no items for decorations, a decoration asked for chooses the element in it, Esc goes past them, and what's done
/// to an element, or beside it, is done to it with its decorations.
/// </summary>
public sealed class ElementChoosingTests
{
	/// <summary>The content's column.</summary>
	private static readonly ElementPath Content = ElementPath.Root(DesignPart.Content);

	/// <summary>Where the sample's first text is, and the decorations put around it.</summary>
	private static readonly ElementPath First = ElementChoosingTests.Content.Child(0);

	/// <summary>The text in the decorations <see cref="Wrapped"/> puts round it.</summary>
	private static readonly ElementPath Text = ElementChoosingTests.First.Child(0).Child(0);

	[Fact]
	public void GivenAnElementInDecorationsWhenTheOutlineIsMadeThenItHasOneItemSayingWhatsOnThem()
	{
		// Arrange
		DesignDocument document = ElementChoosingTests.Wrapped();

		// Act
		OutlineItem content = Outline.For(document).Children.Single(part => ElementChoosingTests.Content.Equals(part.Target.Path));
		OutlineItem text = content.Children[0];

		// Assert: the text's own item, at the text, with the size's condition; no items for the size or padding
		Assert.Equal(OutlineTarget.Element(ElementChoosingTests.Text), text.Target);
		Assert.Equal(ElementDisplay.Name(document.Get(ElementChoosingTests.Text)), text.Title);
		Assert.Contains(DesignerStrings.FormatWhenSummary("HasName"), text.Summary, StringComparison.Ordinal);
		Assert.Empty(text.Children);
		Assert.Equal(ElementChoosingTests.Content.Child(1), content.Children[1].Target.Path);
	}

	[Fact]
	public void GivenADecorationWhenItsChosenThenTheElementInItIsChosen()
	{
		// Arrange
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(ElementChoosingTests.Wrapped(), TimeSpan.FromHours(1));

		// Act: as a click on the padding round the text on the pages does
		designer.Choose(ElementChoosingTests.First.Child(0));

		// Assert
		Assert.Equal(OutlineTarget.Element(ElementChoosingTests.Text), designer.SelectedNode?.Target);
		Assert.Equal(ElementChoosingTests.Text, designer.Canvas.Selected);
	}

	[Fact]
	public void GivenAnElementInDecorationsWhenEscIsPressedThenWhatHoldsThemIsChosen()
	{
		// Arrange
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(ElementChoosingTests.Wrapped(), TimeSpan.FromHours(1));
		designer.Choose(ElementChoosingTests.Text);

		// Act
		designer.ChooseParentCommand.Execute(null);

		// Assert: the content's column, past the padding and the size
		Assert.Equal(OutlineTarget.Element(ElementChoosingTests.Content), designer.SelectedNode?.Target);
	}

	[Fact]
	public void GivenAnElementWhenItsGivenABorderInThePanelThenItStaysChosenRatherThanTheDecoration()
	{
		// Arrange
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(SampleDocuments.Containers(), TimeSpan.FromHours(1));
		designer.Choose(ElementChoosingTests.First);
		TextPropertyEditorViewModel border = designer.PropertyGroups.SelectMany(group => group.Editors).OfType<TextPropertyEditorViewModel>()
			.Single(editor => editor.Name == DesignerStrings.PropertyBorder);

		// Act
		border.Text = "1";
		border.CommitCommand.Execute(null);
		Assert.Null(border.Error);

		// Assert
		Assert.IsType<BorderElement>(designer.Document.Get(ElementChoosingTests.First));
		Assert.Equal(OutlineTarget.Element(ElementChoosingTests.First.Child(0)), designer.SelectedNode?.Target);
	}

	[Fact]
	public void GivenAnElementInDecorationsWhenDeletedDuplicatedOrMovedThenItsDecorationsGoWithIt()
	{
		// Arrange
		DesignDocument document = ElementChoosingTests.Wrapped();
		DocumentElement run = document.Get(ElementChoosingTests.First);
		int count = ((PanelElement)document.Get(ElementChoosingTests.Content)).Children().Count;

		// Act
		EditResult deleted = EditCommands.Delete(document, ElementChoosingTests.Text);
		EditResult duplicated = EditCommands.Duplicate(document, ElementChoosingTests.Text);
		EditResult moved = EditCommands.MoveBy(document, ElementChoosingTests.Text, 1);

		// Assert: the whole run deleted; copied after itself; moved past the row
		PanelElement shorter = (PanelElement)deleted.Document.Get(ElementChoosingTests.Content);
		Assert.Equal(count - 1, shorter.Children().Count);
		Assert.IsType<PanelElement>(shorter.Children()[0]);
		PanelElement longer = (PanelElement)duplicated.Document.Get(ElementChoosingTests.Content);
		Assert.Equal(count + 1, longer.Children().Count);
		Assert.Same(run, longer.Children()[0]);
		Assert.IsType<SizeElement>(longer.Children()[1]);
		Assert.Equal(OutlineTarget.Element(ElementChoosingTests.Content.Child(1).Child(0).Child(0)), ElementChoosingTests.Chosen(duplicated));
		PanelElement reordered = (PanelElement)moved.Document.Get(ElementChoosingTests.Content);
		Assert.IsType<PanelElement>(reordered.Children()[0]);
		Assert.Equal(run, reordered.Children()[1]);
	}

	[Fact]
	public void GivenAnElementInDecorationsWhenOneIsPutBesideItThenItGoesBesideTheDecorations()
	{
		// Arrange
		DesignDocument document = ElementChoosingTests.Wrapped();
		DocumentElement run = document.Get(ElementChoosingTests.First);
		TextElement added = SampleDocuments.Text("Added");

		// Act: inserted after the chosen text, and before it
		EditResult after = EditCommands.Insert(document, OutlineTarget.Element(ElementChoosingTests.Text), added);
		EditResult before = EditCommands.InsertAt(document, ElementChoosingTests.Text, DropPosition.Before, added);

		// Assert: in the content's column, not in the padding
		PanelElement afterColumn = (PanelElement)after.Document.Get(ElementChoosingTests.Content);
		Assert.Same(run, afterColumn.Children()[0]);
		Assert.Same(added, afterColumn.Children()[1]);
		PanelElement beforeColumn = (PanelElement)before.Document.Get(ElementChoosingTests.Content);
		Assert.Same(added, beforeColumn.Children()[0]);
		Assert.Same(run, beforeColumn.Children()[1]);
	}

	[Fact]
	public void GivenAnElementInDecorationsWhenDroppedBesideInTheOutlineThenItGoesBesideTheDecorations()
	{
		// Arrange: the row dragged onto the wrapped text's item
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(ElementChoosingTests.Wrapped(), TimeSpan.FromHours(1));
		OutlineNodeViewModel row = ElementChoosingTests.Node(designer, ElementChoosingTests.Content.Child(1));
		OutlineNodeViewModel text = ElementChoosingTests.Node(designer, ElementChoosingTests.Text);

		// Act
		(ElementPath From, ElementPath Into, int Index)? place = designer.DropPlace(row, text, DropPosition.Before);
		bool dropped = designer.Drop(row, text, DropPosition.Before);

		// Assert
		Assert.Equal((ElementChoosingTests.Content.Child(1), ElementChoosingTests.Content, 0), place);
		Assert.True(dropped);
		PanelElement column = (PanelElement)designer.Document.Get(ElementChoosingTests.Content);
		Assert.IsType<PanelElement>(column.Children()[0]);
		Assert.IsType<SizeElement>(column.Children()[1]);
	}

	[Fact]
	public void GivenAnElementInDecorationsWhenMoveToListsPlacesThenItStartsAfterItAndNamesItForItself()
	{
		// Arrange
		DesignDocument document = ElementChoosingTests.Wrapped();
		IReadOnlyList<(ElementPath Into, int Index)> places = DropPlaces.All(document, [ElementChoosingTests.Text]);

		// Act
		int start = DropPlaces.Start(document, places, ElementChoosingTests.Text, moving: true);
		string words = DropPlaces.Describe(document, ElementChoosingTests.Content, 0);

		// Assert: the first place past the text's own two, in the row; "before the text", not "before the size"
		Assert.Equal((ElementChoosingTests.Content.Child(1), 0), places[start]);
		Assert.Contains(DropPlaces.Label(document.Get(ElementChoosingTests.Text)), words, StringComparison.Ordinal);
		Assert.Equal(DropPlaces.Label(document.Get(ElementChoosingTests.Text)), DropPlaces.Label(document.Get(ElementChoosingTests.First)));
	}

	/// <summary>
	/// Makes the sample with its first text in padding in a size 30 mm wide, shown when there's a name.
	/// </summary>
	/// <returns>The document.</returns>
	private static DesignDocument Wrapped()
	{
		DesignDocument sample = SampleDocuments.Containers();
		DocumentElement text = sample.Get(ElementChoosingTests.First);

		return sample.With(ElementChoosingTests.First, new SizeElement
		{
			When = "HasName",
			Width = Length.FromMillimeters(30),
			Content = new PaddingElement { Padding = Edges.All(Length.FromMillimeters(2)), Content = text },
		});
	}

	/// <summary>
	/// Gets what an edit chooses, as the designer shows it.
	/// </summary>
	/// <param name="result">The edit's result.</param>
	/// <returns>The element chosen.</returns>
	private static OutlineTarget Chosen(EditResult result)
	{
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(result.Document, TimeSpan.FromHours(1));

		return designer.ElementTarget(result.Selection);
	}

	/// <summary>
	/// Finds an element's item in the outline.
	/// </summary>
	/// <param name="designer">The designer.</param>
	/// <param name="path">The element.</param>
	/// <returns>Its item.</returns>
	private static OutlineNodeViewModel Node(DocumentDesignerViewModel designer, ElementPath path)
	{
		OutlineTarget target = OutlineTarget.Element(path);
		designer.Outline[0].Reveal(target);

		return designer.Outline[0].Find(target) ?? throw new InvalidOperationException(path.ToString());
	}
}
