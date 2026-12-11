using Latiprimere.Documents.Text;
using Xunit;

namespace Latiprimere.Documents.Tests.Text;

/// <summary>
/// Laid-out text drawn on a PDF page and rendered by PDFium, so where the ink lands checks the measurements: alignment,
/// justification, kerning against PDFium's own, colour, underline and strikethrough. Pages are rendered at 4 pixels a
/// point; positions are compared to within a pixel or two, as edges are smoothed.
/// </summary>
public sealed class TextDrawerTests
{
	private const double PageWidth = 300;  // The page's width, in points
	private const double PageHeight = 100; // Its height, in points
	private const double BoxLeft = 20;     // The text box's left, in points
	private const double BoxWidth = 200;   // Its width, in points
	private const double HLeftBearing = 0.77;  // White before H's ink, at 10 points: 77 thousandths
	private const double HRightBearing = 0.76; // White after it: 722 less 646

	[Theory]
	[InlineData(TextAlignment.Left, TextDrawerTests.BoxLeft)]
	[InlineData(TextAlignment.Center, TextDrawerTests.BoxLeft + ((TextDrawerTests.BoxWidth - 28.88) / 2))]
	[InlineData(TextAlignment.Right, TextDrawerTests.BoxLeft + TextDrawerTests.BoxWidth - 28.88)]
	public void GivenAnAlignmentWhenDrawnThenTheLineSitsWhereItSays(TextAlignment alignment, double expectedLeft)
	{
		// Arrange — four Hs, 28.88 points
		TextBlock block = TextLayout.Layout([new StyledText("HHHH", TextStyle.Default)], TextDrawerTests.BoxWidth);

		// Act
		RenderedPage page = TextDrawerTests.Draw(block, alignment);

		// Assert
		(int left, int right) = page.FindInk(0, page.Height)!.Value;
		Assert.InRange(left, ((expectedLeft + TextDrawerTests.HLeftBearing) * 4) - 2, ((expectedLeft + TextDrawerTests.HLeftBearing) * 4) + 2);
		Assert.InRange(right, ((expectedLeft + 28.88 - TextDrawerTests.HRightBearing) * 4) - 2, ((expectedLeft + 28.88 - TextDrawerTests.HRightBearing) * 4) + 2);
	}

	[Fact]
	public void GivenJustifiedTextWhenDrawnThenEveryLineButTheLastFillsTheWidth()
	{
		// Arrange — "HH HH" fits 40 points, at 31.66, and the last "HH" goes to the next line
		TextBlock block = TextLayout.Layout([new StyledText("HH HH HH", TextStyle.Default)], 40);
		Assert.Equal(2, block.Lines.Count);

		// Act
		RenderedPage page = TextDrawerTests.Draw(block, TextAlignment.Justify, width: 40);

		// Assert — the first line's ink reaches the right edge; the last stays on the left
		(int _, int firstRight) = page.FindInk(TextDrawerTests.Row(0), TextDrawerTests.Row(12))!.Value;
		(int _, int lastRight) = page.FindInk(TextDrawerTests.Row(12), TextDrawerTests.Row(24))!.Value;
		Assert.InRange(firstRight, ((TextDrawerTests.BoxLeft + 40 - TextDrawerTests.HRightBearing) * 4) - 2, ((TextDrawerTests.BoxLeft + 40 - TextDrawerTests.HRightBearing) * 4) + 2);
		Assert.InRange(lastRight, ((TextDrawerTests.BoxLeft + 14.44 - TextDrawerTests.HRightBearing) * 4) - 2, ((TextDrawerTests.BoxLeft + 14.44 - TextDrawerTests.HRightBearing) * 4) + 2);
	}

	[Fact]
	public void GivenKernedTextWhenDrawnThenPdfiumEndsItWhereItWasMeasuredToEnd()
	{
		// Arrange — at 40 points, AVAVAV's kerning is 14.8 points; V's ink ends 0.8 points before its advance
		TextStyle style = TextStyle.Default.WithSize(40);
		TextBlock kerned = TextLayout.Layout([new StyledText("AVAVAV", style)], TextDrawerTests.BoxWidth);
		TextBlock unkerned = TextLayout.Layout([new StyledText("AVAVAV", style.WithKerning(false))], TextDrawerTests.BoxWidth);
		Assert.Equal(14.8, unkerned.Width - kerned.Width, 9);

		// Act
		RenderedPage kernedPage = TextDrawerTests.Draw(kerned, TextAlignment.Left);
		RenderedPage unkernedPage = TextDrawerTests.Draw(unkerned, TextAlignment.Left);

		// Assert
		double kernedEnd = (TextDrawerTests.BoxLeft + kerned.Width - 0.8) * 4;
		double unkernedEnd = (TextDrawerTests.BoxLeft + unkerned.Width - 0.8) * 4;
		Assert.InRange(kernedPage.FindInk(0, kernedPage.Height)!.Value.Right, kernedEnd - 3, kernedEnd + 3);
		Assert.InRange(unkernedPage.FindInk(0, unkernedPage.Height)!.Value.Right, unkernedEnd - 3, unkernedEnd + 3);
	}

	[Fact]
	public void GivenLetterSpacingWhenDrawnThenPdfiumSpacesTheCharactersAsMeasured()
	{
		// Arrange
		TextBlock block = TextLayout.Layout([new StyledText("HHHH", TextStyle.Default.WithLetterSpacing(Length.FromPoints(5)))], TextDrawerTests.BoxWidth);

		// Act
		RenderedPage page = TextDrawerTests.Draw(block, TextAlignment.Left);

		// Assert — the last H's ink ends before its own letter spacing
		double end = (TextDrawerTests.BoxLeft + block.Width - 5 - TextDrawerTests.HRightBearing) * 4;
		Assert.InRange(page.FindInk(0, page.Height)!.Value.Right, end - 2, end + 2);
	}

	[Fact]
	public void GivenColouredTextWhenDrawnThenItsInkIsThatColour()
	{
		// Arrange
		TextStyle red = TextStyle.Default.WithSize(40).WithColor(Color.FromRgb(255, 0, 0));
		TextBlock block = TextLayout.Layout([new StyledText("H", red)], TextDrawerTests.BoxWidth);

		// Act
		RenderedPage page = TextDrawerTests.Draw(block, TextAlignment.Left);

		// Assert — the middle of H's left stem
		int x = (int)((TextDrawerTests.BoxLeft + 4.5) * 4);
		int y = TextDrawerTests.Row(block.Lines[0].Baseline - 10);
		Assert.Equal((255, 0, 0), page.GetRgb(x, y));
	}

	[Fact]
	public void GivenUnderlinedAndStruckTextWhenDrawnThenItsLinesAreWhereTheFontPutsThem()
	{
		// Arrange — at 20 points, the underline's centre is 2 points below the baseline, 1 point thick, and the
		// strikethrough's 5.23 points above
		TextStyle style = TextStyle.Default.WithSize(20);
		TextBlock underlined = TextLayout.Layout([new StyledText("o o", style.Underline())], TextDrawerTests.BoxWidth);
		TextBlock struck = TextLayout.Layout([new StyledText("o o", style.Strikethrough())], TextDrawerTests.BoxWidth);
		TextBlock plain = TextLayout.Layout([new StyledText("o o", style)], TextDrawerTests.BoxWidth);
		double baseline = plain.Lines[0].Baseline;

		// Act
		RenderedPage underlinedPage = TextDrawerTests.Draw(underlined, TextAlignment.Left);
		RenderedPage struckPage = TextDrawerTests.Draw(struck, TextAlignment.Left);
		RenderedPage plainPage = TextDrawerTests.Draw(plain, TextAlignment.Left);

		// Assert — in the space between the o's, where only a line can be
		int x = (int)((TextDrawerTests.BoxLeft + 11.12 + 1.39) * 4);
		Assert.True(underlinedPage.IsDark(x, TextDrawerTests.Row(baseline + 2)));
		Assert.True(struckPage.IsDark(x, TextDrawerTests.Row(baseline - 5.23)));
		Assert.False(plainPage.IsDark(x, TextDrawerTests.Row(baseline + 2)));
		Assert.False(plainPage.IsDark(x, TextDrawerTests.Row(baseline - 5.23)));
	}

	[Fact]
	public void GivenSymbolAndDingbatsWhenDrawnThenPdfiumShowsTheirGlyphs()
	{
		// Arrange — alpha and a heavy check mark
		TextBlock block = TextLayout.Layout(
			[
				new StyledText("\u03B1", TextStyle.Default.WithSize(30).WithFamily(FontFamily.Symbol)),
				new StyledText("\u2714", TextStyle.Default.WithSize(30).WithFamily(FontFamily.ZapfDingbats)),
			],
			TextDrawerTests.BoxWidth);

		// Act
		RenderedPage page = TextDrawerTests.Draw(block, TextAlignment.Left);

		// Assert — ink in each glyph's advance
		double alphaWidth = 631 * 30 / 1000.0;
		Assert.NotNull(page.FindInk(0, page.Height));
		Assert.True(TextDrawerTests.HasInk(page, TextDrawerTests.BoxLeft, TextDrawerTests.BoxLeft + alphaWidth));
		Assert.True(TextDrawerTests.HasInk(page, TextDrawerTests.BoxLeft + alphaWidth, TextDrawerTests.BoxLeft + alphaWidth + (846 * 30 / 1000.0)));
	}

	/// <summary>
	/// Draws text in a box at the top of a page, and renders it.
	/// </summary>
	/// <param name="block">The text.</param>
	/// <param name="alignment">How it is aligned.</param>
	/// <param name="width">The box's width, in points.</param>
	/// <returns>The page.</returns>
	private static RenderedPage Draw(TextBlock block, TextAlignment alignment, double width = TextDrawerTests.BoxWidth)
	{
		return RenderedPage.Render(TextDrawerTests.PageWidth, TextDrawerTests.PageHeight, writer =>
			TextDrawer.Draw(writer, TextDrawerTests.PageHeight, block, TextDrawerTests.BoxLeft, 0, width, alignment));
	}

	/// <summary>
	/// Gets the pixel row of a distance from the page's top.
	/// </summary>
	/// <param name="points">The distance, in points.</param>
	/// <returns>The row.</returns>
	private static int Row(double points)
	{
		return (int)Math.Round(points * 4);
	}

	/// <summary>
	/// Gets whether any ink lies between two distances from the page's left, at any height.
	/// </summary>
	/// <param name="page">The page.</param>
	/// <param name="from">The first distance, in points.</param>
	/// <param name="to">The second.</param>
	/// <returns>Whether there is.</returns>
	private static bool HasInk(RenderedPage page, double from, double to)
	{
		for (int x = (int)(from * 4); x < (int)(to * 4); x++)
		{
			for (int y = 0; y < page.Height; y++)
			{
				if (page.IsDark(x, y))
				{
					return true;
				}
			}
		}

		return false;
	}
}
