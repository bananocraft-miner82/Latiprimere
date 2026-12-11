using Xunit;

namespace Latiprimere.Abstractions.Tests;

/// <summary>
/// The built-in paper sizes and <see cref="MediaSize.FromPwgName"/> (ADR 0064). <see cref="MediaSize.Custom"/> and
/// the checks on sides are in <see cref="TypedOptionsTests"/>.
/// </summary>
public sealed class MediaSizeTests
{
	/// <summary>Gets each built-in size, with its PWG name, display name and dimensions in millimetres.</summary>
	public static TheoryData<MediaSize, string, string, double, double> BuiltInSizes { get; } = new TheoryData<MediaSize, string, string, double, double>
	{
		{ MediaSize.A3, "iso_a3_297x420mm", "A3", 297, 420 },
		{ MediaSize.A4, "iso_a4_210x297mm", "A4", 210, 297 },
		{ MediaSize.A5, "iso_a5_148x210mm", "A5", 148, 210 },
		{ MediaSize.A6, "iso_a6_105x148mm", "A6", 105, 148 },
		{ MediaSize.Letter, "na_letter_8.5x11in", "Letter", 215.9, 279.4 },
		{ MediaSize.Legal, "na_legal_8.5x14in", "Legal", 215.9, 355.6 },
		{ MediaSize.Tabloid, "na_ledger_11x17in", "Tabloid", 279.4, 431.8 },
		{ MediaSize.Executive, "na_executive_7.25x10.5in", "Executive", 184.15, 266.7 },
		{ MediaSize.EnvelopeDL, "iso_dl_110x220mm", "DL envelope", 110, 220 },
		{ MediaSize.EnvelopeC5, "iso_c5_162x229mm", "C5 envelope", 162, 229 },
		{ MediaSize.Envelope10, "na_number-10_4.125x9.5in", "#10 envelope", 104.78, 241.3 },
		{ MediaSize.Photo4x6, "na_index-4x6_4x6in", "4 × 6 in", 101.6, 152.4 },
		{ MediaSize.Photo5x7, "na_5x7_5x7in", "5 × 7 in", 127, 177.8 },
	};

	[Theory]
	[MemberData(nameof(MediaSizeTests.BuiltInSizes))]
	public void GivenABuiltInSizeWhenReadThenItHasItsPwgNameDisplayNameAndDimensions
	(
		MediaSize size,
		string expectedName,
		string expectedDisplayName,
		double expectedWidth,
		double expectedHeight
	)
	{
		// Arrange — each built-in size, with what it should be (provided by MemberData above)

		// Act
		(string Name, string DisplayName, double Width, double Height) read = (size.Name, size.DisplayName, size.WidthMillimeters, size.HeightMillimeters);

		// Assert
		Assert.Equal((expectedName, expectedDisplayName), (read.Name, read.DisplayName));
		Assert.Equal(expectedWidth, read.Width, 2);
		Assert.Equal(expectedHeight, read.Height, 2);
	}

	[Theory]
	[MemberData(nameof(MediaSizeTests.BuiltInSizes))]
	public void GivenABuiltInSizesNameWhenReadFromItThenGivesTheBuiltInSize
	(
		MediaSize size,
		string name,
		string displayName,
		double width,
		double height
	)
	{
		// Arrange — each built-in size's name (provided by MemberData above); the rest is for the test above
		_ = (displayName, width, height);

		// Act
		MediaSize? read = MediaSize.FromPwgName(name);

		// Assert
		Assert.Same(size, read);
	}

	[Fact]
	public void GivenABuiltInSizeWhenReadTwiceThenItIsTheSameInstance()
	{
		// Arrange
		MediaSize first = MediaSize.A4;

		// Act
		MediaSize second = MediaSize.A4;

		// Assert
		Assert.Same(first, second);
	}

	[Theory]
	[InlineData("jis_b5_182x257mm", "B5 (JIS)", 182.0, 257.0)]
	[InlineData("iso_b5_176x250mm", "B5", 176.0, 250.0)]
	[InlineData("na_super-b_13x19in", "Super B", 330.2, 482.6)]
	[InlineData("custom_102x152mm_102x152mm", "102 × 152 mm", 102.0, 152.0)]
	[InlineData("custom_16x20in_16x20in", "16 × 20 in", 406.4, 508.0)]
	public void GivenANameThatIsntBuiltInWhenReadThenGivesItsSizeWithADisplayNameFromIt
	(
		string name,
		string expectedDisplayName,
		double expectedWidth,
		double expectedHeight
	)
	{
		// Arrange — standard and custom names in both units (provided by InlineData above)

		// Act
		MediaSize? size = MediaSize.FromPwgName(name);

		// Assert
		Assert.NotNull(size);
		Assert.Equal((name, expectedDisplayName), (size.Name, size.DisplayName));
		Assert.Equal(expectedWidth, size.WidthMillimeters, 2);
		Assert.Equal(expectedHeight, size.HeightMillimeters, 2);
	}

	[Theory]
	[InlineData("")]
	[InlineData("auto")]
	[InlineData("A4")]
	[InlineData("iso_a4")]
	[InlineData("iso_a4_210x297cm")]
	[InlineData("custom_min_25.4x25.4mm")]
	[InlineData("roll_max_36x1188in")]
	[InlineData("custom_zero_0x297mm")]
	[InlineData("iso_a4_٢١٠x٢٩٧mm")]
	[InlineData("iso_a4_２１０x２９７mm")]
	public void GivenANameThatIsntOneSizeWhenReadThenReturnsNull(string name)
	{
		// Arrange — empty, a keyword, a display name, no dimensions, an unknown unit, two limits, a size no paper
		// has, and dimensions in Arabic-Indic and full-width digits, which aren't PWG's (provided by InlineData above)

		// Act
		MediaSize? size = MediaSize.FromPwgName(name);

		// Assert
		Assert.Null(size);
	}

	[Fact]
	public void GivenNullWhenReadFromAPwgNameThenThrowsArgumentNullException()
	{
		// Arrange
		string name = null!;

		// Act
		Func<MediaSize?> read = () => MediaSize.FromPwgName(name);

		// Assert
		Assert.Throws<ArgumentNullException>(read);
	}
}
