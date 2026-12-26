using Latiprimere.Documents.Designer.Canvas;
using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Designer.Tests.Builders;
using Latiprimere.Documents.Elements;
using Xunit;

namespace Latiprimere.Documents.Designer.Tests.Canvas;

/// <summary>
/// Where a new element dropped on the canvas goes (ADR 0081, D7 as amended on 2026-12-18): into placed items where
/// it's dropped, over what's there, and otherwise as a moved element does; where the keyboard's places are drawn; and
/// why a drop can't be made.
/// </summary>
/// <remarks>
/// The sample's content is a column of: 0 text; 1 a row of text and a padded barcode; 2 placed items; 3 a table. Its
/// header is one text.
/// </remarks>
public sealed class NewDropTests
{
	/// <summary>The content's column.</summary>
	private static readonly ElementPath Content = ElementPath.Root(DesignPart.Content);

	[Fact]
	public void GivenPlacedItemsWhenANewElementIsDroppedInsideThenItGoesIntoThemWhereItWasDropped()
	{
		// Arrange
		DesignDocument design = SampleDocuments.Containers();
		IReadOnlyList<CanvasPage> pages = CanvasLayout.LayOut(design).Pages;
		ElementPath absolute = NewDropTests.Content.Child(2);
		ElementBox items = NewDropTests.Box(pages, absolute);
		ElementBox box = NewDropTests.Box(pages, absolute.Child(0));
		double x = items.X + (items.Width * 0.7);
		double y = items.Y + (items.Height * 0.5);

		// Act
		CanvasDropTarget? empty = DropFinder.FindNew(design, pages, 0, x, y, edge: 4);
		CanvasDropTarget? onItem = DropFinder.FindNew(design, pages, 0, box.X + 2, box.Y + 2, edge: 4);
		CanvasDropTarget? nearEdge = DropFinder.FindNew(design, pages, 0, x, items.Y + 1, edge: 4);

		// Assert
		Assert.Equal((absolute, 1, CanvasDropKind.At), (empty!.Into, empty.Index, empty.Kind));
		Assert.Equal((x - items.X, y - items.Y), empty.InContainer);
		Assert.Equal((absolute, CanvasDropKind.At), (onItem!.Into, onItem.Kind));
		Assert.Equal((NewDropTests.Content, 2, CanvasDropKind.Between), (nearEdge!.Into, nearEdge.Index, nearEdge.Kind));
	}

	[Fact]
	public void GivenAnItemFillingItsPanelWhenANewElementIsDroppedOnItThenItGoesOverItWhereItWasDropped()
	{
		// Arrange
		DesignDocument design = SampleDocuments.Containers() with
		{
			Content = PanelElement.Stacked([new PanelElement { Mode = PanelMode.Absolute, Items = [new PanelItem { Fill = true, Content = SampleDocuments.Text("Under") }] }, SampleDocuments.Text("Below")]),
		};

		IReadOnlyList<CanvasPage> pages = CanvasLayout.LayOut(design).Pages;
		ElementBox under = NewDropTests.Box(pages, NewDropTests.Content.Child(0).Child(0));

		// Act
		CanvasDropTarget? target = DropFinder.FindNew(design, pages, 0, under.X + (under.Width / 2), under.Y + (under.Height / 2), edge: 1);

		// Assert
		Assert.Equal((NewDropTests.Content.Child(0), 1, CanvasDropKind.At), (target!.Into, target.Index, target.Kind));
	}

	[Fact]
	public void GivenAFlowingElementWhenANewElementIsDroppedOnItThenItGoesBeforeOrAfterItAsAMoveWould()
	{
		// Arrange
		DesignDocument design = SampleDocuments.Containers();
		IReadOnlyList<CanvasPage> pages = CanvasLayout.LayOut(design).Pages;
		ElementBox text = NewDropTests.Box(pages, NewDropTests.Content.Child(0));

		// Act
		CanvasDropTarget? target = DropFinder.FindNew(design, pages, 0, text.X + 5, text.Y + (text.Height * 0.8), edge: 1);

		// Assert
		Assert.Equal((NewDropTests.Content, 1, CanvasDropKind.Between), (target!.Into, target.Index, target.Kind));
	}

	[Fact]
	public void GivenAPlaceWhenShownThenItsLineIsBetweenItsNeighboursOrAtItsPlacedItemsTopLeft()
	{
		// Arrange
		DesignDocument design = SampleDocuments.Containers();
		IReadOnlyList<CanvasPage> pages = CanvasLayout.LayOut(design).Pages;
		ElementBox text = NewDropTests.Box(pages, NewDropTests.Content.Child(0));
		ElementBox row = NewDropTests.Box(pages, NewDropTests.Content.Child(1));
		ElementBox items = NewDropTests.Box(pages, NewDropTests.Content.Child(2));

		// Act
		CanvasDropTarget? between = DropFinder.Show(design, pages, NewDropTests.Content, 1);
		CanvasDropTarget? placed = DropFinder.Show(design, pages, NewDropTests.Content.Child(2), 1);
		CanvasDropTarget? header = DropFinder.Show(design, pages, ElementPath.Root(DesignPart.Header), 0);

		// Assert
		Assert.Equal((text.Y + text.Height + row.Y) / 2, between!.Y1, 6);
		Assert.Equal(CanvasDropKind.At, placed!.Kind);
		Assert.Equal((items.X, items.Y), (placed.X1, placed.Y1));
		Assert.Null(header);
	}

	[Fact]
	public void GivenADropThatCantBeMadeWhenAskedWhyThenTheReasonIsGiven()
	{
		// Arrange
		DesignDocument design = SampleDocuments.Containers();
		IReadOnlyList<CanvasPage> pages = CanvasLayout.LayOut(design).Pages;
		ElementBox header = NewDropTests.Box(pages, ElementPath.Root(DesignPart.Header));
		ElementBox text = NewDropTests.Box(pages, NewDropTests.Content.Child(0));

		// Act
		CanvasDropTarget? none = DropFinder.FindNew(design, pages, 0, header.X + 2, header.Y + 2, edge: 1);
		string? onlyElement = DropFinder.Refusal(design, pages, 0, header.X + 2, header.Y + 2, []);
		string? itself = DropFinder.Refusal(design, pages, 0, text.X + 2, text.Y + 2, [NewDropTests.Content.Child(0)]);
		string? offTheElements = DropFinder.Refusal(design, pages, 0, -50, -50, []);

		// Assert
		Assert.Null(none);
		Assert.Equal(DesignerStrings.FormatDropOneElement(DesignerStrings.DropPartHeader), onlyElement);
		Assert.Equal(DesignerStrings.DropAlreadyThere, itself);
		Assert.Null(offTheElements);
	}

	[Fact]
	public void GivenAnEmptyDocumentWhenANewElementIsDroppedAnywhereOnThePageThenItGoesIntoTheContentAtTheTop()
	{
		// Arrange
		DesignDocument design = DocumentDesigner.EmptyDocument();
		IReadOnlyList<CanvasPage> pages = CanvasLayout.LayOut(design).Pages;
		ElementBox content = NewDropTests.Box(pages, NewDropTests.Content);

		// Act
		CanvasDropTarget? middle = DropFinder.FindNew(design, pages, 0, pages[0].Width / 2, pages[0].Height / 2, edge: 1);

		// Assert: the content fills the page within its margins, though it holds nothing
		Assert.Equal(design.Page.Margins.Top.Points, content.Y, 6);
		Assert.Equal(design.Page.ContentHeight.Points, content.Height, 6);
		Assert.Equal(design.Page.ContentWidth.Points, content.Width, 6);
		Assert.Equal((NewDropTests.Content, 0, CanvasDropKind.Between), (middle!.Into, middle.Index, middle.Kind));
		Assert.Equal(content.Y, middle.Y1, 6);
	}

	[Fact]
	public void GivenTheBlankSpaceBelowTheContentWhenAnElementIsDroppedThereThenItGoesLastAfterTheTable()
	{
		// Arrange
		DesignDocument design = SampleDocuments.Containers();
		IReadOnlyList<CanvasPage> pages = CanvasLayout.LayOut(design).Pages;
		ElementBox table = NewDropTests.Box(pages, NewDropTests.Content.Child(3));
		double below = table.Y + table.Height + 100;

		// Act
		CanvasDropTarget? added = DropFinder.FindNew(design, pages, 0, table.X + 20, below, edge: 1);
		CanvasDropTarget? moved = DropFinder.Find(design, pages, 0, table.X + 20, below, [NewDropTests.Content.Child(0)], copying: false, edge: 1);

		// Assert
		Assert.Equal((NewDropTests.Content, 4), (added!.Into, added.Index));
		Assert.Equal(table.Y + table.Height, added.Y1, 6);
		Assert.Equal((NewDropTests.Content, 4), (moved!.Into, moved.Index));
	}

	[Fact]
	public void GivenAHeaderAndAFooterWhenTheContentFillsItsSpaceThenItStopsAtThem()
	{
		// Arrange
		DesignDocument design = SampleDocuments.Containers() with { Footer = SampleDocuments.Text("Footer") };
		IReadOnlyList<CanvasPage> pages = CanvasLayout.LayOut(design).Pages;
		ElementBox header = NewDropTests.Box(pages, ElementPath.Root(DesignPart.Header));
		ElementBox footer = NewDropTests.Box(pages, ElementPath.Root(DesignPart.Footer));

		// Act
		ElementBox content = NewDropTests.Box(pages, NewDropTests.Content);

		// Assert
		Assert.Equal(header.Y + header.Height, content.Y, 6);
		Assert.Equal(footer.Y, content.Y + content.Height, 6);
	}

	/// <summary>
	/// Finds an element's first box on the pages.
	/// </summary>
	/// <param name="pages">The pages.</param>
	/// <param name="path">The element.</param>
	/// <returns>Its box.</returns>
	private static ElementBox Box(IReadOnlyList<CanvasPage> pages, ElementPath path)
	{
		return pages.SelectMany(page => page.Boxes).First(box => box.Path.Equals(path));
	}
}
