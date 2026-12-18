using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Tests.Builders;
using Latiprimere.Documents.Elements;
using Xunit;

namespace Latiprimere.Documents.Designer.Tests.Editing;

/// <summary>
/// The edits to a document's structure (ADR 0081, D5 and D13): each on trees of each kind, with what's chosen
/// afterwards. The sample's content is a column of: 0 text; 1 a row of text and padding around a barcode; 2 placed
/// items with one box; 3 a table of a header row and a repeated row, of two cells each.
/// </summary>
public sealed class EditCommandsTests
{
	private static readonly ElementPath Content = ElementPath.Root(DesignPart.Content);

	[Fact]
	public void GivenTheDocumentChosenWhenAnElementIsInsertedThenItGoesLastInTheContent()
	{
		// Arrange
		DesignDocument document = SampleDocuments.Containers();
		TextElement text = SampleDocuments.Text("New");

		// Act
		EditResult result = EditCommands.Insert(document, OutlineTarget.Document, text);

		// Assert
		Assert.Equal(OutlineTarget.Element(EditCommandsTests.Content.Child(4)), result.Selection);
		Assert.Same(text, result.Document.Get(EditCommandsTests.Content.Child(4)));
		Assert.Same(document.Header, result.Document.Header);
	}

	[Fact]
	public void GivenAnElementInAListChosenWhenOneIsInsertedThenItGoesAfterIt()
	{
		// Arrange
		DesignDocument document = SampleDocuments.Containers();

		// Act
		EditResult result = EditCommands.Insert(document, OutlineTarget.Element(EditCommandsTests.Content.Child(0)), SampleDocuments.Text("New"));

		// Assert
		Assert.Equal(OutlineTarget.Element(EditCommandsTests.Content.Child(1)), result.Selection);
		Assert.IsType<RowElement>(result.Document.Get(EditCommandsTests.Content.Child(2)));
	}

	[Fact]
	public void GivenAnElementInNoListChosenWhenOneIsInsertedThenTheTwoArePutInAColumn()
	{
		// Arrange
		DesignDocument document = SampleDocuments.Containers();
		ElementPath header = ElementPath.Root(DesignPart.Header);
		ElementPath cell = EditCommandsTests.Content.Child(3).Child(2);

		// Act
		EditResult inHeader = EditCommands.Insert(document, OutlineTarget.Element(header), SampleDocuments.Text("New"));
		EditResult inCell = EditCommands.Insert(document, OutlineTarget.Element(cell), SampleDocuments.Text("New"));

		// Assert
		ColumnElement column = Assert.IsType<ColumnElement>(inHeader.Document.Header);
		Assert.Same(document.Header, column.Children[0]);
		Assert.Equal(OutlineTarget.Element(header.Child(1)), inHeader.Selection);
		Assert.IsType<ColumnElement>(inCell.Document.Get(cell));
		Assert.Equal(OutlineTarget.Element(cell.Child(1)), inCell.Selection);
	}

	[Fact]
	public void GivenAnElementInAListWhenOneIsInsertedBeforeOrAfterItThenItGoesThereChosen()
	{
		// Arrange
		DesignDocument document = SampleDocuments.Containers();
		ElementPath row = EditCommandsTests.Content.Child(1);
		TextElement before = SampleDocuments.Text("Before");
		TextElement after = SampleDocuments.Text("After");

		// Act
		EditResult first = EditCommands.InsertAt(document, row, DropPosition.Before, before);
		EditResult second = EditCommands.InsertAt(document, row, DropPosition.After, after);

		// Assert
		Assert.Same(before, first.Document.Get(row));
		Assert.Equal(OutlineTarget.Element(row), first.Selection);
		Assert.IsType<RowElement>(first.Document.Get(EditCommandsTests.Content.Child(2)));
		Assert.Same(after, second.Document.Get(EditCommandsTests.Content.Child(2)));
		Assert.Equal(OutlineTarget.Element(EditCommandsTests.Content.Child(2)), second.Selection);
	}

	[Fact]
	public void GivenAListWhenOneIsInsertedIntoItThenItGoesLastAndANonListRefusesIt()
	{
		// Arrange
		DesignDocument document = SampleDocuments.Containers();
		TextElement text = SampleDocuments.Text("New");

		// Act
		EditResult result = EditCommands.InsertAt(document, EditCommandsTests.Content, DropPosition.Into, text);

		// Assert
		Assert.Same(text, result.Document.Get(EditCommandsTests.Content.Child(4)));
		Assert.Equal(OutlineTarget.Element(EditCommandsTests.Content.Child(4)), result.Selection);
		Assert.Throws<InvalidOperationException>(() => EditCommands.InsertAt(document, EditCommandsTests.Content.Child(0), DropPosition.Into, text));
	}

	[Fact]
	public void GivenAnElementInNoListWhenOneIsInsertedBeforeItThenTheTwoArePutInAColumnNewFirst()
	{
		// Arrange
		DesignDocument document = SampleDocuments.Containers();
		ElementPath header = ElementPath.Root(DesignPart.Header);
		TextElement text = SampleDocuments.Text("New");

		// Act
		EditResult result = EditCommands.InsertAt(document, header, DropPosition.Before, text);

		// Assert
		ColumnElement column = Assert.IsType<ColumnElement>(result.Document.Header);
		Assert.Same(text, column.Children[0]);
		Assert.Same(document.Header, column.Children[1]);
		Assert.Equal(OutlineTarget.Element(header.Child(0)), result.Selection);
	}

	[Fact]
	public void GivenARowAndPlacedItemsChosenWhenElementsAreInsertedThenTheyGoInAsItems()
	{
		// Arrange
		DesignDocument document = SampleDocuments.Containers();

		// Act
		EditResult row = EditCommands.Insert(document, OutlineTarget.Element(EditCommandsTests.Content.Child(1)), SampleDocuments.Text("New"));
		EditResult placed = EditCommands.Insert(document, OutlineTarget.Element(EditCommandsTests.Content.Child(2)), SampleDocuments.Text("New"));
		EditResult afterTable = EditCommands.Insert(document, OutlineTarget.TableRow(EditCommandsTests.Content.Child(3), TableSection.Body, 0), SampleDocuments.Text("New"));

		// Assert
		Assert.Equal(ItemWidth.Relative(1), ((RowElement)row.Document.Get(EditCommandsTests.Content.Child(1))).Items[2].Width);
		AbsoluteItem item = ((AbsoluteElement)placed.Document.Get(EditCommandsTests.Content.Child(2))).Items[1];
		Assert.Equal(Length.Zero, item.X);
		Assert.Equal(30, item.Width!.Value.Millimeters, 6);
		Assert.Equal(OutlineTarget.Element(EditCommandsTests.Content.Child(4)), afterTable.Selection);
	}

	[Fact]
	public void GivenAnElementInAListWhenDeletedThenTheNextIsChosenOrTheOneBefore()
	{
		// Arrange
		DesignDocument document = SampleDocuments.Containers();

		// Act
		EditResult first = EditCommands.Delete(document, EditCommandsTests.Content.Child(0));
		EditResult last = EditCommands.Delete(document, EditCommandsTests.Content.Child(3));

		// Assert
		Assert.Equal(3, ((ColumnElement)first.Document.Content).Children.Count);
		Assert.Equal(OutlineTarget.Element(EditCommandsTests.Content.Child(0)), first.Selection);
		Assert.Equal(OutlineTarget.Element(EditCommandsTests.Content.Child(2)), last.Selection);
	}

	[Fact]
	public void GivenTheContentOfADecorationWhenDeletedThenTheDecorationGoesWithIt()
	{
		// Arrange
		DesignDocument document = SampleDocuments.Containers();

		// Act
		EditResult result = EditCommands.Delete(document, EditCommandsTests.Content.Child(1).Child(1).Child(0));

		// Assert
		RowElement row = (RowElement)result.Document.Get(EditCommandsTests.Content.Child(1));
		Assert.Single(row.Items);
		Assert.Equal(OutlineTarget.Element(EditCommandsTests.Content.Child(1).Child(0)), result.Selection);
	}

	[Fact]
	public void GivenACellsContentAndThePartsWhenDeletedThenTheCellIsEmptiedTheContentEmptiedAndTheHeaderGone()
	{
		// Arrange
		DesignDocument document = SampleDocuments.Containers();
		ElementPath cell = EditCommandsTests.Content.Child(3).Child(1);

		// Act
		EditResult emptiedCell = EditCommands.Delete(document, cell);
		EditResult content = EditCommands.Delete(document, EditCommandsTests.Content);
		EditResult header = EditCommands.Delete(document, ElementPath.Root(DesignPart.Header));

		// Assert
		Assert.Empty(Assert.IsType<TextElement>(emptiedCell.Document.Get(cell)).Runs);
		Assert.Empty(Assert.IsType<ColumnElement>(content.Document.Content).Children);
		Assert.Null(header.Document.Header);
		Assert.Equal(OutlineTarget.Document, header.Selection);
	}

	[Fact]
	public void GivenAnElementWhenDuplicatedThenACopyFollowsItAndIsChosen()
	{
		// Arrange
		DesignDocument document = SampleDocuments.Containers();

		// Act
		EditResult result = EditCommands.Duplicate(document, EditCommandsTests.Content.Child(2));

		// Assert
		Assert.Equal(OutlineTarget.Element(EditCommandsTests.Content.Child(3)), result.Selection);
		Assert.NotSame(result.Document.Get(EditCommandsTests.Content.Child(2)), result.Document.Get(EditCommandsTests.Content.Child(3)));
		Assert.Equal(5, ((ColumnElement)result.Document.Content).Children.Count);
	}

	[Fact]
	public void GivenAnElementWhenMovedThenItIsTakenFromWhereItWasAndPutWhereItGoes()
	{
		// Arrange
		DesignDocument document = SampleDocuments.Containers();
		DocumentElement text = document.Get(EditCommandsTests.Content.Child(0));

		// Act
		EditResult toEnd = EditCommands.Move(document, EditCommandsTests.Content.Child(0), EditCommandsTests.Content, 4);
		EditResult intoRow = EditCommands.Move(document, EditCommandsTests.Content.Child(0), EditCommandsTests.Content.Child(1), 0);
		EditResult outOfPadding = EditCommands.Move(document, EditCommandsTests.Content.Child(1).Child(1).Child(0), EditCommandsTests.Content, 0);

		// Assert
		Assert.Equal(OutlineTarget.Element(EditCommandsTests.Content.Child(3)), toEnd.Selection);
		Assert.Equal(text, toEnd.Document.Get(EditCommandsTests.Content.Child(3)));
		Assert.Equal(OutlineTarget.Element(EditCommandsTests.Content.Child(0).Child(0)), intoRow.Selection);
		Assert.Equal(3, ((RowElement)intoRow.Document.Get(EditCommandsTests.Content.Child(0))).Items.Count);
		Assert.IsType<BarcodeElement>(outOfPadding.Document.Get(EditCommandsTests.Content.Child(0)));
		Assert.Single(((RowElement)outOfPadding.Document.Get(EditCommandsTests.Content.Child(2))).Items);
	}

	[Fact]
	public void GivenAnElementWhenCopiedIntoAListThenTheCopyIsPutThereChosenAndTheElementStays()
	{
		// Arrange
		DesignDocument document = SampleDocuments.Containers();
		DocumentElement text = document.Get(EditCommandsTests.Content.Child(0));

		// Act
		EditResult beside = EditCommands.CopyTo(document, EditCommandsTests.Content.Child(0), EditCommandsTests.Content, 1);
		EditResult intoRow = EditCommands.CopyTo(document, EditCommandsTests.Content.Child(0), EditCommandsTests.Content.Child(1), 2);

		void intoText()
		{
			_ = EditCommands.CopyTo(document, EditCommandsTests.Content.Child(1), EditCommandsTests.Content.Child(0), 0);
		}

		// Assert
		Assert.Equal(OutlineTarget.Element(EditCommandsTests.Content.Child(1)), beside.Selection);
		Assert.Same(text, beside.Document.Get(EditCommandsTests.Content.Child(0)));
		Assert.Equal(text, beside.Document.Get(EditCommandsTests.Content.Child(1)));
		Assert.NotSame(text, beside.Document.Get(EditCommandsTests.Content.Child(1)));
		Assert.Equal(5, ((ColumnElement)beside.Document.Content).Children.Count);
		Assert.Equal(OutlineTarget.Element(EditCommandsTests.Content.Child(1).Child(2)), intoRow.Selection);
		Assert.Equal(3, ((RowElement)intoRow.Document.Get(EditCommandsTests.Content.Child(1))).Items.Count);
		Assert.Throws<InvalidOperationException>(intoText);
	}

	[Fact]
	public void GivenAnElementWhenMovedIntoItselfOrUpAndDownThenItIsRefusedOrStepsAlong()
	{
		// Arrange
		DesignDocument document = SampleDocuments.Containers();

		// Act
		void intoItself()
		{
			_ = EditCommands.Move(document, EditCommandsTests.Content.Child(1), EditCommandsTests.Content.Child(1), 0);
		}

		EditResult down = EditCommands.MoveBy(document, EditCommandsTests.Content.Child(0), 1);
		EditResult up = EditCommands.MoveBy(document, EditCommandsTests.Content.Child(0), -1);

		// Assert
		Assert.Throws<InvalidOperationException>(intoItself);
		Assert.Equal(OutlineTarget.Element(EditCommandsTests.Content.Child(1)), down.Selection);
		Assert.IsType<TextElement>(down.Document.Get(EditCommandsTests.Content.Child(1)));
		Assert.Same(document, up.Document);
	}

	[Fact]
	public void GivenAnElementWhenWrappedAndUnwrappedThenItIsAsItWas()
	{
		// Arrange
		DesignDocument document = SampleDocuments.Containers();
		ElementPath path = EditCommandsTests.Content.Child(2);

		// Act
		EditResult wrapped = EditCommands.Wrap(document, path, WrapKind.Border);
		EditResult unwrapped = EditCommands.Unwrap(wrapped.Document, path);

		// Assert
		Assert.Same(document.Get(path), ((BorderElement)wrapped.Document.Get(path)).Content);
		Assert.Same(document.Get(path), unwrapped.Document.Get(path));
		Assert.Throws<InvalidOperationException>(() => EditCommands.Unwrap(document, path));
	}

	[Fact]
	public void GivenATableWhenRowsAndColumnsAreAddedAndTakenAwayThenEachRowFitsTheColumns()
	{
		// Arrange
		DesignDocument document = SampleDocuments.Containers();
		ElementPath table = EditCommandsTests.Content.Child(3);

		// Act
		EditResult row = EditCommands.InsertRow(document, table, TableSection.Body, 0);
		EditResult column = EditCommands.AddColumn(row.Document, table);
		EditResult narrower = EditCommands.RemoveColumn(column.Document, table);
		EditResult deleted = EditCommands.DeleteRow(document, table, TableSection.Body, 0);

		// Assert
		Assert.Equal(OutlineTarget.TableRow(table, TableSection.Body, 1), row.Selection);
		TableElement wide = (TableElement)column.Document.Get(table);
		Assert.Equal(3, wide.Columns.Count);
		Assert.All(wide.Header.Concat(wide.Rows), each => Assert.Equal(3, each.Cells.Count));
		TableElement narrow = (TableElement)narrower.Document.Get(table);
		Assert.All(narrow.Header.Concat(narrow.Rows), each => Assert.Equal(2, each.Cells.Count));
		Assert.Empty(((TableElement)deleted.Document.Get(table)).Rows);
		Assert.Equal(OutlineTarget.Element(table), deleted.Selection);
		narrower.Document.Validate(DesignPart.Content);
	}

	[Fact]
	public void GivenACellSpanningTheLastColumnWhenItIsRemovedThenTheCellSpansOneLess()
	{
		// Arrange
		ElementPath table = EditCommandsTests.Content.Child(0);
		DesignDocument document = SampleDocuments.Containers() with
		{
			Content = new ColumnElement
			{
				Children =
				[
					new TableElement
					{
						Columns = [ItemWidth.Relative(1), ItemWidth.Relative(1), ItemWidth.Relative(1)],
						Rows    =
						[
							new TableRow { Cells = [new TableCell { Content = SampleDocuments.Text("A") }, new TableCell { ColumnSpan = 2, Content = SampleDocuments.Text("B") }] },
						],
					},
				],
			},
		};

		// Act
		EditResult result = EditCommands.RemoveColumn(document, table);
		EditResult again = EditCommands.RemoveColumn(result.Document, table);

		// Assert
		TableRow row = ((TableElement)result.Document.Get(table)).Rows[0];
		Assert.Equal(1, row.Cells[1].ColumnSpan);
		Assert.Single(((TableElement)again.Document.Get(table)).Rows[0].Cells);
		Assert.Throws<InvalidOperationException>(() => EditCommands.RemoveColumn(again.Document, table));
	}

	[Fact]
	public void GivenPlacedItemsSizesAndColumnsWhenDraggedThenTheyTakeTheNewPlaceAndSize()
	{
		// Arrange
		DesignDocument document = SampleDocuments.Containers();
		ElementPath box = EditCommandsTests.Content.Child(2).Child(0);
		ElementPath table = EditCommandsTests.Content.Child(3);

		// Act
		EditResult placed = EditCommands.PlaceItem(document, box, Length.FromMillimeters(12), Length.FromMillimeters(-3));
		EditResult sized = EditCommands.SizeItem(placed.Document, box, Length.FromMillimeters(40), Length.FromMillimeters(0.2));
		EditResult edge = EditCommands.MoveColumnEdge(document, table, [300, 100], 0, -100);

		// Assert
		AbsoluteItem item = ((AbsoluteElement)sized.Document.Get(box.Parent())).Items[0];
		Assert.Equal(12, item.X.Millimeters, 6);
		Assert.Equal(Length.Zero, item.Y);
		Assert.Equal(40, item.Width!.Value.Millimeters, 6);
		Assert.Equal(1, item.Height!.Value.Millimeters, 6);
		Assert.Equal([ItemWidth.Relative(2), ItemWidth.Relative(2)], ((TableElement)edge.Document.Get(table)).Columns);
		Assert.Throws<InvalidOperationException>(() => EditCommands.PlaceItem(document, EditCommandsTests.Content.Child(0), Length.Zero, Length.Zero));
	}

	[Fact]
	public void GivenASizeAndNoFooterWhenResizedAndAFooterAddedThenBothChange()
	{
		// Arrange
		ElementPath size = EditCommandsTests.Content.Child(0);
		DesignDocument document = SampleDocuments.Containers() with
		{
			Content = new ColumnElement { Children = [new SizeElement { Width = Length.FromMillimeters(20), Content = SampleDocuments.Text("A") }] },
		};

		// Act
		EditResult resized = EditCommands.Resize(document, size, null, Length.FromMillimeters(15));
		EditResult footer = EditCommands.AddPart(document, DesignPart.Footer);

		// Assert
		SizeElement result = (SizeElement)resized.Document.Get(size);
		Assert.Equal(20, result.Width!.Value.Millimeters, 6);
		Assert.Equal(15, result.Height!.Value.Millimeters, 6);
		Assert.IsType<ColumnElement>(footer.Document.Footer);
		Assert.Throws<InvalidOperationException>(() => EditCommands.AddPart(footer.Document, DesignPart.Footer));
	}

	[Theory]
	[MemberData(nameof(Kinds))]
	public void GivenEachKindWhenInsertedThenTheDocumentCanPrint(string name)
	{
		NewElementKind kind = Enum.Parse<NewElementKind>(name);
		// Arrange
		DesignDocument document = SampleDocuments.Containers();

		// Act
		EditResult result = EditCommands.Insert(document, OutlineTarget.Document, NewElements.Make(kind));

		// Assert
		result.Document.Validate(DesignPart.Content);
		Assert.Equal(1, Designer.Canvas.CanvasLayout.LayOut(result.Document).Pages.Count - (kind == NewElementKind.PageBreak ? 1 : 0));
	}

	[Theory]
	[MemberData(nameof(Wraps))]
	public void GivenEachDecorationWhenAnElementIsWrappedThenTheDocumentCanPrint(string name)
	{
		WrapKind kind = Enum.Parse<WrapKind>(name);
		// Arrange
		DesignDocument document = SampleDocuments.Containers();

		// Act
		EditResult result = EditCommands.Wrap(document, EditCommandsTests.Content.Child(0), kind);

		// Assert
		result.Document.Validate(DesignPart.Content);
		Assert.Single(Designer.Canvas.CanvasLayout.LayOut(result.Document).Pages);
	}

	// The kinds are internal, so they're passed by name
	public static TheoryData<string> Kinds()
	{
		return new TheoryData<string>(Enum.GetNames<NewElementKind>());
	}

	public static TheoryData<string> Wraps()
	{
		return new TheoryData<string>(Enum.GetNames<WrapKind>());
	}
}
