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
		Assert.IsType<PanelElement>(result.Document.Get(EditCommandsTests.Content.Child(2)));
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
		PanelElement column = Assert.IsType<PanelElement>(inHeader.Document.Header);
		Assert.Same(document.Header, column.Children()[0]);
		Assert.Equal(OutlineTarget.Element(header.Child(1)), inHeader.Selection);
		Assert.IsType<PanelElement>(inCell.Document.Get(cell));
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
		Assert.IsType<PanelElement>(first.Document.Get(EditCommandsTests.Content.Child(2)));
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
		PanelElement column = Assert.IsType<PanelElement>(result.Document.Header);
		Assert.Same(text, column.Children()[0]);
		Assert.Same(document.Header, column.Children()[1]);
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
		// A row's new item, put after the barcode's fixed width with no share beside it, fits its content
		Assert.Equal(ItemWidth.Auto(), ((PanelElement)row.Document.Get(EditCommandsTests.Content.Child(1))).Items[2].Width);
		PanelItem item = ((PanelElement)placed.Document.Get(EditCommandsTests.Content.Child(2))).Items[1];
		Assert.Equal(Length.Zero, item.X);
		Assert.Equal(30, item.Width!.Value.FixedWidth.Millimeters, 6);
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
		Assert.Equal(3, ((PanelElement)first.Document.Content).Children().Count);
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
		PanelElement row = (PanelElement)result.Document.Get(EditCommandsTests.Content.Child(1));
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
		Assert.Empty(Assert.IsType<PanelElement>(content.Document.Content).Children());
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
		Assert.Equal(5, ((PanelElement)result.Document.Content).Children().Count);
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
		EditResult outOfRow = EditCommands.Move(document, EditCommandsTests.Content.Child(1).Child(1).Child(0), EditCommandsTests.Content, 0);

		// Assert
		Assert.Equal(OutlineTarget.Element(EditCommandsTests.Content.Child(3)), toEnd.Selection);
		Assert.Equal(text, toEnd.Document.Get(EditCommandsTests.Content.Child(3)));
		Assert.Equal(OutlineTarget.Element(EditCommandsTests.Content.Child(0).Child(0)), intoRow.Selection);
		Assert.Equal(3, ((PanelElement)intoRow.Document.Get(EditCommandsTests.Content.Child(0))).Items.Count);

		// The barcode goes with its padding, and the row item's fixed 40 mm with them, in a size element; the barcode
		// stays chosen inside them
		SizeElement size = Assert.IsType<SizeElement>(outOfRow.Document.Get(EditCommandsTests.Content.Child(0)));
		Assert.Equal(40, size.Width!.Value.Millimeters, 6);
		Assert.IsType<BarcodeElement>(Assert.IsType<PaddingElement>(size.Content).Content);
		Assert.Equal(OutlineTarget.Element(EditCommandsTests.Content.Child(0).Child(0).Child(0)), outOfRow.Selection);
		Assert.Single(((PanelElement)outOfRow.Document.Get(EditCommandsTests.Content.Child(2))).Items);
	}

	[Fact]
	public void GivenAnElementWithNoSizeWhenSizedThenItsWrappedInOneAndATakenAwaySizeGoesWithItsLast()
	{
		// Arrange
		DesignDocument document = SampleDocuments.Containers();
		ElementPath text = EditCommandsTests.Content.Child(0);

		// Act
		EditResult wide = EditCommands.SizeAround(document, text, Length.FromMillimeters(50), null);
		EditResult tall = EditCommands.SizeAround(wide.Document, text.Child(0), null, Length.FromMillimeters(20));
		EditResult noWidth = EditCommands.Unsize(tall.Document, text.Child(0), width: true, height: false);
		EditResult none = EditCommands.Unsize(noWidth.Document, text.Child(0), width: false, height: true);

		// Assert
		Assert.Equal(OutlineTarget.Element(text.Child(0)), wide.Selection);
		SizeElement sized = Assert.IsType<SizeElement>(tall.Document.Get(text));
		Assert.Equal(50, sized.Width!.Value.Millimeters, 6);
		Assert.Equal(20, sized.Height!.Value.Millimeters, 6);
		Assert.Equal(OutlineTarget.Element(text.Child(0)), tall.Selection);
		SizeElement kept = Assert.IsType<SizeElement>(noWidth.Document.Get(text));
		Assert.Null(kept.Width);
		Assert.NotNull(kept.Height);
		Assert.IsType<TextElement>(none.Document.Get(text));
		Assert.Equal(OutlineTarget.Element(text), none.Selection);
	}

	[Fact]
	public void GivenASizeAroundDecorationsWhenAskedThenItSizesWhatsInsideAndTakingItAwayKeepsTheRest()
	{
		// Arrange: a size around padding around the text
		DesignDocument document = Decorate.In(SampleDocuments.Containers(), EditCommandsTests.Content.Child(0), Decorate.Padding);
		document = EditCommands.SizeAround(document, EditCommandsTests.Content.Child(0), Length.FromMillimeters(60), null).Document;
		ElementPath text = EditCommandsTests.Content.Child(0).Child(0).Child(0);

		// Act
		ElementPath? sizedBy = EditCommands.SizedBy(document, text);
		ElementPath? row = EditCommands.SizedBy(document, EditCommandsTests.Content.Child(1));
		EditResult resized = EditCommands.SizeAround(document, text, Length.FromMillimeters(70), null);
		EditResult unsized = EditCommands.Unsize(document, text, width: true, height: true);

		// Assert
		Assert.Equal(EditCommandsTests.Content.Child(0), sizedBy);
		Assert.Null(row);
		Assert.Equal(70, ((SizeElement)resized.Document.Get(EditCommandsTests.Content.Child(0))).Width!.Value.Millimeters, 6);
		Assert.Equal(OutlineTarget.Element(text), resized.Selection);
		Assert.IsType<PaddingElement>(unsized.Document.Get(EditCommandsTests.Content.Child(0)));
		Assert.Equal(OutlineTarget.Element(EditCommandsTests.Content.Child(0).Child(0)), unsized.Selection);
		Assert.IsType<TextElement>(unsized.Document.Get(EditCommandsTests.Content.Child(0).Child(0)));
	}

	[Fact]
	public void GivenARowsItemEdgesWhenMovedThenEachItemKeepsItsKindOfWidth()
	{
		// Arrange: two shares, a fixed width and an automatic one
		PanelElement row = new PanelElement
		{
			Mode = PanelMode.StackHorizontally,
			Items =
			[
				new PanelItem { Width = ItemWidth.Relative(1), Content = SampleDocuments.Text("A") },
				new PanelItem { Width = ItemWidth.Relative(1), Content = SampleDocuments.Text("B") },
				new PanelItem { Width = ItemWidth.Fixed(Length.FromPoints(85)), Content = SampleDocuments.Text("C") },
				new PanelItem { Width = ItemWidth.Auto(), Content = SampleDocuments.Text("D") },
			],
		};
		DesignDocument document = EditCommands.InsertInto(SampleDocuments.Containers(), EditCommandsTests.Content, 0, row).Document;
		ElementPath path = EditCommandsTests.Content.Child(0);
		double[] widths = [100, 100, 85, 50];

		// Act
		EditResult shares = EditCommands.MoveItemEdge(document, path, widths, 0, 20);
		EditResult shareAndFixed = EditCommands.MoveItemEdge(document, path, widths, 1, 10);
		EditResult fixedAndAuto = EditCommands.MoveItemEdge(document, path, widths, 2, -5);
		EditResult tooFar = EditCommands.MoveItemEdge(document, path, widths, 0, 500);

		// Assert
		IReadOnlyList<PanelItem> items(EditResult result)
		{
			return ((PanelElement)result.Document.Get(path)).Items;
		}

		Assert.Equal(OutlineTarget.Element(path), shares.Selection);
		Assert.Equal(ItemWidth.Relative(1.2), items(shares)[0].Width);
		Assert.Equal(ItemWidth.Relative(0.8), items(shares)[1].Width);
		Assert.Equal(ItemWidth.Relative(1.1), items(shareAndFixed)[1].Width);
		Assert.Equal(Math.Round(Length.FromPoints(75).Millimeters, 1), items(shareAndFixed)[2].Width!.Value.FixedWidth.Millimeters, 6);
		Assert.Equal(Math.Round(Length.FromPoints(80).Millimeters, 1), items(fixedAndAuto)[2].Width!.Value.FixedWidth.Millimeters, 6);
		Assert.Equal(ItemSizing.Fixed, items(fixedAndAuto)[3].Width!.Value.Sizing);
		Assert.Equal(Math.Round(Length.FromPoints(55).Millimeters, 1), items(fixedAndAuto)[3].Width!.Value.FixedWidth.Millimeters, 6);
		Assert.Equal(Math.Round(2 * (Length.FromMillimeters(1).Points + 0.5) / 200, 3), items(tooFar)[1].Width!.Value.Share, 3);
		Assert.Throws<InvalidOperationException>(() => EditCommands.MoveItemEdge(document, EditCommandsTests.Content.Child(1), [10], 0, 5));
	}

	[Fact]
	public void GivenARowWhenItsHeightIsSetThenItsTheLeastItHasAndTakingItAwayClearsIt()
	{
		// Arrange
		DesignDocument document = SampleDocuments.Containers();
		ElementPath row = EditCommandsTests.Content.Child(1);

		// Act
		EditResult tall = EditCommands.SizeAround(document, row, null, Length.FromMillimeters(25), least: true);
		EditResult again = EditCommands.SizeAround(tall.Document, row.Child(0), null, Length.FromMillimeters(30), least: true);
		EditResult none = EditCommands.Unsize(again.Document, row.Child(0), width: false, height: true);

		// Assert
		SizeElement size = Assert.IsType<SizeElement>(again.Document.Get(row));
		Assert.Null(size.Height);
		Assert.Equal(30, size.MinHeight!.Value.Millimeters, 6);
		Assert.IsType<PanelElement>(size.Content);
		Assert.IsType<PanelElement>(none.Document.Get(row));
	}

	[Fact]
	public void GivenARowItemWhenMovedToAnotherRowOrPlaceInItsOwnThenItKeepsItsWidth()
	{
		// Arrange: a second row after the first
		DesignDocument document = SampleDocuments.Containers();
		document = EditCommands.CopyTo(document, EditCommandsTests.Content.Child(1), EditCommandsTests.Content, 2).Document;
		ElementPath barcode = EditCommandsTests.Content.Child(1).Child(1).Child(0);

		// Act
		EditResult moved = EditCommands.Move(document, barcode, EditCommandsTests.Content.Child(2), 0);
		EditResult copied = EditCommands.CopyTo(document, barcode, EditCommandsTests.Content.Child(1), 0);

		// Assert
		PanelItem first = ((PanelElement)moved.Document.Get(EditCommandsTests.Content.Child(2))).Items[0];
		Assert.Equal(ItemWidth.Fixed(Length.FromMillimeters(40)), first.Width);
		Assert.IsType<PaddingElement>(first.Content);
		Assert.Equal(OutlineTarget.Element(EditCommandsTests.Content.Child(2).Child(0).Child(0)), moved.Selection);
		Assert.Equal(ItemWidth.Fixed(Length.FromMillimeters(40)), ((PanelElement)copied.Document.Get(EditCommandsTests.Content.Child(1))).Items[0].Width);
		Assert.Equal(3, ((PanelElement)copied.Document.Get(EditCommandsTests.Content.Child(1))).Items.Count);
	}

	[Fact]
	public void GivenAnImageInItsSizeWhenMovedThenTheSizeGoesWithItAndAPartsTopCantMove()
	{
		// Arrange: an image the toolbox made, 40 mm wide, after the text
		DesignDocument document = EditCommands.InsertInto(SampleDocuments.Containers(), EditCommandsTests.Content, 1, NewElements.Make(NewElementKind.Image)).Document;
		ElementPath image = EditCommandsTests.Content.Child(1).Child(0);
		DesignDocument boxedHeader = document with { Header = new PaddingElement { Content = SampleDocuments.Text("Header") } };

		// Act
		EditResult moved = EditCommands.Move(document, image, EditCommandsTests.Content, 5);

		// Assert
		SizeElement size = Assert.IsType<SizeElement>(moved.Document.Get(EditCommandsTests.Content.Child(4)));
		Assert.IsType<ImageElement>(size.Content);
		Assert.Equal(OutlineTarget.Element(EditCommandsTests.Content.Child(4).Child(0)), moved.Selection);
		Assert.Equal(ElementPath.Root(DesignPart.Header), EditCommands.Wrapped(boxedHeader, ElementPath.Root(DesignPart.Header).Child(0)));
		Assert.Throws<InvalidOperationException>(() => EditCommands.Move(boxedHeader, ElementPath.Root(DesignPart.Header).Child(0), EditCommandsTests.Content, 0));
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
		Assert.Equal(5, ((PanelElement)beside.Document.Content).Children().Count);
		Assert.Equal(OutlineTarget.Element(EditCommandsTests.Content.Child(1).Child(2)), intoRow.Selection);
		Assert.Equal(3, ((PanelElement)intoRow.Document.Get(EditCommandsTests.Content.Child(1))).Items.Count);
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
	public void GivenATableWhenRowsAndColumnsAreAddedAndTakenAwayThenEachRowFitsTheColumns()
	{
		// Arrange
		DesignDocument document = SampleDocuments.Containers();
		ElementPath table = EditCommandsTests.Content.Child(3);

		// Act
		EditResult row = TableEdits.InsertRow(document, table, TableSection.Body, 1);
		EditResult column = TableEdits.InsertColumn(row.Document, table, 2, 1);
		EditResult narrower = TableEdits.DeleteColumn(column.Document, table, 2);
		EditResult deleted = TableEdits.DeleteRow(document, table, TableSection.Body, 0);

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
			Content = PanelElement.Stacked(
			[
				new TableElement
				{
					Columns = [TableColumn.Relative(1), TableColumn.Relative(1), TableColumn.Relative(1)],
					Rows    =
					[
						new TableRow { Cells = [new TableCell { Content = SampleDocuments.Text("A") }, new TableCell { ColumnSpan = 2, Content = SampleDocuments.Text("B") }] },
					],
				},
			]),
		};

		// Act
		EditResult result = TableEdits.DeleteColumn(document, table, 2);
		EditResult again = TableEdits.DeleteColumn(result.Document, table, 1);

		// Assert
		TableRow row = ((TableElement)result.Document.Get(table)).Rows[0];
		Assert.Equal(1, row.Cells[1].ColumnSpan);
		Assert.Single(((TableElement)again.Document.Get(table)).Rows[0].Cells);
		Assert.Throws<InvalidOperationException>(() => TableEdits.DeleteColumn(again.Document, table, 0));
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
		PanelItem item = ((PanelElement)sized.Document.Get(box.Parent())).Items[0];
		Assert.Equal(12, item.X!.Value.Millimeters, 6);
		Assert.Equal(Length.Zero, item.Y);
		Assert.Equal(40, item.Width!.Value.FixedWidth.Millimeters, 6);
		Assert.Equal(1, item.Height!.Value.Millimeters, 6);
		Assert.Equal([ItemWidth.Relative(2), ItemWidth.Relative(2)], ((TableElement)edge.Document.Get(table)).Columns.Select(column => column.Width));
		Assert.Throws<InvalidOperationException>(() => EditCommands.PlaceItem(document, EditCommandsTests.Content.Child(0), Length.Zero, Length.Zero));
	}

	[Fact]
	public void GivenASizeAndNoFooterWhenResizedAndAFooterAddedThenBothChange()
	{
		// Arrange
		ElementPath size = EditCommandsTests.Content.Child(0);
		DesignDocument document = SampleDocuments.Containers() with
		{
			Content = PanelElement.Stacked([new SizeElement { Width = Length.FromMillimeters(20), Content = SampleDocuments.Text("A") }]),
		};

		// Act
		EditResult resized = EditCommands.Resize(document, size, null, Length.FromMillimeters(15));
		EditResult footer = EditCommands.AddPart(document, DesignPart.Footer);

		// Assert
		SizeElement result = (SizeElement)resized.Document.Get(size);
		Assert.Equal(20, result.Width!.Value.Millimeters, 6);
		Assert.Equal(15, result.Height!.Value.Millimeters, 6);
		TextElement numbers = Assert.IsType<TextElement>(Assert.Single(Assert.IsType<PanelElement>(footer.Document.Footer).Children()));
		Assert.Equal("Page {{$page}} of {{$pages}}", TextRuns.Format(numbers.Runs));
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
	[MemberData(nameof(Slots))]
	public void GivenEachDecorationWhenItsGivenToAnElementThenTheDocumentCanPrint(string name)
	{
		DecorationSlot slot = Enum.Parse<DecorationSlot>(name);
		// Arrange
		DesignDocument document = SampleDocuments.Containers();
		DecorationElement decoration = slot switch
		{
			DecorationSlot.ShowOnce     => new ShowOnceElement { Content = Decorations.Nothing },
			DecorationSlot.KeepTogether => new KeepTogetherElement { Content = Decorations.Nothing },
			DecorationSlot.Align        => new AlignElement { Horizontal = HorizontalAlignment.Center, Content = Decorations.Nothing },
			DecorationSlot.Size         => new SizeElement { Width = Length.FromMillimeters(50), Content = Decorations.Nothing },
			DecorationSlot.Border       => Decorate.Border(Decorations.Nothing),
			DecorationSlot.Background   => new BackgroundElement { Color = Color.White, Content = Decorations.Nothing },
			DecorationSlot.TextStyle    => new DefaultTextStyleElement { Style = document.DefaultTextStyle, Content = Decorations.Nothing },
			_                           => Decorate.Padding(Decorations.Nothing),
		};

		// Act
		EditResult result = Decorations.Set(document, EditCommandsTests.Content.Child(0), slot, _ => decoration);

		// Assert
		result.Document.Validate(DesignPart.Content);
		Assert.Single(Designer.Canvas.CanvasLayout.LayOut(result.Document).Pages);
	}

	// The kinds are internal, so they're passed by name
	public static TheoryData<string> Kinds()
	{
		return new TheoryData<string>(Enum.GetNames<NewElementKind>());
	}

	public static TheoryData<string> Slots()
	{
		return new TheoryData<string>(Enum.GetNames<DecorationSlot>());
	}
}
