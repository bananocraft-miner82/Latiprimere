using System.Text;
using Latiprimere.Documents.Fonts;
using Latiprimere.Documents.Tests.Fonts;
using Latiprimere.Documents.Text;
using Xunit;

namespace Latiprimere.Documents.Tests.Text;

/// <summary>
/// Characters taken from a family's fallbacks (ADR 0089, D8), refused or replaced when no family has them (D6), and
/// letters written with combining marks composed first (D6).
/// </summary>
public sealed class FontFallbackTests
{
	private static readonly TextStyle NotoWithChinese = TextStyle.Default.WithFamily(TestFonts.Family.WithFallbacks(TestFonts.ChineseFamily));

	[Fact]
	public void GivenLatinTextWithChineseWhenLaidOutThenEachPartIsInTheFontThatHasItInAFragmentOfItsOwn()
	{
		// Act
		TextBlock block = TextLayout.Layout([new StyledText("Hello, 世界!", FontFallbackTests.NotoWithChinese)], double.PositiveInfinity);

		// Assert
		IReadOnlyList<TextFragment> fragments = block.Lines[0].Fragments;
		Assert.Equal(["Hello, ", "世界", "!"], fragments.Select(FontFallbackTests.TextOf));
		Assert.Same(TestFonts.NotoSans, fragments[0].Font);
		Assert.Same(TestFonts.NotoSansSC, fragments[1].Font);
		Assert.Same(TestFonts.NotoSans, fragments[2].Font);
		Assert.Equal(fragments.Sum(fragment => fragment.Width), block.Width, 9);
	}

	[Fact]
	public void GivenBoldTextWhenAFallbackHasTheCharacterThenItIsInTheFallbacksBoldFace()
	{
		// Act — the Chinese family's bold is made from its regular face
		List<ShapedCharacter> shaped = TextShaper.Shape([new StyledText("A世", FontFallbackTests.NotoWithChinese.Bold())]);

		// Assert
		Assert.Same(TestFonts.NotoSansBold, shaped[0].Font);
		MadeFace made = Assert.IsType<MadeFace>(shaped[1].Font);
		Assert.Same(TestFonts.NotoSansSC, made.Font);
		Assert.True(made.IsBold);
	}

	[Fact]
	public void GivenAStandardFamilyWithAFallbackWhenShapedThenItsOwnCharactersStayInIt()
	{
		// Arrange
		TextStyle style = TextStyle.Default.WithFamily(FontFamily.Helvetica.WithFallbacks(TestFonts.ChineseFamily));

		// Act
		List<ShapedCharacter> shaped = TextShaper.Shape([new StyledText("Caf\u00E9 世", style)]);

		// Assert
		Assert.All(shaped.Take(5), character => Assert.IsType<StandardFontMetrics>(character.Font));
		Assert.Same(TestFonts.NotoSansSC, shaped[5].Font);
	}

	[Fact]
	public void GivenAFallbacksOwnFallbackWhenShapedThenItIsNotFollowed()
	{
		// Arrange — Noto Sans falls back to Helvetica, which falls back to Noto Sans SC
		TextStyle style = TextStyle.Default.WithFamily(TestFonts.Family.WithFallbacks(FontFamily.Helvetica.WithFallbacks(TestFonts.ChineseFamily)));

		// Act and Assert
		Assert.Throws<ArgumentException>(() => TextShaper.Shape([new StyledText("世", style)]));
	}

	[Fact]
	public void GivenACharacterNoFontHasWhenShapedThenTheMessageNamesEveryFontTried()
	{
		// Arrange — a Thai letter
		StyledText text = new StyledText("Hi \u0E01", FontFallbackTests.NotoWithChinese);

		// Act
		ArgumentException exception = Assert.Throws<ArgumentException>(() => TextShaper.Shape([text]));

		// Assert
		Assert.Contains("U+0E01", exception.Message, StringComparison.Ordinal);
		Assert.Contains("position 3", exception.Message, StringComparison.Ordinal);
		Assert.Contains("Noto Sans Regular, " + TestFonts.NotoSansSC.Name, exception.Message, StringComparison.Ordinal);
		Assert.Contains("WithFallbacks", exception.Message, StringComparison.Ordinal);
		Assert.Contains("MissingCharacter", exception.Message, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenAMissingCharacterOnlyAFallbackHasWhenACharacterIsMissingThenItIsTakenFromTheFallback()
	{
		// Arrange — 〓, the geta mark, which Noto Sans hasn't got
		TextStyle style = FontFallbackTests.NotoWithChinese.WithMissingCharacter('\u3013');
		Assert.False(TestFonts.NotoSans.TryEncode(new Rune('\u3013'), out _));

		// Act
		List<ShapedCharacter> shaped = TextShaper.Shape([new StyledText("a\u0E01", style)]);

		// Assert
		Assert.Equal(new Rune('\u3013'), shaped[1].Character);
		Assert.Same(TestFonts.NotoSansSC, shaped[1].Font);
	}

	[Fact]
	public void GivenAKernedPairWhenItsCharactersAreInDifferentFontsThenTheyAreNotKerned()
	{
		// Arrange — the first font kerns its A against its glyph 2, which in the second font is B
		TestFontBuilder first = new TestFontBuilder();
		ushort a = first.Add('A', 600);
		ushort v = first.Add('V', 600);
		first.KernTablePairs.Add((a, v, -100));
		TestFontBuilder second = new TestFontBuilder();
		second.Add('X', 600);
		ushort b = second.Add('B', 600);
		Assert.Equal(v, b);
		FontFamily family = FontFamily.Create("First", FontFace.FromBytes(first.Build())).WithFallbacks(FontFamily.Create("Second", FontFace.FromBytes(second.Build())));

		// Act
		List<ShapedCharacter> kerned = TextShaper.Shape([new StyledText("AV", TextStyle.Default.WithFamily(family))]);
		List<ShapedCharacter> unkerned = TextShaper.Shape([new StyledText("AB", TextStyle.Default.WithFamily(family))]);

		// Assert
		Assert.Equal(-100, kerned[1].KerningUnits);
		Assert.Equal(0, unkerned[1].KerningUnits);
	}

	[Fact]
	public void GivenALetterWrittenWithACombiningAccentWhenShapedThenItIsTheComposedLetter()
	{
		// Arrange — e and a combining acute, which Helvetica can show only as é
		StyledText text = new StyledText("Cafe\u0301", TextStyle.Default);

		// Act
		List<ShapedCharacter> shaped = TextShaper.Shape([text]);

		// Assert
		Assert.Equal("Caf\u00E9", string.Concat(shaped.Select(character => character.Character.ToString())));
	}

	[Fact]
	public void GivenACharacterFormCWouldChangeOnItsOwnWhenShapedThenItIsLeftAsWritten()
	{
		// Arrange — the Angstrom sign, which Form C makes Å, and a CJK compatibility ideograph, which it makes a unified
		// one that looks different in Japanese; neither follows a combining mark
		StyledText text = new StyledText("\u212B\uF900", TextStyle.Default.WithMissingCharacter('?'));

		// Act
		List<ShapedCharacter> shaped = TextShaper.Shape([text]);

		// Assert — Helvetica has neither, so both are replaced, not composed
		Assert.Equal("??", string.Concat(shaped.Select(character => character.Character.ToString())));
	}

	[Fact]
	public void GivenACombiningMarkWithNoComposedLetterWhenShapedThenItFollowsItsBase()
	{
		// Arrange — q has no precomposed acute, so the mark stays after it, unpositioned
		StyledText text = new StyledText("q\u0301", TextStyle.Default.WithFamily(TestFonts.Family));

		// Act
		List<ShapedCharacter> shaped = TextShaper.Shape([text]);

		// Assert
		Assert.Equal([new Rune('q'), new Rune('\u0301')], shaped.Select(character => character.Character));
	}

	[Fact]
	public void GivenALoneSurrogateBesideACombiningMarkWhenShapedThenItIsReplacedAsBefore()
	{
		// Arrange
		StyledText text = new StyledText("\uD800\u0301e\u0301", TextStyle.Default.WithMissingCharacter('?'));

		// Act
		List<ShapedCharacter> shaped = TextShaper.Shape([text]);

		// Assert — the lone surrogate's cluster can't be composed, so it and its mark are each replaced; the e is
		Assert.Equal("??\u00E9", string.Concat(shaped.Select(character => character.Character.ToString())));
	}

	[Fact]
	public void GivenALineEndingInAFallbacksCharactersWhenEllipsizedPastThemThenTheEllipsisIsInItsOwnFontsFragment()
	{
		// Arrange — "Hello " in Noto Sans, then Chinese in Noto Sans SC, cut to "Hello" and the ellipsis: at 10 points,
		// a Chinese character and the ellipsis are about 10 points each, so only the ellipsis fits after the space
		TextBlock block = TextLayout.Layout([new StyledText("Hello 世界世界世界", FontFallbackTests.NotoWithChinese)], double.PositiveInfinity);
		TextLine line = block.Lines[0];
		Assert.Equal(2, line.Fragments.Count);

		// Act
		TextLine cut = TextLayout.Ellipsize(line, line.Fragments[0].Width + 12);

		// Assert — each code is its own fragment's font's
		Assert.Equal("Hello", FontFallbackTests.TextOf(cut.Fragments[0]));
		Assert.Same(TestFonts.NotoSans, cut.Fragments[0].Font);
		Assert.Same(TestFonts.NotoSansSC, cut.Fragments[^1].Font);
		Assert.Matches(@"^(\u2026|\.\.\.)$", FontFallbackTests.TextOf(cut.Fragments[^1]));

		foreach (TextFragment fragment in cut.Fragments)
		{
			for (int index = 0; index < fragment.Codes.Count; index++)
			{
				Assert.True(fragment.Font.TryEncode(fragment.Characters[index], out ushort code));
				Assert.Equal(code, fragment.Codes[index]);
			}
		}
	}

	/// <summary>
	/// Gets a fragment's text.
	/// </summary>
	/// <param name="fragment">The fragment.</param>
	/// <returns>Its characters.</returns>
	private static string TextOf(TextFragment fragment)
	{
		return string.Concat(fragment.Characters.Select(character => character.ToString()));
	}
}
