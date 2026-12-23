using Xunit;

namespace Latiprimere.Common.Tests.Units;

/// <summary>
/// Lengths on paper converted between millimetres, points, dots and IPP's hundredths of a millimetre, one way for every
/// library, so a preview is laid out to the same numbers as the printout.
/// </summary>
public sealed class UnitsTests
{
	[Theory]
	[InlineData(215.9, 612)]
	[InlineData(279.4, 792)]
	[InlineData(101.6, 288)]
	[InlineData(25.4, 72)]
	[InlineData(0, 0)]
	public void GivenAnInchBasedLengthWhenConvertedToPointsThenItIsExact(double millimetres, double points)
	{
		// Arrange — Letter's width and height, a 4-inch label, and an inch: dividing by 25.4 first is exact for these,
		// where multiplying by 72 first gives Letter 612.0000000000001 (provided by InlineData above)

		// Act
		double converted = Latiprimere.Units.MillimetresToPoints(millimetres);

		// Assert
		Assert.Equal(points, converted);
	}

	[Theory]
	[InlineData(210.0)]
	[InlineData(297.0)]
	[InlineData(62.0)]
	[InlineData(0.1)]
	[InlineData(1189.0)]
	public void GivenAnyLengthWhenConvertedToPointsThenItIsWhatTheRasterAndPreviewAlwaysUsed(double millimetres)
	{
		// Arrange — millimetres ÷ 25.4 × 72, to the last bit (provided by InlineData above)
		double expected = millimetres / 25.4 * 72;

		// Act
		double converted = Latiprimere.Units.MillimetresToPoints(millimetres);

		// Assert
		Assert.Equal(expected, converted);
	}

	[Theory]
	[InlineData(612, 215.9)]
	[InlineData(72, 25.4)]
	public void GivenPointsWhenConvertedToMillimetresThenTheyAreTheLengthsTheyCameFrom(double points, double millimetres)
	{
		// Arrange (provided by InlineData above)

		// Act
		double converted = Latiprimere.Units.PointsToMillimetres(points);

		// Assert
		Assert.Equal(millimetres, converted, 12);
	}

	[Fact]
	public void GivenAnInchAtAResolutionWhenConvertedToDotsThenItIsTheResolution()
	{
		// Arrange
		const double dpi = 203;

		// Act
		double fromMillimetres = Latiprimere.Units.MillimetresToDots(25.4, dpi);
		double fromPoints = Latiprimere.Units.PointsToDots(72, dpi);
		double back = Latiprimere.Units.DotsToPoints(203, dpi);

		// Assert
		Assert.Equal((dpi, dpi, 72.0), (fromMillimetres, fromPoints, back));
	}

	[Theory]
	[InlineData(0.125, 13)]
	[InlineData(-0.125, -13)]
	[InlineData(210.0, 21000)]
	[InlineData(0.004, 0)]
	[InlineData(1e12, 1e14)]
	public void GivenMillimetresWhenConvertedToHundredthsThenTheyAreRoundedHalfAwayFromZero(double millimetres, double hundredths)
	{
		// Arrange — as IPP sends a length, with no cast to overflow (provided by InlineData above)

		// Act
		double converted = Latiprimere.Units.ToHundredths(millimetres);

		// Assert
		Assert.Equal(hundredths, converted);
	}

	[Theory]
	[InlineData(21000, 210.0)]
	[InlineData(1, 0.01)]
	[InlineData(-250, -2.5)]
	public void GivenHundredthsWhenConvertedToMillimetresThenTheyKeepTheirFraction(int hundredths, double millimetres)
	{
		// Arrange — a whole number of hundredths, as IPP gives a margin or a speed, isn't divided as a whole number
		// (provided by InlineData above)

		// Act
		double converted = Latiprimere.Units.HundredthsToMillimetres(hundredths);

		// Assert
		Assert.Equal(millimetres, converted);
	}

	[Fact]
	public void GivenTheConstantsWhenReadThenTheyAreTheUnitsPaperIsMeasuredIn()
	{
		// Arrange (nothing to arrange)

		// Act
		(double, double, double, double, int) constants = (Latiprimere.Units.MillimetresPerInch, Latiprimere.Units.CentimetresPerInch, Latiprimere.Units.PointsPerInch, Latiprimere.Units.HundredthsPerMillimetre, Latiprimere.Units.HundredthsPerInch);

		// Assert
		Assert.Equal((25.4, 2.54, 72.0, 100.0, 2540), constants);
	}
}
