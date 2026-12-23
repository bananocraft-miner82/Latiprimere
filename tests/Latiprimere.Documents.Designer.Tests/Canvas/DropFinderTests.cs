using Latiprimere.Documents.Designer.Canvas;
using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Tests.Builders;
using Latiprimere.Documents.Elements;
using Xunit;

namespace Latiprimere.Documents.Designer.Tests.Canvas;

/// <summary>
/// Where a drop on the canvas goes in the tree (ADR 0081, D7 as amended on 2026-12-18): before or after an element of
/// a column or a row, along it, or beside the column or row itself near its edge; never into placed items, a table or
/// the element dragged.
/// </summary>
/// <remarks>
/// The sample's content is a column of: 0 text; 1 a row of text and a padded barcode; 2 placed items; 3 a table.
/// </remarks>
public sealed class DropFinderTests
{
	/// <summary>The content's column.</summary>
	private static readonly ElementPath Content = ElementPath.Root(DesignPart.Content);

	[Fact]
	public void GivenAColumnWhenAPointIsInTheTopOrBottomHalfOfAnElementThenItGoesBeforeOrAfterItWithALineAcross()
	{
		// Arrange
		DesignDocument design = SampleDocuments.Containers();
		IReadOnlyList<CanvasPage> pages = CanvasLayout.LayOut(design).Pages;
		ElementBox text = DropFinderTests.Box(pages, DropFinderTests.Content.Child(0));
		ElementBox row = DropFinderTests.Box(pages, DropFinderTests.Content.Child(1));
		ElementBox column = DropFinderTests.Box(pages, DropFinderTests.Content);

		// Act
		CanvasDropTarget? before = DropFinder.Find(design, pages, 0, text.X + 5, text.Y + (text.Height * 0.3), null, copying: false, edge: 1);
		CanvasDropTarget? after = DropFinder.Find(design, pages, 0, text.X + 5, text.Y + (text.Height * 0.7), null, copying: false, edge: 1);

		// Assert
		Assert.Equal((DropFinderTests.Content, 0), (before!.Into, before.Index));
		Assert.Equal(text.Y, before.Y1, 6);
		Assert.Equal((DropFinderTests.Content, 1), (after!.Into, after.Index));
		Assert.Equal((text.Y + text.Height + row.Y) / 2, after.Y1, 6);
		Assert.False(after.IsUpright);
		Assert.Equal(column.X, after.X1, 6);
		Assert.Equal(column.X + column.Width, after.X2, 6);
		Assert.Equal(DropFinderTests.Content, after.Container.Path);
	}

	[Fact]
	public void GivenARowWhenAPointIsInTheLeftOrRightHalfOfAnItemThenItGoesBeforeOrAfterItWithAnUprightLine()
	{
		// Arrange
		DesignDocument design = SampleDocuments.Containers();
		IReadOnlyList<CanvasPage> pages = CanvasLayout.LayOut(design).Pages;
		ElementPath rowPath = DropFinderTests.Content.Child(1);
		ElementBox left = DropFinderTests.Box(pages, rowPath.Child(0));
		ElementBox right = DropFinderTests.Box(pages, rowPath.Child(1));
		ElementBox row = DropFinderTests.Box(pages, rowPath);
		double middle = row.Y + (row.Height / 2);

		// Act
		CanvasDropTarget? first = DropFinder.Find(design, pages, 0, left.X + (left.Width * 0.2), middle, null, copying: false, edge: 1);
		CanvasDropTarget? between = DropFinder.Find(design, pages, 0, left.X + (left.Width * 0.8), middle, null, copying: false, edge: 1);
		CanvasDropTarget? last = DropFinder.Find(design, pages, 0, right.X + (right.Width * 0.8), middle, null, copying: false, edge: 1);

		// Assert
		Assert.Equal((rowPath, 0), (first!.Into, first.Index));
		Assert.Equal((rowPath, 1), (between!.Into, between.Index));
		Assert.True(between.IsUpright);
		Assert.Equal((left.X + left.Width + right.X) / 2, between.X1, 6);
		Assert.Equal(row.Y, between.Y1, 6);
		Assert.Equal(row.Y + row.Height, between.Y2, 6);
		Assert.Equal((rowPath, 2), (last!.Into, last.Index));
	}

	[Fact]
	public void GivenARowWhenAPointIsNearItsTopOrBottomEdgeThenItGoesAboveOrBelowTheRowInItsColumn()
	{
		// Arrange
		DesignDocument design = SampleDocuments.Containers();
		IReadOnlyList<CanvasPage> pages = CanvasLayout.LayOut(design).Pages;
		ElementBox left = DropFinderTests.Box(pages, DropFinderTests.Content.Child(1).Child(0));
		ElementBox row = DropFinderTests.Box(pages, DropFinderTests.Content.Child(1));
		double x = left.X + (left.Width * 0.8);

		// Act
		CanvasDropTarget? above = DropFinder.Find(design, pages, 0, x, row.Y + 1, null, copying: false, edge: 3);
		CanvasDropTarget? below = DropFinder.Find(design, pages, 0, x, row.Y + row.Height - 1, null, copying: false, edge: 3);
		CanvasDropTarget? beside = DropFinder.Find(design, pages, 0, x, row.Y + (row.Height / 2), null, copying: false, edge: 3);

		// Assert
		Assert.Equal((DropFinderTests.Content, 1), (above!.Into, above.Index));
		Assert.Equal((DropFinderTests.Content, 2), (below!.Into, below.Index));
		Assert.Equal((DropFinderTests.Content.Child(1), 1), (beside!.Into, beside.Index));
	}

	[Fact]
	public void GivenPlacedItemsOrATableWhenAPointIsInThemThenItGoesBesideTheItemsAndIntoTheCell()
	{
		// Arrange
		DesignDocument design = SampleDocuments.Containers();
		IReadOnlyList<CanvasPage> pages = CanvasLayout.LayOut(design).Pages;
		ElementBox placed = DropFinderTests.Box(pages, DropFinderTests.Content.Child(2).Child(0));
		ElementBox table = DropFinderTests.Box(pages, DropFinderTests.Content.Child(3));

		// Act
		CanvasDropTarget? onPlaced = DropFinder.Find(design, pages, 0, placed.X + 2, placed.Y + 2, null, copying: false, edge: 1);
		CanvasDropTarget? onCell = DropFinder.Find(design, pages, 0, table.X + 5, table.Y + (table.Height * 0.8), null, copying: false, edge: 1);
		CanvasDropTarget? belowTable = DropFinder.Find(design, pages, 0, table.X + 5, table.Y + table.Height - 0.5, null, copying: false, edge: 1);

		// Assert
		Assert.Equal(DropFinderTests.Content, onPlaced!.Into);
		Assert.Equal((DropFinderTests.Content.Child(3), 2, CanvasDropKind.InCell), (onCell!.Into, onCell.Index, onCell.Kind));
		Assert.Equal((DropFinderTests.Content, 4), (belowTable!.Into, belowTable.Index));
	}

	[Fact]
	public void GivenAnElementDraggedWhenThePointIsOnItselfThenItCanOnlyBeCopiedBesideIt()
	{
		// Arrange
		DesignDocument design = SampleDocuments.Containers();
		IReadOnlyList<CanvasPage> pages = CanvasLayout.LayOut(design).Pages;
		ElementPath row = DropFinderTests.Content.Child(1);
		ElementBox left = DropFinderTests.Box(pages, row.Child(0));
		ElementBox rowBox = DropFinderTests.Box(pages, row);
		double y = rowBox.Y + (rowBox.Height * 0.7);

		// Act
		CanvasDropTarget? moved = DropFinder.Find(design, pages, 0, left.X + (left.Width * 0.8), y, row, copying: false, edge: 1);
		CanvasDropTarget? copied = DropFinder.Find(design, pages, 0, left.X + (left.Width * 0.8), y, row, copying: true, edge: 1);
		CanvasDropTarget? elsewhere = DropFinder.Find(design, pages, 0, left.X + (left.Width * 0.8), y, DropFinderTests.Content.Child(0), copying: false, edge: 1);

		// Assert — moving it into its own row, or next to itself, isn't a drop
		Assert.Null(moved);
		Assert.Equal((DropFinderTests.Content, 2), (copied!.Into, copied.Index));
		Assert.Equal((row, 1), (elsewhere!.Into, elsewhere.Index));
	}

	[Fact]
	public void GivenAnEmptyColumnWhenAPointIsOnItThenItGoesIntoIt()
	{
		// Arrange
		DesignDocument design = SampleDocuments.Containers() with { Content = new PanelElement() };
		IReadOnlyList<CanvasPage> pages = CanvasLayout.LayOut(design).Pages;
		ElementBox column = DropFinderTests.Box(pages, DropFinderTests.Content);

		// Act
		CanvasDropTarget? target = DropFinder.Find(design, pages, 0, column.X + 10, column.Y + 5, null, copying: false, edge: 1);

		// Assert
		Assert.Equal((DropFinderTests.Content, 0), (target!.Into, target.Index));
		Assert.Equal(column.Y, target.Y1, 6);
	}

	[Fact]
	public void GivenAColumnOverSeveralPagesWhenAPointIsOnALaterPageThenTheIndexIsTheElementsOwn()
	{
		// Arrange
		DesignDocument design = SampleDocuments.Containers() with
		{
			Content = PanelElement.Stacked(Enumerable.Range(1, 120).Select(number => (DocumentElement)SampleDocuments.Text("Line " + number)).ToList()),
		};
		IReadOnlyList<CanvasPage> pages = CanvasLayout.LayOut(design).Pages;
		ElementBox first = pages[1].Boxes
			.Where(box => box.Path.Part == DesignPart.Content && box.Path.Indexes.Length == 1)
			.OrderBy(box => box.Path.Indexes[0])
			.First();

		// Act
		CanvasDropTarget? target = DropFinder.Find(design, pages, 1, first.X + 5, first.Y + (first.Height * 0.7), null, copying: false, edge: 1);
		CanvasDropTarget? offPage = DropFinder.Find(design, pages, 7, first.X + 5, first.Y, null, copying: false, edge: 1);

		// Assert
		Assert.True(first.Path.Indexes[0] > 0);
		Assert.Equal(1, target!.Page);
		Assert.Equal(first.Path.Indexes[0] + 1, target.Index);
		Assert.Null(offPage);
	}

	[Fact]
	public void GivenAPointOffEveryElementWhenFoundThenThereIsNoDrop()
	{
		// Arrange
		DesignDocument design = SampleDocuments.Containers();
		IReadOnlyList<CanvasPage> pages = CanvasLayout.LayOut(design).Pages;

		// Act
		CanvasDropTarget? target = DropFinder.Find(design, pages, 0, 1, 1, null, copying: false, edge: 1);

		// Assert
		Assert.Null(target);
	}

	[Theory]
	[InlineData(PanelMode.StackVertically)]
	[InlineData(PanelMode.StackHorizontally)]
	[InlineData(PanelMode.FlowHorizontally)]
	public void GivenACardTallerThanItsTextWhenAPointIsOnItsBlankSpaceThenItGoesInTheCard(PanelMode around)
	{
		// Arrange — a card with a border and a least height of 30 mm, as an item of each kind of panel
		PanelElement card = PanelElement.Stacked([SampleDocuments.Text("Card")]);
		DesignDocument design = SampleDocuments.Containers() with
		{
			Header = null,
			Content = PanelElement.Stacked(
			[
				new PanelElement
				{
					Mode = around,
					Items = [new PanelItem { Content = new SizeElement { Width = Length.FromMillimeters(50), MinHeight = Length.FromMillimeters(30), Content = new BorderElement { Thickness = Edges.All(Length.FromPoints(1)), Content = card } } }],
				},
			]),
		};
		IReadOnlyList<CanvasPage> pages = CanvasLayout.LayOut(design).Pages;
		ElementPath path = DropFinderTests.Content.Child(0).Child(0).Child(0).Child(0);
		ElementBox box = DropFinderTests.Box(pages, path);

		// Act
		CanvasDropTarget? target = DropFinder.FindNew(design, pages, 0, box.X + (box.Width / 2), box.Y + Length.FromMillimeters(20).Points, 4);

		// Assert
		Assert.Equal(Length.FromMillimeters(30).Points - 2, box.Height, 3);
		Assert.Equal((path, 1), (target!.Into, target.Index));
	}

	[Theory]
	[InlineData(PanelMode.FlowHorizontally)]
	[InlineData(PanelMode.FlowVertically)]
	public void GivenAFlowOfTwoLinesWhenAPointIsOnOneThenItGoesThereWithALineAsLongAsThatLine(PanelMode mode)
	{
		// Arrange — five cards, three to a line or a column, of which the second is the largest
		bool across = mode == PanelMode.FlowHorizontally;
		Length most = Length.FromMillimeters(across ? 50 : 20);
		DesignDocument design = SampleDocuments.Containers() with
		{
			Header = null,
			Content = PanelElement.Stacked(
			[
				new SizeElement
				{
					Width = across ? Length.FromMillimeters(170) : null,
					Height = Length.FromMillimeters(70),
					Content = new PanelElement
					{
						Mode = mode,
						Spacing = Length.FromMillimeters(4),
						LineSpacing = Length.FromMillimeters(6),
						Items = Enumerable.Range(0, 5).Select(index => new PanelItem
						{
							Content = new SizeElement { Width = across ? most : Length.FromMillimeters(index == 1 ? 40 : 30), Height = across ? Length.FromMillimeters(index == 1 ? 25 : 15) : most, Content = new BoxElement { Stroke = Color.Black } },
						}).ToArray(),
					},
				},
			]),
		};
		IReadOnlyList<CanvasPage> pages = CanvasLayout.LayOut(design).Pages;
		ElementPath flow = DropFinderTests.Content.Child(0).Child(0);
		ElementBox[] cards = Enumerable.Range(0, 5).Select(index => DropFinderTests.Box(pages, flow.Child(index))).ToArray();
		double mm = Length.FromMillimeters(1).Points;

		CanvasDropTarget at(double along, double beside)
		{
			ElementBox first = cards[0];

			return DropFinder.Find(design, pages, 0, first.X + ((across ? along : beside) * mm), first.Y + ((across ? beside : along) * mm), null, copying: false, edge: 1)!;
		}

		// Act — left half of the second card; right half of the first line's last; right half of the second line's first; and
		// past the end of the last line
		double size = across ? 50 : 20;
		CanvasDropTarget between = at(size + 4 + (size * 0.3), 5);
		CanvasDropTarget end = at((size * 2.8) + 8, 5);
		double second = across ? 31 : 46;
		CanvasDropTarget next = at(size * 0.7, second + 5);
		CanvasDropTarget last = at((size * 2) + 10, second + 5);
		CanvasDropTarget stepped = DropFinder.Show(design, pages, flow, 3)!;

		// Assert
		(double Place, double Start, double End) line(CanvasDropTarget target)
		{
			(double x1, double y1) = ((target.X1 - cards[0].X) / mm, (target.Y1 - cards[0].Y) / mm);
			(double x2, double y2) = ((target.X2 - cards[0].X) / mm, (target.Y2 - cards[0].Y) / mm);

			return across ? (Math.Round(x1, 2), Math.Round(y1, 2), Math.Round(y2, 2)) : (Math.Round(y1, 2), Math.Round(x1, 2), Math.Round(x2, 2));
		}

		(double first, double firstEnd, double secondEnd) = across ? (0.0, 25.0, 46.0) : (0.0, 40.0, 76.0);
		Assert.All(new[] { between, end, next, last, stepped }, target => Assert.Equal(flow, target.Into));
		Assert.Equal([1, 3, 4, 5, 3], new[] { between, end, next, last, stepped }.Select(target => target.Index));
		Assert.Equal((size + 2, first, firstEnd), line(between));

		// The place after the first line's last is drawn at its end where the pointer is, and at the next line's start by key
		Assert.Equal(((size * 3) + 8, first, firstEnd), line(end));
		Assert.Equal((0.0, second, secondEnd), line(stepped));
		Assert.Equal((size + 2, second, secondEnd), line(next));
		Assert.Equal(((size * 2) + 4, second, secondEnd), line(last));
	}

	/// <summary>
	/// Gets an element's first box on the first page it's on.
	/// </summary>
	/// <param name="pages">The pages.</param>
	/// <param name="path">The element.</param>
	/// <returns>Its box.</returns>
	private static ElementBox Box(IReadOnlyList<CanvasPage> pages, ElementPath path)
	{
		return pages.SelectMany(page => page.Boxes).First(box => box.Path.Equals(path));
	}
}
