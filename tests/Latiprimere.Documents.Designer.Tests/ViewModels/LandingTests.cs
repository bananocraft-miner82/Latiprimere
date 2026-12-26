using Latiprimere.Documents.Designer.Canvas;
using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Designer.Tests.Builders;
using Latiprimere.Documents.Designer.ViewModels;
using Latiprimere.Documents.Elements;
using Xunit;

namespace Latiprimere.Documents.Designer.Tests.ViewModels;

/// <summary>
/// Elements dragged into and out of a panel with absolute positioning, and moved there from the keyboard, without a
/// window (ADR 0081 as amended on 2026-12-26, step 4).
/// </summary>
public sealed class LandingTests
{
	private static readonly ElementPath Content = ElementPath.Root(DesignPart.Content);

	/// <summary>The panel, 60 mm tall, with a box at 10, 10, 20 by 10 mm, and a text at 60, 40, 40 mm wide.</summary>
	private static readonly ElementPath Panel = LandingTests.Content.Child(1).Child(0);

	private static readonly ElementPath Title = LandingTests.Content.Child(0);
	private static readonly ElementPath PlacedBox = LandingTests.Panel.Child(0);
	private static readonly ElementPath Below = LandingTests.Content.Child(2);
	private static readonly ElementPath SizedBox = LandingTests.Content.Child(3).Child(0);
	private static readonly ElementPath Row = LandingTests.Content.Child(4);

	[Fact]
	public async Task GivenTextWhenDroppedInThePanelThenItLandsThereAsWideAsItsWords()
	{
		// Arrange
		DocumentDesignerViewModel designer = await LandingTests.Designer();
		ElementBox panel = LandingTests.BoxOf(designer, LandingTests.Panel);

		// Act: held 1 mm right and down of its top left
		CanvasDropTarget? target = LandingTests.Drag(designer, LandingTests.Title, LandingTests.At(panel, 71.3, 21.4), grab: 1, snap: false).Target;
		designer.Canvas.ReorderSelected(target!, copy: false);

		// Assert: the panel is first now
		PanelElement placed = (PanelElement)designer.Document.Get(LandingTests.Content.Child(0).Child(0));
		PanelItem item = placed.Items[2];
		Assert.Equal(CanvasDropKind.At, target!.Kind);
		Assert.Equal((70.3, 20.4), (Math.Round(item.X!.Value.Millimeters, 3), Math.Round(item.Y!.Value.Millimeters, 3)));
		Assert.Equal(ItemSizing.Auto, item.Width!.Value.Sizing);
		Assert.Null(item.Height);
		Assert.InRange(target.Landing!.Boxes[0].Width, 5, 60);
		Assert.Equal(4, ((PanelElement)designer.Document.Content).Items.Count);
		Assert.Equal([LandingTests.Content.Child(0).Child(0).Child(2)], designer.ChosenElements);
		designer.UndoCommand.Execute(null);
		Assert.Equal(5, ((PanelElement)designer.Document.Content).Items.Count);
		Assert.False(designer.UndoCommand.CanExecute(null));
	}

	[Fact]
	public async Task GivenASizedElementWhenDroppedInThePanelThenItsSizeIsTheItems()
	{
		// Arrange
		DocumentDesignerViewModel designer = await LandingTests.Designer();
		ElementBox panel = LandingTests.BoxOf(designer, LandingTests.Panel);

		// Act
		CanvasDropTarget? target = LandingTests.Drag(designer, LandingTests.SizedBox, LandingTests.At(panel, 81, 31), grab: 1, snap: false).Target;
		designer.Canvas.ReorderSelected(target!, copy: false);

		// Assert
		PanelItem item = ((PanelElement)designer.Document.Get(LandingTests.Panel)).Items[2];
		Assert.IsType<BoxElement>(item.Content);
		Assert.Equal("80,30 30x8", LandingTests.Describe(item));
	}

	[Fact]
	public async Task GivenAnElementWhenDraggedOverThePanelThenItSnapsWithGuideLinesThatShowWhereItWillLand()
	{
		// Arrange
		DocumentDesignerViewModel designer = await LandingTests.Designer();
		ElementBox panel = LandingTests.BoxOf(designer, LandingTests.Panel);

		// Act: 0.6 mm from the box's left
		CanvasDropTarget? target = LandingTests.Drag(designer, LandingTests.SizedBox, LandingTests.At(panel, 11.6, 31), grab: 1, snap: true).Target;
		(double X, double Y, double Width, double Height) shown = target!.Landing!.Boxes[0];
		designer.Canvas.ReorderSelected(target, copy: false);

		// Assert
		SnapGuide guide = Assert.Single(target.Landing.Guides, line => line.IsUpright);
		Assert.Equal(panel.X + Length.FromMillimeters(10).Points, guide.At, 3);
		Assert.Equal(guide.At, shown.X, 3);
		Assert.Equal("10,30 30x8", LandingTests.Describe(((PanelElement)designer.Document.Get(LandingTests.Panel)).Items[2]));
	}

	[Fact]
	public async Task GivenRightAlignedTextWhenHeldByItsWordsAndDroppedThenTheyStayUnderThePointer()
	{
		// Arrange
		DocumentDesignerViewModel designer = await LandingTests.Designer();
		designer.Edit(document => new EditResult(document.With(LandingTests.Below, SampleDocuments.Text("Right") with { Alignment = TextAlignment.Right }), OutlineTarget.Element(LandingTests.Below)));
		await designer.Canvas.RedrawAsync(TimeSpan.Zero);
		ElementBox panel = LandingTests.BoxOf(designer, LandingTests.Panel);
		ElementBox text = LandingTests.BoxOf(designer, LandingTests.Below);

		// Act: held a millimetre from its right
		designer.Choose(LandingTests.Below);
		(double x, double y) = LandingTests.At(panel, 90, 30);
		CanvasDropTarget? target = designer.Canvas.DropAt(0, x, y, copying: false, edge: 2, (0, text.X + text.Width - Length.FromMillimeters(1).Points, text.Y + 2), snap: false).Target;

		// Assert
		PlacedBox place = Assert.Single(target!.Landing!.Places)!.Value;
		Assert.Equal(91, place.Right, 1);
	}

	[Fact]
	public async Task GivenAPlacedItemWhenDraggedOutThenItGoesWhereTheLineShowsWithItsSize()
	{
		// Arrange
		DocumentDesignerViewModel designer = await LandingTests.Designer();
		ElementBox below = LandingTests.BoxOf(designer, LandingTests.Below);

		// Act
		CanvasDropTarget? target = LandingTests.Drag(designer, LandingTests.PlacedBox, (below.X + 5, below.Y + (below.Height * 0.9)), grab: 1, snap: true).Target;
		designer.Canvas.ReorderSelected(target!, copy: false);

		// Assert
		SizeElement size = Assert.IsType<SizeElement>(designer.Document.Get(LandingTests.Content.Child(3)));
		Assert.Equal((LandingTests.Content, 3, CanvasDropKind.Between), (target!.Into, target.Index, target.Kind));
		Assert.IsType<BoxElement>(size.Content);
		Assert.Equal((20, 10), (Math.Round(size.Width!.Value.Millimeters, 3), Math.Round(size.Height!.Value.Millimeters, 3)));
		Assert.Single(((PanelElement)designer.Document.Get(LandingTests.Panel)).Items);
		Assert.Equal([LandingTests.Content.Child(3).Child(0)], designer.ChosenElements);
	}

	[Fact]
	public async Task GivenAPlacedItemWhenDraggedIntoARowThenItsWidthIsTheSlots()
	{
		// Arrange
		DocumentDesignerViewModel designer = await LandingTests.Designer();
		ElementBox second = LandingTests.BoxOf(designer, LandingTests.Row.Child(1));

		// Act
		CanvasDropTarget? target = LandingTests.Drag(designer, LandingTests.PlacedBox, (second.X + (second.Width * 0.4), second.Y + (second.Height / 2)), grab: 1, snap: true).Target;
		designer.Canvas.ReorderSelected(target!, copy: false);

		// Assert
		PanelItem item = ((PanelElement)designer.Document.Get(LandingTests.Row)).Items[1];
		Assert.Equal(20, item.Width!.Value.FixedWidth.Millimeters, 3);
		Assert.Equal(10, Assert.IsType<SizeElement>(item.Content).Height!.Value.Millimeters, 3);
	}

	[Fact]
	public async Task GivenAPlacedItemAsWideAsWhereItGoesWhenDraggedOutThenItFillsIt()
	{
		// Arrange: the placed text as wide as the page's content
		DocumentDesignerViewModel designer = await LandingTests.Designer();
		double whole = Length.FromPoints(LandingTests.BoxOf(designer, LandingTests.Content).Width).Millimeters;
		ElementPath text = LandingTests.Panel.Child(1);
		designer.Edit(document => EditCommands.PlaceItem(EditCommands.SizeItem(document, text, Length.FromMillimeters(Math.Round(whole, 1)), null).Document, text, Length.Zero, Length.FromMillimeters(30)));
		await designer.Canvas.RedrawAsync(TimeSpan.Zero);
		ElementBox below = LandingTests.BoxOf(designer, LandingTests.Below);

		// Act
		CanvasDropTarget? target = LandingTests.Drag(designer, text, (below.X + 5, below.Y + (below.Height * 0.9)), grab: 1, snap: true).Target;
		designer.Canvas.ReorderSelected(target!, copy: false);

		// Assert
		Assert.IsType<TextElement>(designer.Document.Get(LandingTests.Content.Child(3)));
	}

	[Fact]
	public async Task GivenAPlacedAndAStackedElementWhenDraggedIntoTheStackThenBothGoThere()
	{
		// Arrange
		DocumentDesignerViewModel designer = await LandingTests.Designer();
		designer.ChooseAll([LandingTests.PlacedBox, LandingTests.Below], add: false);
		ElementBox row = LandingTests.BoxOf(designer, LandingTests.Row);

		// Act
		CanvasDropTarget? target = designer.Canvas.DropAt(0, row.X + 5, row.Y + row.Height - 0.2, copying: false, edge: 2).Target;
		designer.Canvas.ReorderSelected(target!, copy: false);

		// Assert: in the document's order, in one step
		PanelElement content = (PanelElement)designer.Document.Content;
		Assert.IsType<SizeElement>(content.Items[^2].Content);
		Assert.IsType<TextElement>(content.Items[^1].Content);
		Assert.Equal(2, designer.ChosenElements.Count);
		designer.UndoCommand.Execute(null);
		Assert.False(designer.UndoCommand.CanExecute(null));
	}

	[Fact]
	public async Task GivenAPlacedAndAStackedElementWhenDraggedIntoThePanelThenTheyKeepTheirPlacesAmongEachOther()
	{
		// Arrange
		DocumentDesignerViewModel designer = await LandingTests.Designer();
		ElementBox panel = LandingTests.BoxOf(designer, LandingTests.Panel);
		ElementBox placed = LandingTests.BoxOf(designer, LandingTests.PlacedBox);
		ElementBox sized = LandingTests.BoxOf(designer, LandingTests.SizedBox);
		designer.ChooseAll([LandingTests.PlacedBox, LandingTests.SizedBox], add: false);

		// Act: dragged 5 mm right by the box, though the other is the one chosen last
		CanvasDropTarget? target = designer.Canvas.DropAt(0, placed.X + 2 + Length.FromMillimeters(5).Points, placed.Y + 2, copying: false, edge: 2, (0, placed.X + 2, placed.Y + 2), snap: false).Target;
		designer.Canvas.ReorderSelected(target!, copy: false);

		// Assert: the box keeps its place in the order, and the other comes last
		IReadOnlyList<PanelItem> items = ((PanelElement)designer.Document.Get(LandingTests.Panel)).Items;
		Assert.Equal(3, items.Count);
		Assert.Equal("15,10 20x10", LandingTests.Describe(items[0]));
		Assert.Equal(15 + Length.FromPoints(sized.X - placed.X).Millimeters, items[2].X!.Value.Millimeters, 0.11);
		Assert.Equal(10 + Length.FromPoints(sized.Y - placed.Y).Millimeters, items[2].Y!.Value.Millimeters, 0.11);
		Assert.True(panel.Height > 0);
	}

	[Fact]
	public async Task GivenAPlacedItemWhenDraggedWithCtrlInItsPanelThenACopyLandsThere()
	{
		// Arrange
		DocumentDesignerViewModel designer = await LandingTests.Designer();
		ElementBox panel = LandingTests.BoxOf(designer, LandingTests.Panel);

		// Act
		CanvasDropTarget? target = LandingTests.Drag(designer, LandingTests.PlacedBox, LandingTests.At(panel, 101, 21), grab: 1, snap: false, copying: true).Target;
		designer.Canvas.ReorderSelected(target!, copy: true);

		// Assert
		IReadOnlyList<PanelItem> items = ((PanelElement)designer.Document.Get(LandingTests.Panel)).Items;
		Assert.Equal("10,10 20x10", LandingTests.Describe(items[0]));
		Assert.Equal("100,20 20x10", LandingTests.Describe(items[2]));
	}

	[Fact]
	public async Task GivenAPlacedItemWhenDraggedThenItStaysInItsPanelUntilThePointerLeavesIt()
	{
		// Arrange
		DocumentDesignerViewModel designer = await LandingTests.Designer();
		ElementBox panel = LandingTests.BoxOf(designer, LandingTests.Panel);
		ElementBox below = LandingTests.BoxOf(designer, LandingTests.Below);
		designer.Choose(LandingTests.PlacedBox);

		// Act and assert: by its edge it still stays, and in the page's margin
		Assert.True(designer.Canvas.StaysInPanel(0, panel.X + 5, panel.Y + 0.5));
		Assert.True(designer.Canvas.StaysInPanel(0, 1, panel.Y + 5));
		Assert.False(designer.Canvas.StaysInPanel(0, below.X + 5, below.Y + 5));
	}

	[Theory]
	[InlineData(15, true)]
	[InlineData(25, false)]
	public async Task GivenAPanelAsTallAsItsItemsWhenOneIsDraggedBelowItThenItStaysForALittleWay(double below, bool stays)
	{
		// Arrange: with nothing after it
		DesignDocument document = LandingTests.Document() with { Content = PanelElement.Stacked([SampleDocuments.Text("Title"), LandingTests.Placed()]) };
		DocumentDesignerViewModel designer = await LandingTests.Designer(document);
		ElementBox panel = LandingTests.BoxOf(designer, LandingTests.Content.Child(1));

		// Act
		designer.Choose(LandingTests.Content.Child(1).Child(0));
		bool stayed = designer.Canvas.StaysInPanel(0, panel.X + 20, panel.Y + panel.Height + Length.FromMillimeters(below).Points);

		// Assert
		Assert.Equal(stays, stayed);
	}

	[Fact]
	public async Task GivenWhatCantBePlacedWhenDraggedOverThePanelThenItSaysWhy()
	{
		// Arrange: a table that goes on over the page, which a placed item can't
		TableElement table = new TableElement
		{
			Columns = [TableColumn.Relative(1)],
			Rows    = Enumerable.Range(0, 120).Select(_ => new TableRow { Cells = [new TableCell { Content = SampleDocuments.Text("Line") }] }).ToList()
		};

		DesignDocument document = LandingTests.Document() with { Content = PanelElement.Stacked([SampleDocuments.Text("Title"), LandingTests.Placed(), table]) };
		DocumentDesignerViewModel designer = await LandingTests.Designer(document);
		ElementBox panel = LandingTests.BoxOf(designer, LandingTests.Content.Child(1));

		// Act
		(CanvasDropTarget? target, string? why) = LandingTests.Drag(designer, LandingTests.Below, LandingTests.At(panel, 80, 30), grab: 1, snap: true);

		// Assert
		Assert.Null(target);
		Assert.NotNull(why);
	}

	[Fact]
	public async Task GivenThePanelItselfWhenDraggedOverItselfThenItGoesNowhereInIt()
	{
		// Arrange
		DocumentDesignerViewModel designer = await LandingTests.Designer();
		ElementBox panel = LandingTests.BoxOf(designer, LandingTests.Panel);

		// Act
		(CanvasDropTarget? target, string? why) = LandingTests.Drag(designer, LandingTests.Panel, LandingTests.At(panel, 90, 30), grab: 1, snap: true);

		// Assert
		Assert.Null(target);
		Assert.Equal(DesignerStrings.DropAlreadyThere, why);
	}

	[Fact]
	public async Task GivenWhatFillsThePanelWhenDraggedThenItStaysFillingItOrGoesOut()
	{
		// Arrange
		DocumentDesignerViewModel designer = await LandingTests.Designer();
		PanelElement whole = (PanelElement)designer.Document.Get(LandingTests.Panel);
		PanelItem fill = new PanelItem { Fill = true, Content = new EllipseElement { Stroke = Color.Black } };
		designer.Edit(document => new EditResult(document.With(LandingTests.Panel, whole with { Items = [fill, .. whole.Items] }), OutlineTarget.Element(LandingTests.PlacedBox)));
		await designer.Canvas.RedrawAsync(TimeSpan.Zero);
		ElementBox panel = LandingTests.BoxOf(designer, LandingTests.Panel);
		ElementBox below = LandingTests.BoxOf(designer, LandingTests.Below);

		// Act
		(CanvasDropTarget? inside, string? why) = LandingTests.Drag(designer, LandingTests.PlacedBox, LandingTests.At(panel, 90, 30), grab: 1, snap: true);
		CanvasDropTarget? outside = LandingTests.Drag(designer, LandingTests.PlacedBox, (below.X + 5, below.Y + (below.Height * 0.9)), grab: 1, snap: true).Target;

		// Assert
		Assert.Null(inside);
		Assert.Equal(DesignerStrings.DropAlreadyThere, why);
		Assert.Equal((LandingTests.Content, 3), (outside!.Into, outside.Index));
	}

	[Fact]
	public async Task GivenAPlacedItemWhenMovedByKeyboardThenItCanGoInTheStack()
	{
		// Arrange
		DocumentDesignerViewModel designer = await LandingTests.Designer();
		designer.Choose(LandingTests.PlacedBox);

		// Act
		bool started = designer.StartPlacing(null);
		designer.StepPlacingTo(last: false);
		bool put = designer.FinishPlacing();

		// Assert
		Assert.True(started && put);
		Assert.Equal(20, Assert.IsType<SizeElement>(designer.Document.Get(LandingTests.Title)).Width!.Value.Millimeters, 3);
	}

	[Fact]
	public async Task GivenAnElementWhenMovedByKeyboardIntoThePanelThenItGoesAtItsTopLeftWithItsSize()
	{
		// Arrange: the sized box is after the panel, so one step back from the first place after it, and on to the panel's
		DocumentDesignerViewModel designer = await LandingTests.Designer();
		designer.Choose(LandingTests.SizedBox);
		designer.StartPlacing(null);
		designer.StepPlacingTo(last: false);

		// Act: the stack's first place, after the title, then the panel's
		designer.StepPlacing(2);
		string? said = designer.Canvas.Status;
		bool put = designer.FinishPlacing();

		// Assert
		Assert.True(put);
		Assert.Contains(DesignerStrings.DropPanelAbsolute, said, StringComparison.Ordinal);
		Assert.Equal("0,0 30x8", LandingTests.Describe(((PanelElement)designer.Document.Get(LandingTests.Panel)).Items[2]));
	}

	private static (CanvasDropTarget? Target, string? Why) Drag(DocumentDesignerViewModel designer, ElementPath path, (double X, double Y) to, double grab, bool snap, bool copying = false)
	{
		// Held as far right and down of its top left, in millimetres
		ElementBox box = LandingTests.BoxOf(designer, path);
		double held = Length.FromMillimeters(grab).Points;
		designer.Choose(path);

		return designer.Canvas.DropAt(0, to.X, to.Y, copying, edge: 2, (0, box.X + held, box.Y + held), snap);
	}

	private static (double X, double Y) At(ElementBox panel, double x, double y)
	{
		return (panel.X + Length.FromMillimeters(x).Points, panel.Y + Length.FromMillimeters(y).Points);
	}

	private static ElementBox BoxOf(DocumentDesignerViewModel designer, ElementPath path)
	{
		return designer.Canvas.Pages[0].Boxes.First(box => box.Path.Equals(path));
	}

	private static string Describe(PanelItem item)
	{
		return FormattableString.Invariant($"{item.X!.Value.Millimeters:0.##},{item.Y!.Value.Millimeters:0.##} {item.Width!.Value.FixedWidth.Millimeters:0.##}x{item.Height!.Value.Millimeters:0.##}");
	}

	private static async Task<DocumentDesignerViewModel> Designer(DesignDocument? document = null)
	{
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(document ?? LandingTests.Document(), TimeSpan.Zero);
		await designer.Canvas.RedrawAsync(TimeSpan.Zero);

		return designer;
	}

	private static PanelElement Placed()
	{
		return new PanelElement
		{
			Mode  = PanelMode.Absolute,
			Items =
			[
				new PanelItem { X = Length.FromMillimeters(10), Y = Length.FromMillimeters(10), Width = ItemWidth.Fixed(Length.FromMillimeters(20)), Height = Length.FromMillimeters(10), Content = new BoxElement { Stroke = Color.Black } },
				new PanelItem { X = Length.FromMillimeters(60), Y = Length.FromMillimeters(40), Width = ItemWidth.Fixed(Length.FromMillimeters(40)), Content = SampleDocuments.Text("Placed") }
			]
		};
	}

	private static DesignDocument Document()
	{
		return new DesignDocument
		{
			Page    = PageSettings.For(MediaSize.A4),
			Content = PanelElement.Stacked(
			[
				SampleDocuments.Text("Title"),
				new SizeElement { Height = Length.FromMillimeters(60), Content = LandingTests.Placed() },
				SampleDocuments.Text("Below"),
				new SizeElement { Width = Length.FromMillimeters(30), Height = Length.FromMillimeters(8), Content = new BoxElement { Stroke = Color.Black } },
				new PanelElement { Mode = PanelMode.StackHorizontally, Items = [new PanelItem { Content = SampleDocuments.Text("Left") }, new PanelItem { Content = SampleDocuments.Text("Right") }] }
			])
		};
	}
}
