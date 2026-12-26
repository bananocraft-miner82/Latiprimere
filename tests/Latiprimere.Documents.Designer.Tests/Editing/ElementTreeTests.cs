using System.Collections.Immutable;
using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Tests.Builders;
using Latiprimere.Documents.Elements;
using Xunit;

namespace Latiprimere.Documents.Designer.Tests.Editing;

/// <summary>
/// Walking and rebuilding the element tree (ADR 0081, D5): every container's children numbered as the designer's
/// paths use them, and an element replaced deep in the tree with each element above it rebuilt and the rest shared.
/// </summary>
public sealed class ElementTreeTests
{
	[Fact]
	public void GivenEachKindOfContainerWhenChildrenAreListedThenTheyAreNumberedInOrder()
	{
		// Arrange
		DesignDocument document = SampleDocuments.Containers();
		PanelElement column = (PanelElement)document.Content;

		// Act
		IReadOnlyList<DocumentElement> columnChildren = ElementTree.Children(column);
		IReadOnlyList<DocumentElement> rowChildren = ElementTree.Children(column.Children()[1]);
		IReadOnlyList<DocumentElement> paddingChildren = ElementTree.Children(rowChildren[1]);
		IReadOnlyList<DocumentElement> absoluteChildren = ElementTree.Children(column.Children()[2]);
		IReadOnlyList<DocumentElement> tableChildren = ElementTree.Children(column.Children()[3]);

		// Assert
		Assert.Equal(4, columnChildren.Count);
		Assert.Equal(2, rowChildren.Count);
		Assert.IsType<BarcodeElement>(Assert.Single(paddingChildren));
		Assert.IsType<BoxElement>(Assert.Single(absoluteChildren));
		Assert.Equal(["Item", "Qty", "{{Description}}", "{{Quantity}}"], tableChildren.Select(child => TextRuns.Format(((TextElement)child).Runs)));
		Assert.Empty(ElementTree.Children(columnChildren[0]));
	}

	[Fact]
	public void GivenAnElementInsideARowAndADecorationWhenReplacedThenOnlyThePathAboveItIsRebuilt()
	{
		// Arrange
		DesignDocument document = SampleDocuments.Containers();
		ElementPath barcode = new ElementPath(DesignPart.Content, [1, 1, 0]);
		BarcodeElement replacement = new BarcodeElement { Kind = BarcodeKind.QrCode, Data = "changed" };

		// Act
		DesignDocument changed = document.With(barcode, replacement);

		// Assert
		PanelElement before = (PanelElement)document.Content;
		PanelElement after = (PanelElement)changed.Content;
		Assert.Same(replacement, changed.Get(barcode));
		Assert.Same(before.Children()[0], after.Children()[0]);
		Assert.Same(before.Children()[2], after.Children()[2]);
		Assert.NotSame(before.Children()[1], after.Children()[1]);
		Assert.Equal(ItemWidth.Fixed(Length.FromMillimeters(40)), ((PanelElement)after.Children()[1]).Items[1].Width);
		Assert.IsType<BarcodeElement>(document.Get(barcode));
		Assert.Same(document.Header, changed.Header);
	}

	[Fact]
	public void GivenATableWhenACellIsReplacedThenItsRowKeepsItsRepeatAndTheOtherCellsStay()
	{
		// Arrange
		DesignDocument document = SampleDocuments.Containers();
		ElementPath cell = new ElementPath(DesignPart.Content, [3, 3]);

		// Act
		DesignDocument changed = document.With(cell, SampleDocuments.Text("fixed"));

		// Assert
		TableElement table = (TableElement)changed.Get(new ElementPath(DesignPart.Content, [3]));
		Assert.Equal("Lines", table.Rows[0].Repeat);
		Assert.Equal("fixed", TextRuns.Format(((TextElement)table.Rows[0].Cells[1].Content).Runs));
		Assert.Equal("{{Description}}", TextRuns.Format(((TextElement)table.Rows[0].Cells[0].Content).Runs));
		Assert.Equal(new TableCellLocation(TableSection.Body, 0, 1), ElementTree.Locate(table, 3));
		Assert.Equal(2, ElementTree.FirstCellIndex(table, TableSection.Body, 0));
	}

	[Fact]
	public void GivenAPathPastTheChildrenWhenTheElementIsAskedForThenItIsRefused()
	{
		// Arrange
		DesignDocument document = SampleDocuments.Containers();

		// Act
		void act()
		{
			document.Get(new ElementPath(DesignPart.Content, [9]));
		}

		// Assert
		Assert.Throws<ArgumentOutOfRangeException>(act);
	}

	[Fact]
	public void GivenPathsWithTheSamePartAndIndexesWhenComparedThenTheyAreEqual()
	{
		// Arrange
		ElementPath first = ElementPath.Root(DesignPart.Content).Child(1).Child(0);
		ElementPath second = new ElementPath(DesignPart.Content, ImmutableArray.Create(1, 0));

		// Act
		bool equal = first.Equals(second);

		// Assert
		Assert.True(equal);
		Assert.Equal(first.GetHashCode(), second.GetHashCode());
		Assert.Equal(ElementPath.Root(DesignPart.Content).Child(1), first.Parent());
		Assert.NotEqual(ElementPath.Root(DesignPart.Header), ElementPath.Root(DesignPart.Content));
	}
}
