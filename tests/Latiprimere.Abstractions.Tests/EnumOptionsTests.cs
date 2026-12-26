using Xunit;

namespace Latiprimere.Abstractions.Tests;

/// <summary>
/// The print options set from an enum refuse a value it doesn't define, such as a cast integer, as they are set: none
/// can be sent, and one the printer was never asked for would leave the job to its default.
/// </summary>
public sealed class EnumOptionsTests
{
	[Theory]
	[InlineData(nameof(PrintOptions.Quality), 99)]
	[InlineData(nameof(PrintOptions.Quality), -1)]
	[InlineData(nameof(PrintOptions.Duplex), 99)]
	[InlineData(nameof(PrintOptions.Duplex), -1)]
	[InlineData(nameof(PrintOptions.Orientation), 99)]
	[InlineData(nameof(PrintOptions.ColorMode), 99)]
	[InlineData(nameof(PrintOptions.Scaling), 99)]
	public void GivenAValueTheEnumDoesntDefineWhenSetThenThrowsArgumentOutOfRangeExceptionNamingIt(string property, int value)
	{
		// Arrange (provided by InlineData above)

		// Act
		Func<PrintOptions> create = () => EnumOptionsTests.With(property, value);

		// Assert
		ArgumentOutOfRangeException exception = Assert.Throws<ArgumentOutOfRangeException>(create);
		Assert.Equal(property, exception.ParamName);
	}

	[Fact]
	public void GivenFinishingsWithOneTheEnumDoesntDefineWhenSetThenThrowsArgumentOutOfRangeExceptionNamingThem()
	{
		// Arrange — refused when set, rather than as the job is sent
		Finishing[] finishings = [Finishing.Staple, (Finishing)99];

		// Act
		Func<PrintOptions> create = () => new PrintOptions { Finishings = finishings };

		// Assert
		ArgumentOutOfRangeException exception = Assert.Throws<ArgumentOutOfRangeException>(create);
		Assert.Equal(nameof(PrintOptions.Finishings), exception.ParamName);
	}

	[Fact]
	public void GivenEveryValueTheEnumsDefineWhenSetThenEachIsKept()
	{
		// Arrange
		PrintQuality[] qualities = Enum.GetValues<PrintQuality>();
		DuplexMode[] duplexes = Enum.GetValues<DuplexMode>();
		PageOrientation[] orientations = Enum.GetValues<PageOrientation>();
		ColorMode[] colorModes = Enum.GetValues<ColorMode>();
		ScalingMode[] scalings = Enum.GetValues<ScalingMode>();
		Finishing[] finishings = Enum.GetValues<Finishing>();

		// Act
		PrintQuality[] keptQualities = qualities.Select(quality => new PrintOptions { Quality = quality }.Quality).ToArray();
		DuplexMode[] keptDuplexes = duplexes.Select(duplex => new PrintOptions { Duplex = duplex }.Duplex).ToArray();
		PageOrientation[] keptOrientations = orientations.Select(orientation => new PrintOptions { Orientation = orientation }.Orientation).ToArray();
		ColorMode[] keptColorModes = colorModes.Select(colorMode => new PrintOptions { ColorMode = colorMode }.ColorMode).ToArray();
		ScalingMode[] keptScalings = scalings.Select(scaling => new PrintOptions { Scaling = scaling }.Scaling).ToArray();
		IReadOnlyList<Finishing> keptFinishings = new PrintOptions { Finishings = finishings }.Finishings;

		// Assert
		Assert.Equal(qualities, keptQualities);
		Assert.Equal(duplexes, keptDuplexes);
		Assert.Equal(orientations, keptOrientations);
		Assert.Equal(colorModes, keptColorModes);
		Assert.Equal(scalings, keptScalings);
		Assert.Equal(finishings, keptFinishings);
	}

	/// <summary>
	/// Makes options with one enum setting set to a value, cast from an integer.
	/// </summary>
	/// <param name="property">The setting's name.</param>
	/// <param name="value">The integer.</param>
	/// <returns>The options.</returns>
	private static PrintOptions With(string property, int value)
	{
		return property switch
		{
			nameof(PrintOptions.Quality)     => new PrintOptions { Quality = (PrintQuality)value },
			nameof(PrintOptions.Duplex)      => new PrintOptions { Duplex = (DuplexMode)value },
			nameof(PrintOptions.Orientation) => new PrintOptions { Orientation = (PageOrientation)value },
			nameof(PrintOptions.ColorMode)   => new PrintOptions { ColorMode = (ColorMode)value },
			_                                => new PrintOptions { Scaling = (ScalingMode)value }
		};
	}
}
