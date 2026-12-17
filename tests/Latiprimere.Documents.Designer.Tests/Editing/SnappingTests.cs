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
}
