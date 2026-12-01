using Xunit;

namespace Latiprimere.Abstractions.Tests;

public sealed class PwgMediaNameParserTests
{
	[Theory]
	[InlineData("iso_a4_210x297mm", "a4", "A4")]
	[InlineData("na_number-10_4.125x9.5in", "number-10", "Number 10")]
	[InlineData("iso_dl_110x220mm", "dl", "DL")]
	[InlineData("na_index-4x6_4x6in", "index-4x6", "Index 4x6")]
	[InlineData("custom_min_25.4x25.4mm", "min", "25.4 × 25.4 mm")]
	[InlineData("om_large_photo_paper_100x150mm", "large_photo_paper", "Large Photo Paper")]
	public void GivenASelfDescribingNameWhenReadThenGivesItsSizeNameAndADisplayNameMadeFromIt
	(
		string name,
		string expectedSizeName,
		string expectedDisplayName
	)
	{
		// Arrange — names with codes, words, dimensions, a limit and underscores (provided by InlineData above)

		// Act
		(MediaSize Size, string SizeName)? read = PwgMediaNameParser.Read(name);

		// Assert
		Assert.NotNull(read);
		Assert.Equal((expectedSizeName, expectedDisplayName), (read.Value.SizeName, read.Value.Size.DisplayName));
	}

	[Theory]
	[InlineData("custom_x_99999999999999999999999999999999x1mm")]
	[InlineData("custom_x_1x1.99999999999999999999999999999mm")]
	[InlineData("custom_long_100x200000mm")]
	[InlineData("iso_a4_210x297cm")]
	public void GivenDimensionsThatArentAPapersWhenReadThenReturnsNull(string name)
	{
		// Arrange — too many digits, longer than 100 metres, and an unknown unit (provided by InlineData above)

		// Act
		(MediaSize Size, string SizeName)? read = PwgMediaNameParser.Read(name);

		// Assert
		Assert.Null(read);
	}
}
