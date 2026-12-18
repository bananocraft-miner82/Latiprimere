using Xunit;

namespace Latiprimere.Abstractions.Tests;

/// <summary>
/// Resolution and pages per sheet as typed options (ADR 0083).
/// </summary>
public sealed class ResolutionAndPagesPerSheetTests
{
	[Theory]
	[InlineData(0, 600)]
	[InlineData(600, 0)]
	[InlineData(-1, 600)]
	public void GivenDotsBelowOneWhenResolutionMadeThenThrowsArgumentOutOfRangeException(int across, int down)
	{
		// Arrange (provided by InlineData above)

		// Act
		Func<object> create = () => new PrintResolution(across, down);

		// Assert
		Assert.Throws<ArgumentOutOfRangeException>(create);
	}

	[Fact]
	public void GivenResolutionsWhenWrittenAsTextThenTheyReadAsPrintersListThem()
	{
		// Arrange
		PrintResolution same = PrintResolution.Symmetric(600);
		PrintResolution finerDown = new PrintResolution(600, 1200);

		// Act
		(string symmetric, string asymmetric) = (same.ToString(), finerDown.ToString());

		// Assert
		Assert.Equal(("600", "600x1200"), (symmetric, asymmetric));
		Assert.Equal(new PrintResolution(600, 600), same);
	}

	[Fact]
	public void GivenDefaultOptionsWhenReadThenThePrintersResolutionAndOnePagePerSheetAreUsed()
	{
		// Arrange
		PrintOptions options = PrintOptions.Default;

		// Act
		(PrintResolution? resolution, int pagesPerSheet) = (options.Resolution, options.PagesPerSheet);

		// Assert
		Assert.Null(resolution);
		Assert.Equal(1, pagesPerSheet);
		Assert.Equal(100, PrintOptions.MaximumPagesPerSheet);
	}

	[Fact]
	public void GivenDefaultResolutionWhenSetThenThrowsArgumentOutOfRangeException()
	{
		// Arrange
		PrintResolution none = default;

		// Act
		Func<PrintOptions> create = () => new PrintOptions { Resolution = none };

		// Assert
		ArgumentOutOfRangeException exception = Assert.Throws<ArgumentOutOfRangeException>(create);
		Assert.Equal(nameof(PrintOptions.Resolution), exception.ParamName);
	}

	[Theory]
	[InlineData(1)]
	[InlineData(3)]
	[InlineData(4)]
	[InlineData(7)]
	[InlineData(100)]
	public void GivenAnyCountFromOneToTheMaximumWhenSetThenItIsKept(int count)
	{
		// Arrange (provided by InlineData above)

		// Act
		PrintOptions options = new PrintOptions { PagesPerSheet = count };

		// Assert
		Assert.Equal(count, options.PagesPerSheet);
	}

	[Theory]
	[InlineData(0)]
	[InlineData(-2)]
	[InlineData(101)]
	public void GivenCountOutOfRangeWhenSetThenThrowsArgumentOutOfRangeException(int count)
	{
		// Arrange (provided by InlineData above)

		// Act
		Func<PrintOptions> create = () => new PrintOptions { PagesPerSheet = count };

		// Assert
		ArgumentOutOfRangeException exception = Assert.Throws<ArgumentOutOfRangeException>(create);
		Assert.Equal(nameof(PrintOptions.PagesPerSheet), exception.ParamName);
	}

	[Fact]
	public void GivenNewCapabilitiesWhenReadThenNoResolutionsOrCountsAreListed()
	{
		// Arrange
		PrinterCapabilities capabilities = new PrinterCapabilities();

		// Act
		(int resolutions, int counts) = (capabilities.Resolutions.Count, capabilities.PagesPerSheet.Count);

		// Assert
		Assert.Equal((0, 0), (resolutions, counts));
		Assert.Null(capabilities.DefaultResolution);
		Assert.Null(capabilities.MaxPagesPerSheet);
	}
}
