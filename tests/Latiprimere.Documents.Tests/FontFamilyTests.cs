using Latiprimere.Documents.Fonts;
using Latiprimere.Documents.Tests.Fonts;
using Xunit;

namespace Latiprimere.Documents.Tests;

/// <summary>
/// Font families made from faces (ADR 0089, D8): their faces, those missing made from the regular face, their
/// fallbacks, and their equality; and the standard families, as they were.
/// </summary>
public sealed class FontFamilyTests
{
	[Fact]
	public void GivenAllFourFacesWhenAFamilyIsCreatedThenItHasThemAndIsEmbedded()
	{
		// Arrange
		FontFace regular = TestFonts.NotoSansFace;
		FontFace bold = TestFonts.NotoSansBoldFace;

		// Act
		FontFamily family = FontFamily.Create("Noto Sans", regular, bold, regular, bold);

		// Assert
		Assert.Equal("Noto Sans", family.Name);
		Assert.True(family.IsEmbedded);
		Assert.True(family.HasStyles);
		Assert.Same(regular, family.Regular);
		Assert.Same(bold, family.Bold);
		Assert.Same(regular, family.Italic);
		Assert.Same(bold, family.BoldItalic);
		Assert.Empty(family.Fallbacks);
		Assert.Same(bold.Font, family.GetFont(isBold: true, isItalic: false));
	}

	[Fact]
	public void GivenOnlyARegularFaceWhenAFamilyIsCreatedThenItsOtherFacesAreMadeFromIt()
	{
		// Act
		FontFamily family = FontFamily.Create("Noto Sans", TestFonts.NotoSansFace);

		// Assert — none given, so none reported; each made from the regular face
		Assert.Null(family.Bold);
		Assert.Null(family.Italic);
		Assert.Null(family.BoldItalic);
		Assert.True(family.HasStyles);
		FontFamilyTests.AssertMade(family.GetFont(isBold: true, isItalic: false), TestFonts.NotoSans, isBold: true, isSlanted: false);
		FontFamilyTests.AssertMade(family.GetFont(isBold: false, isItalic: true), TestFonts.NotoSans, isBold: false, isSlanted: true);
		FontFamilyTests.AssertMade(family.GetFont(isBold: true, isItalic: true), TestFonts.NotoSans, isBold: true, isSlanted: true);
	}

	[Fact]
	public void GivenABoldFaceButNoItalicsWhenAFamilyIsCreatedThenBoldItalicIsTheBoldFaceSlanted()
	{
		// Act
		FontFamily family = FontFamily.Create("Noto Sans", TestFonts.NotoSansFace, TestFonts.NotoSansBoldFace);

		// Assert
		FontFamilyTests.AssertMade(family.GetFont(isBold: true, isItalic: true), TestFonts.NotoSansBold, isBold: false, isSlanted: true);
	}

	[Fact]
	public void GivenAnItalicFaceButNoBoldsWhenAFamilyIsCreatedThenBoldItalicIsTheItalicFaceEmboldened()
	{
		// Arrange — Noto Sans Bold standing in for an italic face
		FontFace italic = TestFonts.NotoSansBoldFace;

		// Act
		FontFamily family = FontFamily.Create("Noto Sans", TestFonts.NotoSansFace, italic: italic);

		// Assert
		Assert.Same(italic.Font, family.GetFont(isBold: false, isItalic: true));
		FontFamilyTests.AssertMade(family.GetFont(isBold: true, isItalic: true), italic.Font, isBold: true, isSlanted: false);
	}

	[Fact]
	public void GivenAMadeBoldWhenMeasuredThenItsAdvancesWidenByItsStroke()
	{
		// Arrange
		FontFamily family = FontFamily.Create("Noto Sans", TestFonts.NotoSansFace);
		ushort h = TestFonts.NotoSans.GetGlyph(new System.Text.Rune('H'));

		// Act
		IDocumentFont bold = family.GetFont(isBold: true, isItalic: false);
		IDocumentFont italic = family.GetFont(isBold: false, isItalic: true);

		// Assert — a thirtieth of the size, in thousandths; slanting doesn't move the pen
		Assert.Equal(TestFonts.NotoSans.GetAdvance(h) + (1000.0 / 30), bold.GetAdvance(h), 9);
		Assert.Equal(TestFonts.NotoSans.GetAdvance(h), italic.GetAdvance(h), 9);
		Assert.Equal(TestFonts.NotoSans.CapHeight, bold.CapHeight);
	}

	[Fact]
	public void GivenFacesReadTwiceWhenFamiliesAreCreatedThenTheyAreEqualByContents()
	{
		// Arrange
		FontFace first = FontFace.FromBytes(TestFonts.ReadBytes("NotoSans-Regular.ttf"));
		FontFace second = FontFace.FromBytes(TestFonts.ReadBytes("NotoSans-Regular.ttf"));

		// Act
		FontFamily one = FontFamily.Create("Noto Sans", first);
		FontFamily other = FontFamily.Create("Noto Sans", second);

		// Assert
		Assert.Equal(one, other);
		Assert.True(one == other);
		Assert.Equal(one.GetHashCode(), other.GetHashCode());
	}

	[Fact]
	public void GivenFamiliesThatDifferWhenComparedThenTheyAreNotEqual()
	{
		// Arrange
		FontFamily noto = FontFamily.Create("Noto Sans", TestFonts.NotoSansFace);

		// Act and Assert — by name, by face, by a face given or made, by fallbacks, and from the standard ones
		Assert.NotEqual(noto, FontFamily.Create("Other", TestFonts.NotoSansFace));
		Assert.NotEqual(noto, FontFamily.Create("Noto Sans", TestFonts.NotoSansBoldFace));
		Assert.NotEqual(noto, FontFamily.Create("Noto Sans", TestFonts.NotoSansFace, TestFonts.NotoSansBoldFace));
		Assert.NotEqual(noto, noto.WithFallbacks(TestFonts.ChineseFamily));
		Assert.True(noto != FontFamily.Helvetica);
	}

	[Fact]
	public void GivenFallbacksWhenAddedThenTheyReplaceAnyAndTheFamilyIsOtherwiseTheSame()
	{
		// Arrange
		FontFamily noto = TestFonts.Family;

		// Act
		FontFamily first = noto.WithFallbacks(FontFamily.Symbol);
		FontFamily second = first.WithFallbacks(TestFonts.ChineseFamily, FontFamily.Helvetica);

		// Assert
		Assert.Equal([FontFamily.Symbol], first.Fallbacks);
		Assert.Equal([TestFonts.ChineseFamily, FontFamily.Helvetica], second.Fallbacks);
		Assert.Equal(noto.Name, second.Name);
		Assert.Same(noto.Regular, second.Regular);
		Assert.Equal(noto, second.WithFallbacks());
		Assert.Equal(second, noto.WithFallbacks(TestFonts.ChineseFamily, FontFamily.Helvetica));
	}

	[Fact]
	public void GivenAStandardFamilyWithFallbacksWhenComparedThenItIsNoLongerTheStandardOne()
	{
		// Act
		FontFamily helvetica = FontFamily.Helvetica.WithFallbacks(TestFonts.ChineseFamily);

		// Assert — still Helvetica's fonts
		Assert.NotEqual(FontFamily.Helvetica, helvetica);
		Assert.False(helvetica.IsEmbedded);
		Assert.Null(helvetica.Regular);
		Assert.Same(FontFamily.Helvetica.GetFont(isBold: true, isItalic: false), helvetica.GetFont(isBold: true, isItalic: false));
		Assert.Equal(FontFamily.Helvetica, helvetica.WithFallbacks());
	}

	[Fact]
	public void GivenFallbacksUpToAndPastTheLimitsWhenAddedThenOnlyThoseWithinThemAreAccepted()
	{
		// Arrange — a chain whose fallbacks go 8 families deep, and 32 fallbacks
		FontFamily chain = FontFamily.Times;

		for (int link = 0; link < 8; link++)
		{
			chain = TestFonts.Family.WithFallbacks(chain);
		}

		FontFamily[] many = Enumerable.Repeat(FontFamily.Times, 32).ToArray();

		// Act
		void deeper()
		{
			_ = TestFonts.ChineseFamily.WithFallbacks(chain);
		}

		void more()
		{
			_ = TestFonts.Family.WithFallbacks([.. many, FontFamily.Courier]);
		}

		// Assert
		Assert.Equal(8, FontFamilyTests.Depth(chain));
		Assert.Equal(32, TestFonts.Family.WithFallbacks(many).Fallbacks.Count);
		Assert.Contains("more than 8 families deep", Assert.Throws<ArgumentException>(deeper).Message, StringComparison.Ordinal);
		Assert.Contains("at most 32 fallbacks", Assert.Throws<ArgumentException>(more).Message, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenTheStandardFamiliesWhenReadThenTheyAreAsTheyWere()
	{
		// Act and Assert
		Assert.False(FontFamily.Helvetica.IsEmbedded);
		Assert.True(FontFamily.Times.HasStyles);
		Assert.False(FontFamily.Symbol.HasStyles);
		Assert.False(FontFamily.ZapfDingbats.HasStyles);
		Assert.Equal("Helvetica-BoldOblique", FontFamily.Helvetica.GetFont(isBold: true, isItalic: true).Name);
		Assert.Equal("Times-Roman", FontFamily.Times.GetFont(isBold: false, isItalic: false).Name);
		Assert.Equal("Symbol", FontFamily.Symbol.GetFont(isBold: true, isItalic: true).Name);
	}

	[Theory]
	[InlineData("Helvetica")]
	[InlineData("times")]
	[InlineData("COURIER")]
	[InlineData("Symbol")]
	[InlineData("ZapfDingbats")]
	public void GivenAStandardFamilysNameWhenAFamilyIsCreatedThenItIsRefused(string name)
	{
		// Act
		ArgumentException exception = Assert.Throws<ArgumentException>(() => FontFamily.Create(name, TestFonts.NotoSansFace));

		// Assert — a template names a family by its name, so it can't be a standard one's in any case
		Assert.Equal("name", exception.ParamName);
		Assert.Contains(name, exception.Message, StringComparison.Ordinal);
		Assert.Contains("name of its own", exception.Message, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenANameThatOnlyBeginsLikeAStandardOneWhenAFamilyIsCreatedThenItIsAccepted()
	{
		// Act
		FontFamily family = FontFamily.Create("Helvetica Neue", TestFonts.NotoSansFace);

		// Assert
		Assert.Equal("Helvetica Neue", family.Name);
	}

	[Fact]
	public void GivenBadArgumentsWhenAFamilyIsCreatedThenTheyAreRefused()
	{
		// Act and Assert
		Assert.Throws<ArgumentNullException>(() => FontFamily.Create(null!, TestFonts.NotoSansFace));
		Assert.Throws<ArgumentException>(() => FontFamily.Create(" ", TestFonts.NotoSansFace));
		Assert.Throws<ArgumentNullException>(() => FontFamily.Create("Noto Sans", null!));
		Assert.Throws<ArgumentNullException>(() => TestFonts.Family.WithFallbacks(null!));
		Assert.Throws<ArgumentNullException>(() => TestFonts.Family.WithFallbacks(FontFamily.Times, null!));
	}

	/// <summary>
	/// Checks a font is a face made from another.
	/// </summary>
	/// <param name="font">The font.</param>
	/// <param name="from">The face it should be made from.</param>
	/// <param name="isBold">Whether it should be emboldened.</param>
	/// <param name="isSlanted">Whether it should be slanted.</param>
	private static void AssertMade(IDocumentFont font, OpenTypeFont from, bool isBold, bool isSlanted)
	{
		MadeFace made = Assert.IsType<MadeFace>(font);
		Assert.Same(from, made.Font);
		Assert.Equal(isBold, made.IsBold);
		Assert.Equal(isSlanted, made.IsSlanted);
	}

	/// <summary>
	/// Counts how many families deep a family's fallbacks go.
	/// </summary>
	private static int Depth(FontFamily family)
	{
		return family.Fallbacks.Count == 0 ? 0 : 1 + family.Fallbacks.Max(FontFamilyTests.Depth);
	}
}
