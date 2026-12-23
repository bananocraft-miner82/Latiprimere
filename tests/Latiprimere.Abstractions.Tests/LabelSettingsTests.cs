using Xunit;

namespace Latiprimere.Abstractions.Tests;

/// <summary>
/// A label printer's darkness, print speed and media tracking as typed options (ADR 0084).
/// </summary>
public sealed class LabelSettingsTests
{
	[Fact]
	public void GivenDefaultOptionsWhenReadThenNoLabelSettingIsSent()
	{
		// Arrange
		PrintOptions options = PrintOptions.Default;

		// Act
		(int? darkness, double? speed, MediaTracking tracking) = (options.Darkness, options.PrintSpeed, options.MediaTracking);

		// Assert
		Assert.Null(darkness);
		Assert.Null(speed);
		Assert.Equal(MediaTracking.PrinterDefault, tracking);
	}

	[Fact]
	public void GivenDefaultCapabilitiesWhenReadThenTheyListNoLabelSettings()
	{
		// Arrange
		PrinterCapabilities capabilities = new PrinterCapabilities();

		// Act
		int? levels = capabilities.DarknessLevels;

		// Assert
		Assert.Null(levels);
		Assert.Empty(capabilities.PrintSpeeds);
		Assert.Empty(capabilities.MediaTrackings);
	}

	[Theory]
	[InlineData(-100)]
	[InlineData(0)]
	[InlineData(100)]
	public void GivenADarknessInsideTheRangeWhenSetThenItIsKept(int darkness)
	{
		// Arrange (provided by InlineData above)

		// Act
		PrintOptions options = new PrintOptions { Darkness = darkness };

		// Assert
		Assert.Equal(darkness, options.Darkness);
	}

	[Theory]
	[InlineData(-101)]
	[InlineData(101)]
	[InlineData(int.MinValue)]
	public void GivenADarknessOutsideTheRangeWhenSetThenThrowsArgumentOutOfRangeException(int darkness)
	{
		// Arrange (provided by InlineData above)

		// Act
		Func<PrintOptions> create = () => new PrintOptions { Darkness = darkness };

		// Assert
		ArgumentOutOfRangeException exception = Assert.Throws<ArgumentOutOfRangeException>(create);
		Assert.Equal(nameof(PrintOptions.Darkness), exception.ParamName);
	}

	[Theory]
	[InlineData(0.01)]
	[InlineData(101.6)]
	[InlineData(10_000)]
	public void GivenAPrintSpeedInsideTheRangeWhenSetThenItIsKept(double speed)
	{
		// Arrange (provided by InlineData above)

		// Act
		PrintOptions options = new PrintOptions { PrintSpeed = speed };

		// Assert
		Assert.Equal(speed, options.PrintSpeed);
	}

	[Theory]
	[InlineData(0)]
	[InlineData(0.009)]
	[InlineData(-50)]
	[InlineData(10_000.01)]
	[InlineData(double.NaN)]
	[InlineData(double.PositiveInfinity)]
	public void GivenAPrintSpeedOutsideTheRangeWhenSetThenThrowsArgumentOutOfRangeException(double speed)
	{
		// Arrange (provided by InlineData above)

		// Act
		Func<PrintOptions> create = () => new PrintOptions { PrintSpeed = speed };

		// Assert
		ArgumentOutOfRangeException exception = Assert.Throws<ArgumentOutOfRangeException>(create);
		Assert.Equal(nameof(PrintOptions.PrintSpeed), exception.ParamName);
	}

	[Fact]
	public void GivenLabelSettingsWhenWrittenAsTextThenEachIsShown()
	{
		// Arrange
		PrintOptions options = new PrintOptions { Darkness = 20, PrintSpeed = 50, MediaTracking = MediaTracking.Gap };

		// Act
		string text = options.ToString();

		// Assert
		Assert.Contains("Darkness = 20", text, StringComparison.Ordinal);
		Assert.Contains("PrintSpeed = 50", text, StringComparison.Ordinal);
		Assert.Contains("MediaTracking = Gap", text, StringComparison.Ordinal);
	}

	[Theory]
	[InlineData(25.4, true)]
	[InlineData(50.8, true)]
	[InlineData(304.8, true)]
	[InlineData(25.39, false)]
	[InlineData(304.81, false)]
	public void GivenARangeOfSpeedsWhenASpeedIsCheckedThenOnlyOneInsideIt(double speed, bool expected)
	{
		// Arrange — LPrint's ZPL range, one to twelve inches a second (provided by InlineData above)
		PrintSpeedRange range = new PrintSpeedRange { MinMillimetersPerSecond = 25.4, MaxMillimetersPerSecond = 304.8 };

		// Act
		bool inside = range.Contains(speed);

		// Assert
		Assert.Equal(expected, inside);
	}

	[Theory]
	[InlineData(200.004, true)]  // Sent as 20000 hundredths, the fastest
	[InlineData(200.005, false)] // Sent as 20001, past it, though within half a hundredth
	[InlineData(1.0051, true)]   // Sent as 101, the slowest
	[InlineData(1.004, false)]   // Sent as 100
	[InlineData(double.NaN, false)]
	public void GivenASpeedNearTheEdgeWhenCheckedThenItIsJudgedAsTheHundredthsItIsSentAs(double speed, bool expected)
	{
		// Arrange — a printer listing 101 to 20000 hundredths of a millimetre a second (provided by InlineData above)
		PrintSpeedRange range = new PrintSpeedRange { MinMillimetersPerSecond = 1.01, MaxMillimetersPerSecond = 200 };

		// Act
		bool inside = range.Contains(speed);

		// Assert
		Assert.Equal(expected, inside);
	}
}
