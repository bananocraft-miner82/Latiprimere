using System.Globalization;
using Latiprimere.Scanning.Dialogs.Avalonia.Pages;
using Xunit;

namespace Latiprimere.Scanning.Dialogs.Avalonia.Tests.Pages;

/// <summary>
/// <see cref="AdjusterValue"/>: a number that is typed or dragged.
/// </summary>
public sealed class AdjusterValueTests
{
	/// <summary>Up to 10 either way, in tenths.</summary>
	private readonly AdjusterValue angle = new AdjusterValue("Angle", "Angle, in degrees", 10, 0.1m, 1, 2.5);

	/// <summary>What it said changed.</summary>
	private readonly List<string?> changed = new List<string?>();

	/// <summary>
	/// Initialises a new instance of the <see cref="AdjusterValueTests"/> class.
	/// </summary>
	public AdjusterValueTests()
	{
		this.angle.PropertyChanged += (_, e) => this.changed.Add(e.PropertyName);
	}

	[Theory]
	[InlineData("3.14", "3.1")]
	[InlineData("-0.05", "-0.1")]
	[InlineData("10.04", "10.0")]
	[InlineData("99", "10")]
	[InlineData("-99", "-10")]
	public void GivenANumberWhenTypedThenItGoesInStepsAndNotTooFar(string typed, string expected)
	{
		// Act
		this.angle.Typed = decimal.Parse(typed, CultureInfo.InvariantCulture);

		// Assert
		decimal number = decimal.Parse(expected, CultureInfo.InvariantCulture);
		Assert.Equal((number, (double)number), (this.angle.Typed, this.angle.Value));
		Assert.Equal(["Typed", "Value"], this.changed);
	}

	[Fact]
	public void GivenNoStepsBehindThePointWhenDraggedThenItIsWhole()
	{
		// Arrange
		AdjusterValue tone = new AdjusterValue("Tone", "Tone", 100, 5, 0, 0);

		// Act
		tone.Value = 33.6;

		// Assert
		Assert.Equal(34, tone.Typed);
	}

	[Fact]
	public void GivenALittleLessThanNothingWhenDraggedThenItIsWrittenWithoutASign()
	{
		// Act
		this.angle.Value = -0.04;

		// Assert
		Assert.Equal("0", this.angle.Typed?.ToString("0.#", CultureInfo.InvariantCulture));
	}

	[Fact]
	public void GivenAnEmptiedFieldWhenTheSliderFollowsThenTheFieldStaysEmpty()
	{
		// Act
		this.angle.Typed = null;
		this.angle.Value = 0;

		// Assert
		Assert.Null(this.angle.Typed);
		Assert.Equal(0, this.angle.Value);
	}

	[Fact]
	public void GivenTheMostWhenMoreIsTypedThenTheFieldIsToldToGoBack()
	{
		// Arrange
		this.angle.Typed = 10;
		this.changed.Clear();

		// Act
		this.angle.Typed = 12;

		// Assert
		Assert.Equal(10, this.angle.Typed);
		Assert.Equal(["Typed"], this.changed);
	}
}
