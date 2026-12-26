using System.Text;
using System.Text.RegularExpressions;
using Latiprimere.Documents.Fonts;
using Latiprimere.Documents.Tests.Fonts;
using Latiprimere.Documents.Text;
using Xunit;

namespace Latiprimere.Documents.Tests.Text;

/// <summary>
/// Text in embedded fonts (ADR 0089, D3 and D7): written as Type0 fonts, rendered by PDFium, and read back through its
/// text API, so the subsets, widths, positions and <c>ToUnicode</c> maps are checked by PDF's own reader. In Noto Sans,
/// whose units per em are 1000, so its widths are as the font has them.
/// </summary>
public sealed partial class EmbeddedFontRenderingTests
{
	private const double PageWidth = 300;  // The page's width, in points
	private const double PageHeight = 100; // Its height, in points
	private const double BoxLeft = 20;     // The text box's left, in points
	private const double BoxWidth = 200;   // Its width, in points
	private const double HAdvance = 7.41;  // Noto Sans's H at 10 points: 741 thousandths
	private const double HLeft = 0.97;     // White before its ink: 97
	private const double HRight = 0.98;    // White after it: 741 less 643

	private static readonly TextStyle Noto = TextStyle.Default.WithFamily(TestFonts.Family);

	[Fact]
	public void GivenLatinGreekAndCyrillicTextWhenWrittenThenPdfiumReadsItBack()
	{
		// Arrange
		const string text = "Café, Ελληνικά, Русский";
		Document document = Document.Create(PageSettings.For(MediaSize.A6), builder => builder.Content(content => content.Text(text, EmbeddedFontRenderingTests.Noto)));

		// Act
		byte[] pdf = document.ToPdf();

		// Assert — é is a composite glyph, its components in the subset
		Assert.Equal(text, PdfiumText.Read(pdf));
		Assert.Equal(1, RenderedPage.CountPages(pdf));
	}

	[Fact]
	public void GivenTextInAnEmbeddedFontWhenRenderedThenItsInkIsWhereTheFontsWidthsPutIt()
	{
		// Arrange — four Hs, 29.64 points
		TextBlock block = TextLayout.Layout([new StyledText("HHHH", EmbeddedFontRenderingTests.Noto)], EmbeddedFontRenderingTests.BoxWidth);
		Assert.Equal(4 * EmbeddedFontRenderingTests.HAdvance, block.Width, 9);

		// Act
		RenderedPage page = EmbeddedFontRenderingTests.Render(writer => EmbeddedFontRenderingTests.Draw(writer, block, TextAlignment.Left));

		// Assert
		(int left, int right) = page.FindInk(0, page.Height)!.Value;
		double expectedLeft = (EmbeddedFontRenderingTests.BoxLeft + EmbeddedFontRenderingTests.HLeft) * 4;
		double expectedRight = (EmbeddedFontRenderingTests.BoxLeft + block.Width - EmbeddedFontRenderingTests.HRight) * 4;
		Assert.InRange(left, expectedLeft - 2, expectedLeft + 2);
		Assert.InRange(right, expectedRight - 2, expectedRight + 2);
	}

	[Fact]
	public void GivenRegularAndBoldTextWhenWrittenThenEachFaceIsATypeZeroFontWithItsSubsetAndMaps()
	{
		// Arrange
		Document document = Document.Create(PageSettings.For(MediaSize.A6), builder => builder.Content(content =>
			content.Text(text => text.Span("Regular ", EmbeddedFontRenderingTests.Noto).Span("bold", EmbeddedFontRenderingTests.Noto.Bold()))));

		// Act
		byte[] pdf = document.ToPdf();
		string file = Encoding.Latin1.GetString(pdf);

		// Assert
		Assert.Equal("Regular bold", PdfiumText.Read(pdf));
		Assert.Matches(@"/Subtype /Type0 /BaseFont /[A-Z]{6}\+NotoSans-Regular /Encoding /Identity-H /DescendantFonts \[\d+ 0 R\] /ToUnicode \d+ 0 R", file);
		Assert.Matches(@"/Subtype /Type0 /BaseFont /[A-Z]{6}\+NotoSans-Bold /Encoding /Identity-H", file);
		Assert.Equal(2, Regex.Count(file, "/Subtype /CIDFontType2 "));
		Assert.Equal(2, Regex.Count(file, "/CIDToGIDMap /Identity"));
		Assert.Equal(2, Regex.Count(file, @"/FontFile2 \d+ 0 R"));
		Assert.Equal(2, Regex.Count(file, "/CIDSystemInfo << /Registry \\(Adobe\\) /Ordering \\(Identity\\) /Supplement 0 >>"));
	}

	[Fact]
	public void GivenTheSameTextWhenWrittenTwiceThenItsSubsetHasTheSameTagAndOtherTextAnother()
	{
		// Arrange
		static string tag(string text)
		{
			Document document = Document.Create(PageSettings.For(MediaSize.A6), builder => builder.Content(content => content.Text(text, EmbeddedFontRenderingTests.Noto)));

			return EmbeddedFontRenderingTests.SubsetTagPattern().Match(Encoding.Latin1.GetString(document.ToPdf())).Groups[1].Value;
		}

		// Act and assert
		Assert.Equal(tag("Hello"), tag("Hello"));
		Assert.NotEqual(tag("Hello"), tag("World"));
	}

	[Fact]
	public void GivenJustifiedTextInAnEmbeddedFontWhenDrawnThenEveryLineButTheLastFillsTheWidth()
	{
		// Arrange — "HH HH" fits 40 points, and the last "HH" goes to the next line
		TextBlock block = TextLayout.Layout([new StyledText("HH HH HH", EmbeddedFontRenderingTests.Noto)], 40);
		Assert.Equal(2, block.Lines.Count);

		// Act
		byte[] pdf = EmbeddedFontRenderingTests.Write(writer => EmbeddedFontRenderingTests.Draw(writer, block, TextAlignment.Justify, 40));

		// Assert — the first line's last H ends at the right edge, as TJ widened its space; the last line's at its width
		List<(char Character, double Left, double Right, double Bottom, double Top)> boxes = PdfiumText.ReadBoxes(pdf).Where(box => box.Character == 'H').ToList();
		Assert.Equal(6, boxes.Count);
		Assert.Equal(EmbeddedFontRenderingTests.BoxLeft + 40 - EmbeddedFontRenderingTests.HRight, boxes[3].Right, 1);
		Assert.Equal(EmbeddedFontRenderingTests.BoxLeft + (2 * EmbeddedFontRenderingTests.HAdvance) - EmbeddedFontRenderingTests.HRight, boxes[5].Right, 1);
	}

	[Fact]
	public void GivenKernedTextInAnEmbeddedFontWhenDrawnThenPdfiumSetsItAsMeasured()
	{
		// Arrange — at 40 points, each of AVAVAV's five pairs is 1.6 points closer
		TextStyle style = EmbeddedFontRenderingTests.Noto.WithSize(40);
		TextBlock kerned = TextLayout.Layout([new StyledText("AVAVAV", style)], EmbeddedFontRenderingTests.BoxWidth);
		TextBlock unkerned = TextLayout.Layout([new StyledText("AVAVAV", style.WithKerning(false))], EmbeddedFontRenderingTests.BoxWidth);
		Assert.Equal(8, unkerned.Width - kerned.Width, 9);

		// Act
		byte[] kernedPdf = EmbeddedFontRenderingTests.Write(writer => EmbeddedFontRenderingTests.Draw(writer, kerned, TextAlignment.Left));
		byte[] unkernedPdf = EmbeddedFontRenderingTests.Write(writer => EmbeddedFontRenderingTests.Draw(writer, unkerned, TextAlignment.Left));

		// Assert
		Assert.Equal(8, PdfiumText.ReadBoxes(unkernedPdf)[^1].Right - PdfiumText.ReadBoxes(kernedPdf)[^1].Right, 1);
	}

	[Fact]
	public void GivenLetterSpacingInAnEmbeddedFontWhenDrawnThenPdfiumSpacesTheGlyphsAsMeasured()
	{
		// Arrange
		TextBlock block = TextLayout.Layout([new StyledText("HHHH", EmbeddedFontRenderingTests.Noto.WithLetterSpacing(Length.FromPoints(5)))], EmbeddedFontRenderingTests.BoxWidth);

		// Act
		byte[] pdf = EmbeddedFontRenderingTests.Write(writer => EmbeddedFontRenderingTests.Draw(writer, block, TextAlignment.Left));

		// Assert — each H 12.41 points after the one before
		List<(char Character, double Left, double Right, double Bottom, double Top)> boxes = PdfiumText.ReadBoxes(pdf);
		Assert.Equal(EmbeddedFontRenderingTests.BoxLeft + (3 * (EmbeddedFontRenderingTests.HAdvance + 5)) + EmbeddedFontRenderingTests.HLeft, boxes[3].Left, 1);
	}

	[Fact]
	public void GivenACharacterBeyondTheBasicPlaneWhenWrittenThenItsToUnicodeMapGivesItWhole()
	{
		// Arrange — MATHEMATICAL BOLD CAPITAL A, through a format 12 character map
		TestFontBuilder builder = new TestFontBuilder { CharacterMap = TestFontBuilder.CharacterMaps.Format4 | TestFontBuilder.CharacterMaps.Format12 };
		builder.Add(0x1D400, 600);
		TextStyle style = TextStyle.Default.WithFamily(FontFamily.Create("Test", FontFace.FromBytes(builder.Build())));

		// Act — twice, as PDFium leaves out text whose box has no area, which one of the test font's one-point glyphs
		// has
		TextBlock block = TextLayout.Layout([new StyledText("\U0001D400\U0001D400", style)], EmbeddedFontRenderingTests.BoxWidth);
		byte[] pdf = EmbeddedFontRenderingTests.Write(writer => EmbeddedFontRenderingTests.Draw(writer, block, TextAlignment.Left));

		// Assert — each one character, not two halves
		Assert.Equal(2, block.Lines[0].Fragments[0].Codes.Count);
		Assert.Equal("\U0001D400\U0001D400", PdfiumText.Read(pdf));
	}

	[Fact]
	public void GivenOneFontInTwoDocumentsAtOnceWhenWrittenThenEachHasItsOwnCodesAndText()
	{
		// Arrange
		OpenTypeFont font = TestFonts.NotoSans;
		using MemoryStream first = new MemoryStream();
		using MemoryStream second = new MemoryStream();
		using PdfDocumentWriter one = new PdfDocumentWriter(first);
		using PdfDocumentWriter other = new PdfDocumentWriter(second);

		// Act — glyphs first used in opposite orders
		one.BeginPage(100, 100);
		other.BeginPage(100, 100);
		one.DrawText(font, 10, 10, 50, EmbeddedFontRenderingTests.Glyphs(font, "ab"));
		other.DrawText(font, 10, 10, 50, EmbeddedFontRenderingTests.Glyphs(font, "ba"));
		one.DrawText(font, 10, 10, 30, EmbeddedFontRenderingTests.Glyphs(font, "c"));
		one.EndPage();
		other.EndPage();
		one.Complete();
		other.Complete();

		// Assert
		Assert.Equal("abc", PdfiumText.Read(first.ToArray()).ReplaceLineEndings(string.Empty));
		Assert.Equal("ba", PdfiumText.Read(second.ToArray()));
	}

	[Fact]
	public void GivenAFontThatMayNotBeSubsetWhenRenderedThenItIsEmbeddedWholeAndLooksTheSame()
	{
		// Arrange — Noto Sans with its licence's no-subsetting bit set
		byte[] data = TestFonts.ReadBytes("NotoSans-Regular.ttf");
		int fsType = TestFonts.NotoSans.Directory.Get("OS/2").FileOffset + 8;
		data[fsType] = 0x01;
		FontFace whole = FontFace.FromBytes(data);
		Assert.True(whole.Font.Embedding.NoSubsetting);
		TextBlock wholeBlock = TextLayout.Layout([new StyledText("Café", TextStyle.Default.WithFamily(FontFamily.Create("Whole", whole)).WithSize(30))], EmbeddedFontRenderingTests.BoxWidth);
		TextBlock subsetBlock = TextLayout.Layout([new StyledText("Café", EmbeddedFontRenderingTests.Noto.WithSize(30))], EmbeddedFontRenderingTests.BoxWidth);

		// Act
		byte[] pdf = EmbeddedFontRenderingTests.Write(writer => EmbeddedFontRenderingTests.Draw(writer, wholeBlock, TextAlignment.Left));
		RenderedPage wholePage = RenderedPage.FromPdf(pdf, 0, EmbeddedFontRenderingTests.PageWidth, EmbeddedFontRenderingTests.PageHeight, 4);
		RenderedPage subsetPage = EmbeddedFontRenderingTests.Render(writer => EmbeddedFontRenderingTests.Draw(writer, subsetBlock, TextAlignment.Left));

		// Assert — no tag, its codes mapped to the font's glyphs, and the same pixels as the subset's
		string file = Encoding.Latin1.GetString(pdf);
		Assert.Matches(@"/BaseFont /NotoSans-Regular /CIDSystemInfo", file);
		Assert.Matches(@"/CIDToGIDMap \d+ 0 R", file);
		Assert.Equal("Café", PdfiumText.Read(pdf));
		Assert.Equal(subsetPage.ToGrey(), wholePage.ToGrey());
	}

	[Fact]
	public void GivenACharacterThatIsntAScalarValueWhenDrawnThenTheWriterRefusesIt()
	{
		// Arrange
		using MemoryStream output = new MemoryStream();
		using PdfDocumentWriter writer = new PdfDocumentWriter(output);
		writer.BeginPage(100, 100);

		// Act and assert
		Assert.Throws<ArgumentOutOfRangeException>("glyphs", () => writer.DrawText(TestFonts.NotoSans, 10, 10, 10, [new PdfGlyph(5, 0xD800, 0)]));
	}

	[Fact]
	public void GivenALineEllipsizedInAnEmbeddedFontWhenItEndsAfterASpaceThenTheSpaceIsDroppedBeforeTheEllipsis()
	{
		// Arrange — "Hello " and an ellipsis fit 40 points at 10; "Hello w" and one don't. A space's code in Noto Sans is
		// its glyph, 3, so spaces are found by their characters
		TextBlock block = TextLayout.Layout([new StyledText("Hello world", EmbeddedFontRenderingTests.Noto)], double.PositiveInfinity);
		ushort space = TestFonts.NotoSans.GetGlyph(new Rune(' '));
		Assert.NotEqual(32, (int)space);

		// Act
		TextLine line = TextLayout.Ellipsize(block.Lines[0], 35);

		// Assert
		Assert.Equal("Hello\u2026", string.Concat(line.Fragments[0].Characters.Select(character => character.ToString())));
		Assert.Equal(0, line.Fragments[0].SpaceCount);
	}

	[Fact]
	public void GivenADamagedGlyphWhenItsCharacterIsSetThenTheMissingCharacterIsPrintedInItsPlace()
	{
		// Arrange — B's glyph is cut short
		TestFontBuilder builder = new TestFontBuilder();
		builder.Add('A', 600);
		builder.Add('?', 500);
		builder.AddRaw('B', 600, [0x00, 0x01, 0x00]);
		TextStyle style = TextStyle.Default.WithFamily(FontFamily.Create("Test", FontFace.FromBytes(builder.Build()))).WithMissingCharacter('?');

		// Act
		TextBlock block = TextLayout.Layout([new StyledText("AB", style)], EmbeddedFontRenderingTests.BoxWidth);

		// Assert
		Assert.Equal("A?", string.Concat(block.Lines[0].Fragments[0].Characters.Select(character => character.ToString())));
	}

	/// <summary>
	/// Draws text in a box at the top of a page.
	/// </summary>
	/// <param name="writer">The writer, with a page started.</param>
	/// <param name="block">The text.</param>
	/// <param name="alignment">How it's aligned.</param>
	/// <param name="width">The box's width, in points.</param>
	private static void Draw(PdfDocumentWriter writer, TextBlock block, TextAlignment alignment, double width = EmbeddedFontRenderingTests.BoxWidth)
	{
		TextDrawer.Draw(writer, EmbeddedFontRenderingTests.PageHeight, block, EmbeddedFontRenderingTests.BoxLeft, 0, width, alignment);
	}

	/// <summary>
	/// Writes a one-page PDF.
	/// </summary>
	/// <param name="draw">Draws on the page.</param>
	/// <returns>The PDF.</returns>
	private static byte[] Write(Action<PdfDocumentWriter> draw)
	{
		using MemoryStream output = new MemoryStream();

		using (PdfDocumentWriter writer = new PdfDocumentWriter(output))
		{
			writer.BeginPage(EmbeddedFontRenderingTests.PageWidth, EmbeddedFontRenderingTests.PageHeight);
			draw(writer);
			writer.EndPage();
			writer.Complete();
		}

		return output.ToArray();
	}

	/// <summary>
	/// Writes a one-page PDF and renders it at 4 pixels a point.
	/// </summary>
	/// <param name="draw">Draws on the page.</param>
	/// <returns>The page.</returns>
	private static RenderedPage Render(Action<PdfDocumentWriter> draw)
	{
		return RenderedPage.Render(EmbeddedFontRenderingTests.PageWidth, EmbeddedFontRenderingTests.PageHeight, draw);
	}

	/// <summary>
	/// Gets a font's glyphs for text, unkerned.
	/// </summary>
	/// <param name="font">The font.</param>
	/// <param name="text">The text.</param>
	/// <returns>The glyphs.</returns>
	private static List<PdfGlyph> Glyphs(OpenTypeFont font, string text)
	{
		return text.Select(character => new PdfGlyph(font.GetGlyph(new Rune(character)), character, 0)).ToList();
	}

	[GeneratedRegex(@"/BaseFont /([A-Z]{6})\+NotoSans-Regular")]
	private static partial Regex SubsetTagPattern();
}
