using Latiprimere.Documents.Designer.Canvas;
using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Designer.Tests.Builders;
using Latiprimere.Documents.Elements;
using Xunit;

namespace Latiprimere.Documents.Designer.Tests.Editing;

/// <summary>
/// Widths in a row stay as they're seen (ADR 0081, VD-8 step 1): an element moved, put, copied or deleted in a row
/// leaves the other items as wide as they were on the page. The content is a column of a row of A, B and C, sharing
/// its width, and D under it.
/// </summary>
public sealed class RowWidthsTests
{
	private static readonly ElementPath Content = ElementPath.Root(DesignPart.Content);
	private static readonly ElementPath Row = RowWidthsTests.Content.Child(0);

	[Fact]
	public void GivenTheOwnersReportWhenElementsAreMovedIntoOutOfAndAcrossARowThenTheOthersKeepTheirWidths()
	{
		// Arrange — the row's three items, a third of its width each
		DesignDocument document = RowWidthsTests.Document(1, 1, 1);
		double[] before = RowWidthsTests.Widths(document);

		// Act — D in beside A, B out to the column's end, then C first
		DesignDocument inside = EditCommands.Move(document, RowWidthsTests.Content.Child(1), RowWidthsTests.Row, 1).Document;
		double[] arrived = RowWidthsTests.Widths(inside);
		DesignDocument left = EditCommands.Move(inside, RowWidthsTests.Row.Child(2), RowWidthsTests.Content, 1).Document;
		double[] gone = RowWidthsTests.Widths(left);
		DesignDocument across = EditCommands.Move(left, RowWidthsTests.Row.Child(2), RowWidthsTests.Row, 0).Document;
		double[] reordered = RowWidthsTests.Widths(across);

		// Assert — D halves A, so B and C don't change; B's width goes to D, before it; C moves with its width
		Assert.Equal(["A", "D", "B", "C"], RowWidthsTests.Texts(inside));
		Assert.Equal([before[0] / 2, before[0] / 2, before[1], before[2]], arrived, RowWidthsTests.Close);
		Assert.Equal(["A", "D", "C"], RowWidthsTests.Texts(left));
		Assert.Equal([arrived[0], arrived[1] + arrived[2], arrived[3]], gone, RowWidthsTests.Close);
		Assert.Equal(["C", "A", "D"], RowWidthsTests.Texts(across));
		Assert.Equal([gone[2], gone[0], gone[1]], reordered, RowWidthsTests.Close);
	}

	[Fact]
	public void GivenSharesDraggedApartWhenAnElementArrivesThenItSplitsOnlyTheItemItsDroppedBeside()
	{
		// Arrange — shares as a dragged edge leaves them
		DesignDocument document = RowWidthsTests.Document(0.8, 1.1, 1.1);
		double[] before = RowWidthsTests.Widths(document);

		// Act — D in after C, the last
		DesignDocument after = EditCommands.Move(document, RowWidthsTests.Content.Child(1), RowWidthsTests.Row, 3).Document;

		// Assert
		Assert.Equal([before[0], before[1], before[2] / 2, before[2] / 2], RowWidthsTests.Widths(after), RowWidthsTests.Close);
	}

	[Fact]
	public void GivenAnElementDeletedOrCopiedInARowThenTheOthersKeepTheirWidths()
	{
		// Arrange
		DesignDocument document = RowWidthsTests.Document(1, 2, 1);
		double[] before = RowWidthsTests.Widths(document);

		// Act
		DesignDocument deleted = EditCommands.Delete(document, RowWidthsTests.Row.Child(0)).Document;
		DesignDocument copied = EditCommands.Duplicate(document, RowWidthsTests.Row.Child(1)).Document;

		// Assert — A, first, gives its width to B after it; B's copy shares B's width with it
		Assert.Equal([before[0] + before[1], before[2]], RowWidthsTests.Widths(deleted), RowWidthsTests.Close);
		Assert.Equal([before[0], before[1] / 2, before[1] / 2, before[2]], RowWidthsTests.Widths(copied), RowWidthsTests.Close);
	}

	[Fact]
	public void GivenAnElementOfAFixedOrSizedWidthWhenItArrivesThenItKeepsItsWidth()
	{
		// Arrange — D 30 mm wide, by a size around it
		DesignDocument document = RowWidthsTests.Document(1, 1, 1);
		ElementPath d = RowWidthsTests.Content.Child(1);
		DesignDocument sized = document.With(d, new SizeElement { Width = Length.FromMillimeters(30), Content = document.Get(d) });

		// Act
		DesignDocument after = EditCommands.Move(sized, d, RowWidthsTests.Row, 1).Document;

		// Assert — 30 mm wide, the shares narrower by as much between them
		double[] widths = RowWidthsTests.Widths(after);
		Assert.Equal(Length.FromMillimeters(30).Points, widths[1], 1);
		Assert.Equal(widths[0], widths[2], 1);
		Assert.Equal(widths[2], widths[3], 1);
	}

	[Fact]
	public void GivenAnElementArrivingBesideNoShareWhenPutInARowThenItFitsItsContent()
	{
		// Arrange — every item fixed
		DesignDocument document = RowWidthsTests.Document(1, 1, 1);
		PanelElement row = (PanelElement)document.Get(RowWidthsTests.Row);
		DesignDocument fixedRow = document.With(RowWidthsTests.Row, row with { Items = row.Items.Select(item => item with { Width = ItemWidth.Fixed(Length.FromMillimeters(20)) }).ToList() });

		// Act
		DesignDocument after = EditCommands.Move(fixedRow, RowWidthsTests.Content.Child(1), RowWidthsTests.Row, 1).Document;

		// Assert
		PanelElement inside = (PanelElement)after.Get(RowWidthsTests.Row);
		Assert.Equal(ItemWidth.Auto(), inside.Items[1].Width);
		Assert.All(inside.Items.Where((item, index) => index != 1), item => Assert.Equal(ItemWidth.Fixed(Length.FromMillimeters(20)), item.Width));
	}

	[Fact]
	public void GivenARowItemWhenItsSlotWidthIsChosenThenItShowsItsWidthOnThePageAndFixedKeepsIt()
	{
		// Arrange
		DesignDocument document = RowWidthsTests.Document(1, 1, 1);
		ElementPath b = RowWidthsTests.Row.Child(1);
		double[] before = RowWidthsTests.Widths(document);
		PageMeasures onPage = new PageMeasures { SlotWidth = path => RowWidthsTests.Widths(document)[path.Indexes[^1]] };
		IReadOnlyList<DesignProperty> properties = ElementProperties.For(document, b, onPage);
		ChoiceDesignProperty slot = properties.OfType<ChoiceDesignProperty>().Single(property => property.Name == DesignerStrings.PropertySlotWidth);
		TextDesignProperty shown = properties.OfType<TextDesignProperty>().Single(property => property.Name == DesignerStrings.PropertyOnThePage);

		// Act
		DesignDocument fixedWidth = slot.Write(document, 2);
		DesignDocument fitting = slot.Write(document, 1);

		// Assert: a share of 1, shown in mm; fixed at the width it had, so nothing moves
		Assert.Equal(0, slot.Read(document));
		Assert.Equal("1", properties.OfType<TextDesignProperty>().Single(property => property.Name == DesignerStrings.PropertyShare).Read(document));
		Assert.Equal(DesignerStrings.FormatOnThePageWidth(PropertyValues.FormatLength(Length.FromPoints(before[1]))), shown.Read(document));
		Assert.True(shown.IsReadOnly);
		Assert.Equal(before, RowWidthsTests.Widths(fixedWidth), RowWidthsTests.Close);
		Assert.Equal(ItemWidth.Auto(), ((PanelElement)fitting.Get(RowWidthsTests.Row)).Items[1].Width);
		Assert.Contains(ElementProperties.For(fixedWidth, b), property => property.Name == DesignerStrings.PropertyWidth && property.Group == DesignerStrings.GroupPlacement);
	}

	/// <summary>
	/// Compares widths to a tenth of a point.
	/// </summary>
	private static IEqualityComparer<double> Close { get; } = EqualityComparer<double>.Create((a, b) => Math.Abs(a - b) < 0.1, value => 0);

	/// <summary>
	/// Makes the document: a row of A, B and C with the shares given, and D under it.
	/// </summary>
	/// <param name="shares">A's, B's and C's shares.</param>
	/// <returns>The document.</returns>
	private static DesignDocument Document(params double[] shares)
	{
		string[] names = ["A", "B", "C"];

		return SampleDocuments.Containers() with
		{
			Header = null,
			Content = PanelElement.Stacked(
			[
				new PanelElement
				{
					Mode = PanelMode.StackHorizontally,
					Items = shares.Select((share, index) => new PanelItem { Width = ItemWidth.Relative(share), Content = SampleDocuments.Text(names[index]) }).ToList(),
				},
				SampleDocuments.Text("D"),
			]),
		};
	}

	/// <summary>
	/// Lays the document out and gives the row's items' widths, in points.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <returns>The widths, left to right.</returns>
	private static double[] Widths(DesignDocument document)
	{
		CanvasPage page = CanvasLayout.LayOut(document).Pages[0];

		return RowItems.On((PanelElement)document.Get(RowWidthsTests.Row), RowWidthsTests.Row, page.Boxes)!.Select(item => item.Width).ToArray();
	}

	/// <summary>
	/// Gives the texts of the row's items, left to right.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <returns>The texts.</returns>
	private static string[] Texts(DesignDocument document)
	{
		return ((PanelElement)document.Get(RowWidthsTests.Row)).Items
			.Select(item => RowWidthsTests.Inside(item.Content) is TextElement text ? string.Concat(text.Runs.OfType<PlainTextRun>().Select(run => run.Text)) : "?")
			.ToArray();
	}

	/// <summary>
	/// Gives what an element's decorations hold.
	/// </summary>
	/// <param name="element">The element.</param>
	/// <returns>The element inside its decorations.</returns>
	private static DocumentElement Inside(DocumentElement element)
	{
		while (element is DecorationElement decoration)
		{
			element = decoration.Content;
		}

		return element;
	}
}
