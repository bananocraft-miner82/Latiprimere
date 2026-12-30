using System.Globalization;
using Xunit;

namespace Latiprimere.Common.Tests.Papers;

public sealed class UsualPaperTests
{
	[Theory]
	[InlineData("US", "Letter")]
	[InlineData("CA", "Letter")]
	[InlineData("MX", "Letter")]
	[InlineData("PH", "Letter")]
	[InlineData("NL", "A4")]
	[InlineData("GB", "A4")]
	[InlineData("BR", "A4")]
	[InlineData("JP", "A4")]
	public void GivenACountryWhenAskedForItsPaperThenItIsTheOneUsedThere(string country, string expected)
	{
		// Arrange — Canada and Mexico are metric, and use Letter all the same
		RegionInfo region = new RegionInfo(country);

		// Act
		MediaSize paper = UsualPaper.Get(region);

		// Assert
		Assert.Equal(expected, paper.DisplayName);
	}

	[Fact]
	public void GivenThisComputerWhenAskedForItsPaperThenItIsItsCountrys()
	{
		// Arrange
		MediaSize expected = UsualPaper.Get(RegionInfo.CurrentRegion);

		// Act
		MediaSize paper = UsualPaper.GetForThisComputer();

		// Assert
		Assert.Equal(expected, paper);
	}
}
