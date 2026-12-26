using System.Text;
using Latiprimere.Documents.Tests.Fonts;
using Latiprimere.Documents.Text;
using Xunit;

namespace Latiprimere.Documents.Tests.Text;

/// <summary>
/// Lines broken between ideographs and kana (ADR 0089, D7), never before closing punctuation and small kana nor after
/// opening punctuation, and Latin text broken as it was.
/// </summary>
public sealed class LineBreakingTests
{
	// Noto Sans SC at 10 points: each ideograph, kana and full-width form 10 points wide
	private static readonly TextStyle Chinese = TextStyle.Default.WithFamily(TestFonts.ChineseFamily).WithSize(10);

	[Theory]
	[InlineData("漢", "字", true)]
	[InlineData("漢", "。", false)]
	[InlineData("。", "漢", true)]
	[InlineData("、", "か", true)]
	[InlineData("「", "漢", false)]
	[InlineData("漢", "「", true)]
	[InlineData("漢", "」", false)]
	[InlineData("か", "ゃ", false)]
	[InlineData("カ", "ー", false)]
	[InlineData("漢", "\uFF01", false)]
	[InlineData("漢", "\uFF08", true)]
	[InlineData("\uFF08", "漢", false)]
	[InlineData("a", "漢", true)]
	[InlineData("漢", "a", true)]
	[InlineData("“", "漢", false)]
	[InlineData("漢", "”", false)]
	[InlineData("漢", ",", false)]
	[InlineData("a", "b", false)]
	[InlineData("a", ",", false)]
	[InlineData(",", "b", false)]
	[InlineData("(", "b", false)]
	[InlineData("a", "(", false)]
	[InlineData("한", "국", false)]
	[InlineData("\U00020000", "漢", true)]
	public void GivenTwoCharactersWhenAskedThenALineMayBreakBetweenThemAsUax14Says(string before, string after, bool expected)
	{
		// Act
		bool canBreak = LineBreaking.CanBreakBetween(Rune.GetRuneAt(before, 0), Rune.GetRuneAt(after, 0));

		// Assert
		Assert.Equal(expected, canBreak);
	}

	[Fact]
	public void GivenChineseWiderThanTheLineWhenLaidOutThenItBreaksBetweenIdeographs()
	{
		// Act — five ideographs to a line
		TextBlock block = TextLayout.Layout([new StyledText("汉字测试你好世界", LineBreakingTests.Chinese)], 50);

		// Assert
		Assert.Equal(["汉字测试你", "好世界"], LineBreakingTests.Lines(block));
		Assert.All(block.Lines, line => Assert.True(line.Width <= 50 + 1e-9));
	}

	[Fact]
	public void GivenAFullStopThatWouldStartALineWhenLaidOutThenTheIdeographBeforeItGoesWithIt()
	{
		// Act — four to a line, the full stop fifth
		TextBlock block = TextLayout.Layout([new StyledText("你好世界。", LineBreakingTests.Chinese)], 40);

		// Assert
		Assert.Equal(["你好世", "界。"], LineBreakingTests.Lines(block));
	}

	[Fact]
	public void GivenOpeningAndClosingBracketsWhenLaidOutThenNeitherIsLeftAloneAtABreak()
	{
		// Act — three to a line
		TextBlock block = TextLayout.Layout([new StyledText("你好「世界」", LineBreakingTests.Chinese)], 30);

		// Assert
		Assert.Equal(["你好", "「世", "界」"], LineBreakingTests.Lines(block));
	}

	[Fact]
	public void GivenSmallKanaWhenTheyWouldStartALineThenTheSyllableStaysWhole()
	{
		// Act — きゃ is one syllable, written with a small ゃ; two to a line
		TextBlock block = TextLayout.Layout([new StyledText("おきゃく", LineBreakingTests.Chinese)], 20);

		// Assert
		Assert.Equal(["お", "きゃ", "く"], LineBreakingTests.Lines(block));
	}

	[Fact]
	public void GivenLatinTextAndChineseWhenLaidOutThenALineMayBreakBetweenThemButNotWithinTheWord()
	{
		// Arrange — Latin in Noto Sans, Chinese from its fallback
		TextStyle style = TextStyle.Default.WithFamily(TestFonts.Family.WithFallbacks(TestFonts.ChineseFamily)).WithSize(10);
		double hello = TextLayout.Layout([new StyledText("Hello", style)], double.PositiveInfinity).Width;

		// Act — room for Hello and one ideograph
		TextBlock block = TextLayout.Layout([new StyledText("Hello世界", style)], hello + 10);

		// Assert
		Assert.Equal(["Hello世", "界"], LineBreakingTests.Lines(block));
	}

	/// <summary>
	/// Gets each line's text.
	/// </summary>
	/// <param name="block">The text, laid out.</param>
	/// <returns>Each line's characters.</returns>
	private static List<string> Lines(TextBlock block)
	{
		return block.Lines.Select(line => string.Concat(line.Fragments.SelectMany(fragment => fragment.Characters).Select(character => character.ToString()))).ToList();
	}
}
