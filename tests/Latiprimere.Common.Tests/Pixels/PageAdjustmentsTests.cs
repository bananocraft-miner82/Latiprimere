using Xunit;

namespace Latiprimere.Common.Tests.Pixels;

/// <summary>
/// <see cref="PageAdjustments"/> and <see cref="ToneCurve"/>: how far each can go, and what the shades become.
/// </summary>
public sealed class PageAdjustmentsTests
{
	[Fact]
	public void GivenTheFurthestValuesWhenSetThenTheyAreTaken()
	{
		// Arrange

		// Act
		PageAdjustments adjustments = new PageAdjustments { Angle = -10, Brightness = 100, Contrast = -100, Crop = new PageCrop(0, 1, 2, 3) };

		// Assert
		Assert.Equal((-10, 100, -100, new PageCrop(0, 1, 2, 3)), (adjustments.Angle, adjustments.Brightness, adjustments.Contrast, adjustments.Crop));
		Assert.Equal(PageAdjustments.None, adjustments with { Angle = 0, Brightness = 0, Contrast = 0, Crop = default });
	}

	[Theory]
	[InlineData(10.1)]
	[InlineData(-10.1)]
	[InlineData(double.NaN)]
	public void GivenAnAngleTooFarWhenSetThenItIsRefused(double angle)
	{
		// Arrange

		// Act
		Exception? failure = Record.Exception(() => new PageAdjustments { Angle = angle });

		// Assert
		Assert.Equal("Angle", Assert.IsType<ArgumentOutOfRangeException>(failure).ParamName);
	}

	[Theory]
	[InlineData(101, 0, "Brightness")]
	[InlineData(-101, 0, "Brightness")]
	[InlineData(0, 101, "Contrast")]
	[InlineData(0, int.MinValue, "Contrast")]
	public void GivenATonePastTheEndWhenSetThenItIsRefused(int brightness, int contrast, string expected)
	{
		// Arrange

		// Act
		Exception? failure = Record.Exception(() => new PageAdjustments { Brightness = brightness, Contrast = contrast });

		// Assert
		Assert.Equal(expected, Assert.IsType<ArgumentOutOfRangeException>(failure).ParamName);
	}

	[Theory]
	[InlineData(-0.1, 0, 0, 0)]
	[InlineData(0, double.NaN, 0, 0)]
	[InlineData(0, 0, double.PositiveInfinity, 0)]
	[InlineData(0, 0, 0, -1)]
	public void GivenACropThatIsNoLengthWhenSetThenItIsRefused(double left, double top, double right, double bottom)
	{
		// Arrange

		// Act
		Exception? failure = Record.Exception(() => new PageAdjustments { Crop = new PageCrop(left, top, right, bottom) });

		// Assert
		Assert.Equal("Crop", Assert.IsType<ArgumentOutOfRangeException>(failure).ParamName);
	}

	[Theory]
	[InlineData(0, 100, 0, 0, 255, 255)]
	[InlineData(0, -100, 128, 128, 128, 128)]
	[InlineData(100, 0, 128, 226, 255, 255)]
	[InlineData(-100, 0, 0, 0, 29, 128)]
	[InlineData(100, 100, 128, 255, 255, 255)]
	[InlineData(-100, 100, 0, 0, 0, 128)]
	[InlineData(-30, 100, 0, 0, 0, 255)]
	public void GivenTonesAtTheirEndsWhenTheCurveIsMadeThenShadesBecomeWhatTheyShould(int brightness, int contrast, int black, int dark, int light, int white)
	{
		// Arrange

		// Act
		byte[]? curve = ToneCurve.Create(brightness, contrast);

		// Assert — a dark and a light grey between them
		Assert.NotNull(curve);
		Assert.Equal((black, dark, light, white), (curve[0], curve[99], curve[156], curve[255]));
	}

	[Fact]
	public void GivenNoTonesWhenTheCurveIsMadeThenThereIsNone()
	{
		// Arrange

		// Act
		byte[]? curve = ToneCurve.Create(0, 0);

		// Assert
		Assert.Null(curve);
	}

	[Theory]
	[InlineData(25, 40)]
	[InlineData(-60, -80)]
	[InlineData(0, 99)]
	public void GivenAnyTonesWhenTheCurveIsMadeThenALighterShadeNeverBecomesDarker(int brightness, int contrast)
	{
		// Arrange

		// Act
		byte[]? curve = ToneCurve.Create(brightness, contrast);

		// Assert
		Assert.NotNull(curve);
		Assert.Equal(curve.Order(), curve);
	}
}
