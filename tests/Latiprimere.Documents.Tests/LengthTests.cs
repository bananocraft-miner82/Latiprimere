using Xunit;

namespace Latiprimere.Documents.Tests;

/// <summary>
/// Lengths: made from each unit, kept in points, added, scaled and compared, and never infinite.
/// </summary>
public sealed class LengthTests
{
	[Theory]
	[InlineData(25.4, 72)]
	[InlineData(10, 28.3464566929)]
	[InlineData(0, 0)]
	[InlineData(-5, -14.1732283465)]
	public void GivenMillimetersWhenMadeThenTheLengthIsInPoints(double millimeters, double points)
	{
		// Arrange (provided by InlineData above)

		// Act
		Length length = Length.FromMillimeters(millimeters);

		// Assert
		Assert.Equal(points, length.Points, 6);
		Assert.Equal(millimeters, length.Millimeters, 6);
	}

	[Fact]
	public void GivenEachUnitWhenMadeThenTheyAgree()
	{
		// Arrange
		Length inch = Length.FromInches(1);

		// Act
		Length[] same = [Length.FromPoints(72), Length.FromMillimeters(25.4), Length.FromCentimeters(2.54)];

		// Assert
		Assert.All(same, length => Assert.Equal(inch.Points, length.Points, 9));
		Assert.Equal(1, inch.Inches, 9);
		Assert.Equal(2.54, inch.Centimeters, 9);
	}

	[Fact]
	public void GivenLengthsWhenCombinedThenArithmeticHolds()
	{
		// Arrange
		Length ten = Length.FromPoints(10);
		Length four = Length.FromPoints(4);

		// Act and Assert
		Assert.Equal(14, (ten + four).Points);
		Assert.Equal(6, (ten - four).Points);
		Assert.Equal(-10, (-ten).Points);
		Assert.Equal(25, (ten * 2.5).Points);
		Assert.Equal(25, (2.5 * ten).Points);
		Assert.Equal(2.5, (ten / 4).Points);
		Assert.Equal(2.5, ten / four);
		Assert.True(four < ten && ten > four && four <= Length.FromPoints(4) && ten >= Length.FromPoints(10));
		Assert.Equal(ten, Length.Max(ten, four));
		Assert.Equal(four, Length.Min(ten, four));
		Assert.Equal(Length.Zero, default);
	}

	[Theory]
	[InlineData(double.NaN)]
	[InlineData(double.PositiveInfinity)]
	[InlineData(double.NegativeInfinity)]
	public void GivenANumberThatIsntFiniteWhenMadeThenThrowsArgumentOutOfRange(double value)
	{
		// Arrange (provided by InlineData above)

		// Act
		Action[] makes =
		[
			() => Length.FromPoints(value),
			() => Length.FromMillimeters(value),
			() => Length.FromCentimeters(value),
			() => Length.FromInches(value),
			() => _ = Length.FromPoints(1) * value,
			() => _ = Length.FromPoints(1) / value,
		];

		// Assert
		Assert.All(makes, make => Assert.Throws<ArgumentOutOfRangeException>(make));
	}

	[Fact]
	public void GivenDivisionByZeroWhenDividedThenThrowsArgumentOutOfRange()
	{
		// Arrange
		Length length = Length.FromPoints(1);

		// Act
		Action divide = () => _ = length / 0;

		// Assert
		Assert.Throws<ArgumentOutOfRangeException>(divide);
	}

	[Fact]
	public void GivenALengthWhenDescribedThenItGivesPointsAndMillimetres()
	{
		// Arrange
		Length length = Length.FromMillimeters(10);

		// Act
		string text = length.ToString();

		// Assert
		Assert.Equal("28.35 pt (10 mm)", text);
	}
}
