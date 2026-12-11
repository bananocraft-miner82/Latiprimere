using Latiprimere.Documents.Text;
using Xunit;

namespace Latiprimere.Documents.Tests.Text;

/// <summary>
/// Text broken into lines: at spaces, after hyphens, at soft hyphens and line breaks, and between characters only
/// when a word is wider than the line. Widths come from Adobe's: in Helvetica at 10 points, H is 7.22 points, a space
/// 2.78 and a hyphen 3.33; A and V are 6.67 each, and 0.7 closer as a pair.
/// </summary>
public sealed class TextLayoutTests
{
	private const double H = 7.22;      // H in Helvetica at 10 points
	private const double Space = 2.78;  // A space
	private const double Hyphen = 3.33; // A hyphen

	[Fact]
	public void GivenTextWithRoomWhenLaidOutThenItIsOneLineAsWideAsItsCharacters()
	{
		// Arrange
		StyledText text = new StyledText("HH HH", TextStyle.Default);

		// Act
		TextBlock block = TextLayout.Layout([text], double.PositiveInfinity);

		// Assert
		TextLine line = Assert.Single(block.Lines);
		Assert.Equal((4 * TextLayoutTests.H) + TextLayoutTests.Space, line.Width, 9);
		Assert.True(line.EndsParagraph);
		Assert.Equal(1, line.SpaceCount);
	}

	[Theory]
	[InlineData(20, new[] { "HH", "HH" })]
	[InlineData(31.66, new[] { "HH HH" })]
	[InlineData(31.65, new[] { "HH", "HH" })]
	public void GivenTextWiderThanTheLineWhenLaidOutThenItBreaksAtTheSpace(double width, string[] expected)
	{
		// Arrange (provided by InlineData above)
		StyledText text = new StyledText("HH HH", TextStyle.Default);

		// Act
		TextBlock block = TextLayout.Layout([text], width);

		// Assert
		Assert.Equal(expected, TextLayoutTests.ReadLines(block));
		Assert.All(block.Lines.SkipLast(1), line => Assert.False(line.EndsParagraph));
		Assert.True(block.Lines[^1].EndsParagraph);
	}

	[Fact]
	public void GivenSpacesAtALinesEndWhenLaidOutThenTheyHangUnmeasured()
	{
		// Arrange
		StyledText text = new StyledText("HH    ", TextStyle.Default);

		// Act
		TextBlock block = TextLayout.Layout([text], 15);

		// Assert
		TextLine line = Assert.Single(block.Lines);
		Assert.Equal(2 * TextLayoutTests.H, line.Width, 9);
		Assert.Equal(0, line.SpaceCount);
	}

	[Fact]
	public void GivenSpacesWhereALineWrapsWhenLaidOutThenTheNextLineDoesntStartWithThem()
	{
		// Arrange
		StyledText text = new StyledText("HH   HH", TextStyle.Default);

		// Act
		TextBlock block = TextLayout.Layout([text], 20);

		// Assert
		Assert.Equal(["HH", "HH"], TextLayoutTests.ReadLines(block));
	}

	[Fact]
	public void GivenAWordWiderThanTheLineWhenLaidOutThenItBreaksBetweenCharacters()
	{
		// Arrange — three Hs are 21.66 points
		StyledText text = new StyledText("HHHHHHH", TextStyle.Default);

		// Act
		TextBlock block = TextLayout.Layout([text], 20);

		// Assert
		Assert.Equal(["HH", "HH", "HH", "H"], TextLayoutTests.ReadLines(block));
	}

	[Fact]
	public void GivenALineNarrowerThanOneCharacterWhenLaidOutThenEachLineStillTakesOne()
	{
		// Arrange
		StyledText text = new StyledText("HHH", TextStyle.Default);

		// Act
		TextBlock block = TextLayout.Layout([text], 1);

		// Assert
		Assert.Equal(["H", "H", "H"], TextLayoutTests.ReadLines(block));
	}

	[Fact]
	public void GivenAHyphenatedWordWhenItDoesntFitThenItBreaksAfterTheHyphen()
	{
		// Arrange — HH- is 17.77 points, and one more H would make 24.99
		StyledText text = new StyledText("HH-HH", TextStyle.Default);

		// Act
		TextBlock block = TextLayout.Layout([text], 22);

		// Assert
		Assert.Equal(["HH-", "HH"], TextLayoutTests.ReadLines(block));
		Assert.Equal((2 * TextLayoutTests.H) + TextLayoutTests.Hyphen, block.Lines[0].Width, 9);
	}

	[Fact]
	public void GivenASoftHyphenWhereTheLineBreaksWhenLaidOutThenItShowsAsAHyphen()
	{
		// Arrange
		StyledText text = new StyledText("HH\u00ADHH", TextStyle.Default);

		// Act
		TextBlock block = TextLayout.Layout([text], 22);

		// Assert — WinAnsiEncoding's 0xAD, which readers show as a hyphen
		Assert.Equal(["HH\u00AD", "HH"], TextLayoutTests.ReadLines(block));
		Assert.Equal((2 * TextLayoutTests.H) + TextLayoutTests.Hyphen, block.Lines[0].Width, 9);
	}

	[Fact]
	public void GivenASoftHyphenWhereTheLineDoesntBreakWhenLaidOutThenItIsntShown()
	{
		// Arrange
		StyledText text = new StyledText("HH\u00ADHH", TextStyle.Default);

		// Act
		TextBlock block = TextLayout.Layout([text], double.PositiveInfinity);

		// Assert
		Assert.Equal(["HHHH"], TextLayoutTests.ReadLines(block));
		Assert.Equal(4 * TextLayoutTests.H, block.Lines[0].Width, 9);
	}

	[Theory]
	[InlineData("A\n\nB", new[] { "A", "", "B" })]
	[InlineData("A\r\nB\rC\u2028D", new[] { "A", "B", "C", "D" })]
	[InlineData("A\n", new[] { "A", "" })]
	[InlineData("", new[] { "" })]
	[InlineData("\n", new[] { "", "" })]
	public void GivenLineBreaksWhenLaidOutThenEachStartsALine(string value, string[] expected)
	{
		// Arrange (provided by InlineData above)
		StyledText text = new StyledText(value, TextStyle.Default);

		// Act
		TextBlock block = TextLayout.Layout([text], double.PositiveInfinity);

		// Assert
		Assert.Equal(expected, TextLayoutTests.ReadLines(block));
		Assert.All(block.Lines, line => Assert.True(line.EndsParagraph));
		Assert.All(block.Lines, line => Assert.Equal(12, line.Height, 9));
	}

	[Fact]
	public void GivenAKernedPairWhenMeasuredThenItIsCloserUnlessKerningIsOff()
	{
		// Arrange
		StyledText kerned = new StyledText("AV", TextStyle.Default);
		StyledText unkerned = new StyledText("AV", TextStyle.Default.WithKerning(false));

		// Act
		double kernedWidth = TextLayout.Layout([kerned], double.PositiveInfinity).Width;
		double unkernedWidth = TextLayout.Layout([unkerned], double.PositiveInfinity).Width;

		// Assert
		Assert.Equal(13.34 - 0.7, kernedWidth, 9);
		Assert.Equal(13.34, unkernedWidth, 9);
	}

	[Fact]
	public void GivenLetterSpacingWhenMeasuredThenEachCharacterIsWiderByIt()
	{
		// Arrange
		StyledText text = new StyledText("HH", TextStyle.Default.WithLetterSpacing(Length.FromPoints(1)));

		// Act
		TextBlock block = TextLayout.Layout([text], double.PositiveInfinity);

		// Assert
		Assert.Equal((2 * TextLayoutTests.H) + 2, block.Width, 9);
	}

	[Fact]
	public void GivenRunsInDifferentStylesWhenLaidOutThenEachIsAFragmentOfTheLine()
	{
		// Arrange
		TextStyle bold = TextStyle.Default.Bold();

		// Act
		TextBlock block = TextLayout.Layout([new StyledText("Bold ", bold), new StyledText("plain", TextStyle.Default)], double.PositiveInfinity);

		// Assert
		TextLine line = Assert.Single(block.Lines);
		Assert.Equal(2, line.Fragments.Count);
		Assert.Same(bold, line.Fragments[0].Style);
		Assert.Equal("Helvetica-Bold", line.Fragments[0].Font.Name);
		Assert.Equal("Helvetica", line.Fragments[1].Font.Name);
	}

	[Fact]
	public void GivenALineWhenMeasuredThenItsHeightAndBaselineComeFromItsFontAndLineHeight()
	{
		// Arrange — Helvetica rises 718 and falls 207 thousandths
		StyledText text = new StyledText("Hg", TextStyle.Default);

		// Act
		TextLine line = Assert.Single(TextLayout.Layout([text], double.PositiveInfinity).Lines);

		// Assert — the 2.75 points of leading shared above and below
		Assert.Equal(12, line.Height, 9);
		Assert.Equal(7.18, line.Ascent, 9);
		Assert.Equal(-2.07, line.Descent, 9);
		Assert.Equal(1.375 + 7.18, line.Baseline, 9);
	}

	[Fact]
	public void GivenSizesMixedOnALineWhenMeasuredThenItTakesTheLargest()
	{
		// Arrange
		TextStyle large = TextStyle.Default.WithSize(20).WithLineHeight(1);

		// Act
		TextLine line = Assert.Single(TextLayout.Layout([new StyledText("small ", TextStyle.Default), new StyledText("LARGE", large)], double.PositiveInfinity).Lines);

		// Assert
		Assert.Equal(20, line.Height, 9);
		Assert.Equal(14.36, line.Ascent, 9);
	}

	[Fact]
	public void GivenAWidthThatIsntANumberWhenLaidOutThenThrowsArgumentOutOfRange()
	{
		// Arrange
		StyledText text = new StyledText("H", TextStyle.Default);

		// Act
		Action layout = () => TextLayout.Layout([text], double.NaN);

		// Assert
		Assert.Throws<ArgumentOutOfRangeException>(layout);
	}

	/// <summary>
	/// Reads each line's text back from its codes, which for Helvetica are Windows-1252 bytes.
	/// </summary>
	/// <param name="block">The lines.</param>
	/// <returns>Each line's text.</returns>
	private static string[] ReadLines(TextBlock block)
	{
		return block.Lines
			.Select(line => string.Concat(line.Fragments.SelectMany(fragment => fragment.Codes).Select(code => (char)code)))
			.ToArray();
	}
}
