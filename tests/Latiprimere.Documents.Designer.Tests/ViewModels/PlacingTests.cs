using Latiprimere.Documents.Designer.Canvas;
using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Designer.Tests.Builders;
using Latiprimere.Documents.Designer.ViewModels;
using Latiprimere.Documents.Elements;
using Xunit;

namespace Latiprimere.Documents.Designer.Tests.ViewModels;

/// <summary>
/// Placing elements through the designer's view model (ADR 0081, D7 as amended on 2026-12-18, and D12): from the
/// keyboard, new or moved; dropped on the pages, into placed items snapped or not; dropped on the outline, beside an
/// element that isn't in a list; and a tile picked up and put down.
/// </summary>
/// <remarks>
/// The sample's content is a column of: 0 text; 1 a row of text and a padded barcode; 2 placed items; 3 a table.
/// </remarks>
public sealed class PlacingTests
{
	/// <summary>The content's column.</summary>
	private static readonly ElementPath Content = ElementPath.Root(DesignPart.Content);

	[Fact]
	public void GivenTextChosenWhenABarcodeIsPlacedByKeyboardThenTheArrowsChooseWhereAndEnterPutsItThere()
	{
		// Arrange
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(SampleDocuments.Containers());
		designer.Choose(PlacingTests.Content.Child(0));
		int placed = 0;
		designer.NewElementPlaced += (sender, e) => placed++;

		// Act
		bool started = designer.StartPlacing(NewElementKind.Barcode);
		string? first = designer.Canvas.Status;
		designer.StepPlacing(1);
		string? second = designer.Canvas.Status;
		bool finished = designer.FinishPlacing();

		// Assert: it starts after the text, and one step on is the row's first place
		Assert.True(started);
		Assert.StartsWith(DesignerStrings.FormatPlacingNew(DesignerStrings.ElementBarcode, string.Empty)[..10], first, StringComparison.Ordinal);
		Assert.Contains("2 of 13", first, StringComparison.Ordinal);
		Assert.Contains("3 of 13", second, StringComparison.Ordinal);
		Assert.True(finished);
		Assert.False(designer.IsPlacing);
		Assert.IsType<BarcodeElement>(designer.Document.Get(PlacingTests.Content.Child(1).Child(0)));
		Assert.Equal(OutlineTarget.Element(PlacingTests.Content.Child(1).Child(0)), designer.SelectedNode!.Target);
		Assert.Equal(1, placed);
		Assert.Null(designer.Canvas.Pending);
	}

	[Fact]
	public void GivenARowChosenWhenMovedByKeyboardThenItGoesToThePlaceChosenInOneStepToUndo()
	{
		// Arrange
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(SampleDocuments.Containers());
		designer.Choose(PlacingTests.Content.Child(1));

		// Act
		bool can = designer.MoveToCommand.CanExecute(null);
		designer.MoveToCommand.Execute(null);
		designer.StepPlacingTo(last: true);
		designer.FinishPlacing();
		DocumentElement last = ((PanelElement)designer.Document.Content).Children()[^1];
		designer.UndoCommand.Execute(null);

		// Assert
		Assert.True(can);
		Assert.IsType<PanelElement>(last);
		Assert.IsType<PanelElement>(((PanelElement)designer.Document.Content).Children()[1]);
	}

	[Fact]
	public void GivenAnImageInItsSizeWhenMovedByKeyboardThenItsSizeGoesWithItAndItStaysChosen()
	{
		// Arrange: an image the toolbox made, after the text
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(SampleDocuments.Containers());
		designer.Choose(PlacingTests.Content.Child(0));
		designer.InsertNew(NewElementKind.Image);
		ElementPath image = PlacingTests.Content.Child(1).Child(0);
		designer.Choose(image);

		// Act
		CanvasHandles handles = designer.HandlesOf(image);
		designer.StartPlacing(null);
		designer.StepPlacingTo(last: true);
		designer.FinishPlacing();

		// Assert
		Assert.True(handles.HasFlag(CanvasHandles.Reorder));
		SizeElement size = Assert.IsType<SizeElement>(((PanelElement)designer.Document.Content).Children()[^1]);
		Assert.IsType<ImageElement>(size.Content);
		Assert.Equal(40, size.Width!.Value.Millimeters, 6);
		Assert.Equal(OutlineTarget.Element(PlacingTests.Content.Child(4).Child(0)), designer.SelectedNode!.Target);
	}

	[Fact]
	public void GivenElementsWhoseDecorationsReachAPartsTopOrAPlacedItemWhenAskedThenTheyCantBeDragged()
	{
		// Arrange: the header padded, and the placed box given a border
		DesignDocument document = SampleDocuments.Containers() with { Header = new PaddingElement { Content = SampleDocuments.Text("Header") } };
		document = Decorate.In(document, PlacingTests.Content.Child(2).Child(0), Decorate.Border);
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(document);

		// Act
		CanvasHandles header = designer.HandlesOf(ElementPath.Root(DesignPart.Header).Child(0));
		CanvasHandles bordered = designer.HandlesOf(PlacingTests.Content.Child(2).Child(0).Child(0));

		// Assert
		Assert.False(header.HasFlag(CanvasHandles.Reorder));
		Assert.False(bordered.HasFlag(CanvasHandles.Reorder));
	}

	[Fact]
	public void GivenElementsWhenAskedForTheirHandlesThenAnyButAPartsTopOrAPageBreakSizes()
	{
		// Arrange: a page break after the text
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(SampleDocuments.Containers());
		designer.Choose(PlacingTests.Content.Child(0));
		designer.InsertNew(NewElementKind.PageBreak);
		CanvasHandles sizes = CanvasHandles.Width | CanvasHandles.Height;

		// Act
		CanvasHandles text = designer.HandlesOf(PlacingTests.Content.Child(0));
		CanvasHandles pageBreak = designer.HandlesOf(PlacingTests.Content.Child(1));
		CanvasHandles content = designer.HandlesOf(PlacingTests.Content);
		CanvasHandles table = designer.HandlesOf(PlacingTests.Content.Child(4));

		// Assert
		Assert.Equal(sizes | CanvasHandles.Reorder, text);
		Assert.Equal(CanvasHandles.Reorder, pageBreak);
		Assert.Equal(CanvasHandles.None, content);
		Assert.Equal(sizes | CanvasHandles.Columns | CanvasHandles.Reorder, table);
	}

	[Fact]
	public void GivenAnElementWhenSizedThroughTheDesignerThenItsSizeIsMadeAndTakenAwayAgain()
	{
		// Arrange
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(SampleDocuments.Containers());
		ElementPath text = PlacingTests.Content.Child(0);

		// Act
		designer.Size(text, Length.FromMillimeters(45.2).Points, null, snap: true);
		ElementPath sizedBy = designer.SizedBy(text.Child(0));
		DocumentElement sized = designer.Document.Get(text);
		designer.Unsize(text.Child(0), width: true, height: true);

		// Assert
		Assert.Equal(text, sizedBy);
		Assert.Equal(45, Assert.IsType<SizeElement>(sized).Width!.Value.Millimeters, 6);
		Assert.IsType<TextElement>(designer.Document.Get(text));
		Assert.Equal(PlacingTests.Content.Child(2).Child(0), designer.SizedBy(PlacingTests.Content.Child(2).Child(0)));
	}

	[Fact]
	public void GivenAnEditOnThePagesWhenItWouldNotLayOutThenItsRefusedOnTheStatusLineUnlessItAlreadyDidnt()
	{
		// Arrange: the image in its row item, 40 mm wide
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(Editing.WidthLimitsTests.RowWithImage());
		ElementPath image = PlacingTests.Content.Child(0).Child(1).Child(0);
		DesignDocument before = designer.Document;

		// Act: wider than the page
		designer.Size(image, Length.FromMillimeters(500).Points, null, snap: true);
		DesignDocument refused = designer.Document;
		string? said = designer.Canvas.Status;
		string? error = designer.EditError;

		// A document that already doesn't lay out can still be edited, to put it right
		DocumentDesignerViewModel broken = new DocumentDesignerViewModel(EditCommands.SizeAround(SampleDocuments.Containers(), PlacingTests.Content.Child(0), Length.FromMillimeters(500), null).Document);
		DesignDocument brokenBefore = broken.Document;
		broken.Size(PlacingTests.Content.Child(1), null, Length.FromMillimeters(20).Points, snap: true);

		// Assert
		Assert.Same(before, refused);
		Assert.Null(error);
		Assert.False(string.IsNullOrEmpty(said));
		Assert.NotSame(brokenBefore, broken.Document);
	}

	[Fact]
	public void GivenImagesWhenAskedForTheirHandlesThenOnlyAFitInsideOneWithAPictureIsSizedInProportion()
	{
		// Arrange: fit inside, covering, and fit inside with no picture
		DesignDocument document = SampleDocuments.Containers();

		foreach (ImageElement image in new[] { new ImageElement { Image = SampleImages.Wide() }, new ImageElement { Image = SampleImages.Wide(), Fit = ImageFit.Cover }, new ImageElement { ImagePlaceholder = Placeholder.For("Logo", null, null) } })
		{
			document = EditCommands.InsertInto(document, PlacingTests.Content, 0, image).Document;
		}

		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(document);

		// Act
		CanvasHandles placeholder = designer.HandlesOf(PlacingTests.Content.Child(0));
		CanvasHandles cover = designer.HandlesOf(PlacingTests.Content.Child(1));
		CanvasHandles inside = designer.HandlesOf(PlacingTests.Content.Child(2));

		// Assert
		Assert.False(placeholder.HasFlag(CanvasHandles.Proportional));
		Assert.False(cover.HasFlag(CanvasHandles.Proportional));
		Assert.True(inside.HasFlag(CanvasHandles.Proportional | CanvasHandles.Width | CanvasHandles.Height));
	}

	[Fact]
	public void GivenAFitInsideImageWithAWidthAndHeightWhenSizedThenItKeepsOnlyAWidthPlacedOrNot()
	{
		// Arrange: an image in a size 40 by 30 mm, which leaves white space, and one placed 20 by 10 mm
		ImageElement image = new ImageElement { Image = SampleImages.Wide() };
		DesignDocument document = EditCommands.InsertInto(SampleDocuments.Containers(), PlacingTests.Content, 0, new SizeElement { Width = Length.FromMillimeters(40), Height = Length.FromMillimeters(30), Content = image }).Document;
		ElementPath placed = PlacingTests.Content.Child(3).Child(0);
		document = document.With(placed, new ImageElement { Image = SampleImages.Wide() });
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(document);

		// Act
		designer.Size(PlacingTests.Content.Child(0).Child(0), Length.FromMillimeters(60).Points, Length.FromMillimeters(25).Points, snap: true);
		designer.Size(placed, Length.FromMillimeters(30).Points, Length.FromMillimeters(15).Points, snap: false);

		// Assert
		SizeElement size = Assert.IsType<SizeElement>(designer.Document.Get(PlacingTests.Content.Child(0)));
		Assert.Equal(60, size.Width!.Value.Millimeters, 6);
		Assert.Null(size.Height);
		PanelItem item = ((PanelElement)designer.Document.Get(placed.Parent())).Items[0];
		Assert.NotNull(item.Width);
		Assert.Null(item.Height);
	}

	[Fact]
	public void GivenAPlacedItemWhenSizedFromItsLeftAndTopThenItMovesAndSnapsItsNearEdges()
	{
		// Arrange: the sample's box placed at 5, 10 mm, 20 by 10 mm
		DesignDocument document = SampleDocuments.Containers();
		ElementPath placed = PlacingTests.Content.Child(2).Child(0);
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(document);

		// Act: 3.3 mm wider and taller, its left and top 3.3 mm out, snapping to the grid
		Length by = Length.FromMillimeters(3.3);
		designer.Size(placed, Length.FromMillimeters(23.3).Points, Length.FromMillimeters(13.3).Points, snap: true, -by.Points, -by.Points);

		// Assert: the left and top snap; the right and bottom stay put
		PanelItem item = ((PanelElement)designer.Document.Get(placed.Parent())).Items[0];
		Assert.NotEqual(1.7, item.X!.Value.Millimeters, 6);
		Assert.InRange(item.X!.Value.Millimeters, 1.7 - Snapping.Grid, 1.7 + Snapping.Grid);
		Assert.Equal(25, item.X!.Value.Millimeters + item.Width!.Value.FixedWidth.Millimeters, 6);
		Assert.Equal(20, item.Y!.Value.Millimeters + item.Height!.Value.Millimeters, 6);
	}

	[Fact]
	public void GivenElementsWhenAskedWhatStaysPutThenPlacedItemsKeepTheirOppositeEdgeAndOthersTheirAlignment()
	{
		// Arrange: the sample's text, centred and at the bottom, and its placed box
		DesignDocument document = SampleDocuments.Containers();
		document = Alignments.SetAcross(document, PlacingTests.Content.Child(0), ElementAlignment.Centre).Document;
		document = Alignments.SetDown(document, PlacingTests.Content.Child(0).Child(0), VerticalAlignment.Bottom).Document;
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(document);

		// Act
		designer.Choose(PlacingTests.Content.Child(0).Child(0));
		(double X, double Y) text = designer.Canvas.SelectedAnchor(fromLeft: true, fromTop: true);
		designer.Choose(PlacingTests.Content.Child(2).Child(0));
		(double X, double Y) placed = designer.Canvas.SelectedAnchor(fromLeft: true, fromTop: false);

		// Assert
		Assert.Equal((0.5, 1), text);
		Assert.Equal((1, 0), placed);
	}

	[Fact]
	public void GivenPlacingUnderWayWhenStoppedThenNothingChanges()
	{
		// Arrange
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(SampleDocuments.Containers());
		DesignDocument before = designer.Document;
		designer.StartPlacing(NewElementKind.Text);

		// Act
		designer.CancelPlacing();

		// Assert
		Assert.Same(before, designer.Document);
		Assert.False(designer.IsPlacing);
		Assert.Equal(DesignerStrings.PlacingStopped, designer.Canvas.Status);
		Assert.False(designer.FinishPlacing());
	}

	[Theory]
	[InlineData(null)]
	[InlineData(new[] { 2, 0 })]
	public void GivenAPartsTopElementOrAPlacedItemChosenWhenMovedByKeyboardThenItCant(int[]? indexes)
	{
		// Arrange
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(SampleDocuments.Containers());
		designer.Choose(new ElementPath(DesignPart.Content, [.. indexes ?? []]));

		// Act and assert
		Assert.False(designer.MoveToCommand.CanExecute(null));
		Assert.False(designer.StartPlacing(null));
	}

	[Theory]
	[InlineData(true, 10, 5)]
	[InlineData(false, 10.2, 5.3)]
	public async Task GivenPlacedItemsWhenANewElementIsDroppedInThemThenItIsPutWhereDroppedSnappedUnlessAltIsHeld(bool snap, double x, double y)
	{
		// Arrange
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(SampleDocuments.Containers(), TimeSpan.Zero);
		await designer.Canvas.RedrawAsync(TimeSpan.Zero);
		ElementPath absolute = PlacingTests.Content.Child(2);
		ElementBox items = designer.Canvas.Pages[0].Boxes.First(box => box.Path.Equals(absolute));
		double across = items.X + Length.FromMillimeters(10.2).Points;
		double down = items.Y + Length.FromMillimeters(5.3).Points;
		CanvasDropTarget target = new CanvasDropTarget(0, absolute, 1, items, across, down, across, down, CanvasDropKind.At);

		// Act
		bool placed = designer.PlaceNew(NewElementKind.Ellipse, target, snap);

		// Assert
		PanelItem item = ((PanelElement)designer.Document.Get(absolute)).Items[1];
		Assert.True(placed);
		Assert.Equal(x, item.X!.Value.Millimeters, 6);
		Assert.Equal(y, item.Y!.Value.Millimeters, 6);

		// The size it comes in is the item's
		Assert.IsType<EllipseElement>(item.Content);
		Assert.Equal(30, item.Width!.Value.FixedWidth.Millimeters, 6);
		Assert.Equal(15, item.Height!.Value.Millimeters, 6);
		Assert.Equal(DesignerStrings.FormatPlaced(DesignerStrings.ElementEllipse), designer.Canvas.Status);
	}

	[Fact]
	public async Task GivenTheCanvasWhenANewElementIsDroppedOnTheHeaderThenItSaysWhyNot()
	{
		// Arrange
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(SampleDocuments.Containers(), TimeSpan.Zero);
		await designer.Canvas.RedrawAsync(TimeSpan.Zero);
		ElementBox header = designer.Canvas.Pages[0].Boxes.First(box => box.Path.Equals(ElementPath.Root(DesignPart.Header)));
		ElementBox text = designer.Canvas.Pages[0].Boxes.First(box => box.Path.Equals(PlacingTests.Content.Child(0)));

		// Act
		(CanvasDropTarget? none, string? why) = designer.Canvas.NewDropAt(NewElementKind.Text, 0, header.X + 1, header.Y + 1, edge: 1);
		(CanvasDropTarget? after, string? fine) = designer.Canvas.NewDropAt(NewElementKind.Text, 0, text.X + 1, text.Y + (text.Height * 0.8), edge: 1);

		// Assert
		Assert.Null(none);
		Assert.Equal(DesignerStrings.FormatDropOneElement(DesignerStrings.DropPartHeader), why);
		Assert.Equal((PlacingTests.Content, 1), (after!.Into, after.Index));
		Assert.Null(fine);
	}

	[Fact]
	public void GivenATableCellsTextInTheOutlineWhenANewElementIsDroppedBeforeItThenTheTwoArePutInAColumn()
	{
		// Arrange
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(SampleDocuments.Containers());
		ElementPath cell = PlacingTests.Content.Child(3).Child(0);
		designer.Choose(cell);
		OutlineNodeViewModel node = designer.SelectedNode!;

		// Act
		(bool can, string? words) = designer.NewDropOnOutline(NewElementKind.Barcode, node, DropPosition.Before);
		(bool into, _) = designer.NewDropOnOutline(NewElementKind.Barcode, node, DropPosition.Into);
		bool placed = designer.PlaceNewOnOutline(NewElementKind.Barcode, node, DropPosition.Before);

		// Assert
		Assert.True(can);
		Assert.Equal(DesignerStrings.FormatDropWrapBefore(DesignerStrings.FormatDropLabel(DesignerStrings.ElementText, "Item")), words);
		Assert.False(into);
		Assert.True(placed);
		PanelElement column = Assert.IsType<PanelElement>(designer.Document.Get(cell));
		Assert.IsType<BarcodeElement>(column.Children()[0]);
	}

	[Fact]
	public void GivenATileWhenPickedUpAndPutDownThenTheCanvasKnowsAndTheStatusLineSays()
	{
		// Arrange
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(SampleDocuments.Containers());
		ToolboxTileViewModel box = designer.Toolbox.AllTiles.First(tile => tile.Kind == NewElementKind.Box);

		// Act
		designer.PickUp(box);
		(NewElementKind? held, bool marked, string? status) = (designer.Canvas.Held, box.IsHeld, designer.Canvas.Status);
		designer.Canvas.PutDown();

		// Assert
		Assert.Equal(NewElementKind.Box, held);
		Assert.True(marked);
		Assert.Equal(DesignerStrings.FormatDropHolding(DesignerStrings.ElementBox), status);
		Assert.Null(designer.Canvas.Held);
		Assert.False(box.IsHeld);
		Assert.Null(designer.Canvas.Status);
	}
}
