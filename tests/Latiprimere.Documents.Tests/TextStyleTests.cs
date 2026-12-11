using Xunit;

namespace Latiprimere.Documents.Tests;

/// <summary>
/// Text styles: their defaults, each <c>With…</c> method giving a new style, and the limits they keep.
/// </summary>
public sealed class TextStyleTests
{
	[Fact]
	public void GivenTheDefaultStyleWhenReadThenItIsHelveticaAtTenPointsInBlack()
	{
		// Arrange
		TextStyle style = TextStyle.Default;

		// Act and Assert
		Assert.Equal(FontFamily.Helvetica, style.Family);
		Assert.Equal(10, style.Size);
		Assert.Equal(Color.Black, style.Color);
		Assert.Equal(1.2, style.LineHeight);
		Assert.Equal(Length.Zero, style.LetterSpacing);
		Assert.True(style.Kerning);
		Assert.False(style.IsBold || style.IsItalic || style.IsUnderlined || style.IsStrikethrough);
		Assert.Null(style.MissingCharacter);
	}

	[Fact]
	public void GivenAStyleWhenChangedThenANewStyleHasTheChangesAndTheOldIsUnchanged()
	{
		// Arrange
		TextStyle original = TextStyle.Default;

		// Act
		TextStyle changed = original
			.WithFamily(FontFamily.Times).WithSize(18).Bold().Italic().Underline().Strikethrough()
			.WithColor(Color.FromHex("#C00000")).WithLineHeight(1.5).WithLetterSpacing(Length.FromPoints(1))
			.WithKerning(false).WithMissingCharacter('?');

		// Assert
		Assert.Equal(TextStyle.Default, original);
		Assert.Equal(FontFamily.Times, changed.Family);
		Assert.Equal(18, changed.Size);
		Assert.True(changed.IsBold && changed.IsItalic && changed.IsUnderlined && changed.IsStrikethrough);
		Assert.Equal(Color.FromRgb(0xC0, 0, 0), changed.Color);
		Assert.Equal(1.5, changed.LineHeight);
		Assert.Equal(1, changed.LetterSpacing.Points);
		Assert.False(changed.Kerning);
		Assert.Equal('?', changed.MissingCharacter);
		Assert.False(changed.Regular().IsBold || changed.Regular().IsItalic);
	}

	[Fact]
	public void GivenTwoStylesWithTheSameValuesWhenComparedThenTheyAreEqual()
	{
		// Arrange
		TextStyle first = TextStyle.Default.WithSize(12).Bold();

		// Act
		TextStyle second = TextStyle.Default.Bold().WithSize(12);

		// Assert
		Assert.Equal(first, second);
		Assert.Equal(first.GetHashCode(), second.GetHashCode());
	}

	[Theory]
	[InlineData(0)]
	[InlineData(-1)]
	[InlineData(1000.5)]
	[InlineData(double.NaN)]
	[InlineData(double.PositiveInfinity)]
	public void GivenASizeOutsideTheLimitsWhenSetThenThrowsArgumentOutOfRange(double size)
	{
		// Arrange (provided by InlineData above)

		// Act
		Action set = () => TextStyle.Default.WithSize(size);

		// Assert
		Assert.Throws<ArgumentOutOfRangeException>(set);
	}

	[Theory]
	[InlineData(0)]
	[InlineData(-0.5)]
	[InlineData(10.5)]
	[InlineData(double.NaN)]
	public void GivenALineHeightOutsideTheLimitsWhenSetThenThrowsArgumentOutOfRange(double lineHeight)
	{
		// Arrange (provided by InlineData above)

		// Act
		Action set = () => TextStyle.Default.WithLineHeight(lineHeight);

		// Assert
		Assert.Throws<ArgumentOutOfRangeException>(set);
	}

	[Fact]
	public void GivenNoFamilyWhenSetThenThrowsArgumentNull()
	{
		// Arrange
		FontFamily family = null!;

		// Act
		Action set = () => TextStyle.Default.WithFamily(family);

		// Assert
		Assert.Throws<ArgumentNullException>(set);
	}
}
