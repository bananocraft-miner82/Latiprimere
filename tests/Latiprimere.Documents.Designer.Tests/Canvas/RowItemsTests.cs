using Latiprimere.Documents.Designer.Canvas;
using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Tests.Builders;
using Latiprimere.Documents.Elements;
using Xunit;

namespace Latiprimere.Documents.Designer.Tests.Canvas;

/// <summary>
/// Where a row's items are found on a page, for the edges between them to be dragged (ADR 0081, D7 as amended on
/// 2026-12-19).
/// </summary>
public sealed class RowItemsTests
{
	/// <summary>A row's path.</summary>
	private static readonly ElementPath Row = ElementPath.Root(DesignPart.Content).Child(1);

	[Fact]
	public void GivenARowsItemsOnAPageWhenFoundThenEachReachesTheNextLessTheSpacingAndTheLastTheRowsRight()
	{
		// Arrange: three items 10 points apart in a row 300 wide
		PanelElement row = RowItemsTests.Three(Length.FromPoints(10));
		ElementBox[] boxes =
		[
			new ElementBox(RowItemsTests.Row, 10, 0, 300, 20),
			new ElementBox(RowItemsTests.Row.Child(0), 10, 0, 60, 20),
			new ElementBox(RowItemsTests.Row.Child(1), 120, 0, 100, 20),
			new ElementBox(RowItemsTests.Row.Child(2), 230, 0, 80, 20),
		];

		// Act
		IReadOnlyList<(double Left, double Width)>? items = RowItems.On(row, RowItemsTests.Row, boxes);
		IReadOnlyList<(double Left, double Width)>? missing = RowItems.On(row, RowItemsTests.Row, boxes[..3]);

		// Assert: the first item's element is narrower than its place, which reaches the next
		Assert.Equal([(10, 100), (120, 100), (230, 80)], items);
		Assert.Null(missing);
	}

	/// <summary>
	/// Makes a row of three texts.
	/// </summary>
	/// <param name="spacing">The space between them.</param>
	/// <returns>The row.</returns>
	private static PanelElement Three(Length spacing)
	{
		return new PanelElement
		{
			Mode = PanelMode.StackHorizontally,
			Spacing = spacing,
			Items = [.. new[] { "A", "B", "C" }.Select(text => new PanelItem { Content = SampleDocuments.Text(text) })],
		};
	}
}
