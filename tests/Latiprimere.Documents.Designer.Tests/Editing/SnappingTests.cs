using Latiprimere.Documents.Designer.Editing;
using Xunit;

namespace Latiprimere.Documents.Designer.Tests.Editing;

/// <summary>
/// Snapping a dragged item (ADR 0081, D7): to another item's edge when near one, by its start or its end, or else
/// to a millimetre grid.
/// </summary>
public sealed class SnappingTests
{
	[Theory]
	[InlineData(10.4, 0, new double[0], 10)]
	[InlineData(10.6, 0, new double[0], 11)]
	[InlineData(19.2, 0, new double[] { 20.3 }, 20.3)]
	[InlineData(9.2, 10, new double[] { 20.3 }, 10.3)]
	[InlineData(15.0, 0, new double[] { 20.3 }, 15)]
	public void GivenAStartWhenSnappedThenItMeetsTheNearestEdgeOrTheGrid(double start, double size, double[] edges, double expected)
	{
		// Act
		double snapped = Snapping.Start(start, size, edges);

		// Assert
		Assert.Equal(expected, snapped, 6);
	}

	[Theory]
	[InlineData(19.2, 10, new double[] { 25 }, 20)]
	[InlineData(15.4, 10, new double[] { 25 }, 15)]
	[InlineData(19.2, 0, new double[] { 25 }, 19)]
	public void GivenCentresWhenSnappedThenItsCentreMeetsTheNearestOrItsStartTheGrid(double start, double size, double[] centres, double expected)
	{
		// Act
		double snapped = Snapping.Start(start, size, [], centres);

		// Assert
		Assert.Equal(expected, snapped, 6);
	}

	[Fact]
	public void GivenAnEdgeAndACentreAsNearWhenSnappedThenItMeetsTheEdge()
	{
		// Act: an edge at 20.5, and a centre that would put it at 19.5
		double snapped = Snapping.Start(20, 10, [20.5], [24.5]);

		// Assert
		Assert.Equal(20.5, snapped, 6);
	}

	[Fact]
	public void GivenABoxLevelWithOthersWhenItsGuidesAreAskedForThenEachPlaceHasOneLineAsLongAsWhatsOnIt()
	{
		// Arrange: two with their lefts at 10, and one centred on 20
		PlacedPanel panel = new PlacedPanel([new PlacedBox(10, 0, 20, 5), new PlacedBox(10, 20, 30, 5), new PlacedBox(15, 60, 10, 5), new PlacedBox(10, 40, 20, 5)], 100, null);

		// Act: the last one
		IReadOnlyList<SnapGuide> upright = panel.Guides(panel.Items[3]!.Value, [3], across: true);
		IReadOnlyList<SnapGuide> level = panel.Guides(panel.Items[3]!.Value, [3], across: false);

		// Assert: its left with two, its right with one, and its centre with the one whose edges it doesn't share
		Assert.Equal([new SnapGuide(true, 10, 0, 45), new SnapGuide(true, 30, 0, 45), new SnapGuide(true, 20, 40, 65)], upright);
		Assert.Empty(level);
	}
}
