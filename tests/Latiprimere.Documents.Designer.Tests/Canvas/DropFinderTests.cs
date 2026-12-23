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
