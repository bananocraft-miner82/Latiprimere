using System.Text;
using System.Text.RegularExpressions;
using Latiprimere.Documents.Tests.Fonts;
using Latiprimere.Documents.Text;
using Xunit;

namespace Latiprimere.Documents.Tests.Text;

/// <summary>
/// Text in CFF fonts (ADR 0089, D3 and D4): Chinese and Japanese in a subset of Noto Sans SC, written as Type0 fonts
/// whose descendants are <c>CIDFontType0</c> with CID-keyed CFF programs, rendered by PDFium and read back through its
/// text API. Noto Sans SC's units per em are 1000, and its ideographs a whole em wide.
/// </summary>
public sealed class CffFontRenderingTests
{
	private const double PageWidth = 300;  // The page's width, in points
	private const double PageHeight = 100; // Its height, in points
	private const double BoxLeft = 20;     // The text box's left, in points
	private const double BoxWidth = 260;   // Its width, in points

	private static readonly TextStyle Chinese = TextStyle.Default.WithFamily(TestFonts.ChineseFamily);

	[Fact]
	public void GivenChineseAndJapaneseTextWhenWrittenThenPdfiumReadsItBack()
	{
		// Arrange
		Document document = Document.Create(PageSettings.For(MediaSize.A4), builder => builder.Content(content => content.Text(TestFonts.CjkText, CffFontRenderingTests.Chinese)));

		// Act
		byte[] pdf = document.ToPdf();

		// Assert
		Assert.Equal(TestFonts.CjkText, PdfiumText.Read(pdf));
	}

	[Fact]
	public void GivenTextInACffFontWhenWrittenThenItIsACidFontTypeZeroWithItsCffSubset()
	{
		// Arrange
		Document document = Document.Create(PageSettings.For(MediaSize.A4), builder => builder.Content(content => content.Text("你好", CffFontRenderingTests.Chinese)));

		// Act
		string file = Encoding.Latin1.GetString(document.ToPdf());

		// Assert — a CFF's glyphs are found by CID, which its charset makes each code's, so no CIDToGIDMap
		Assert.Matches(@"/Subtype /Type0 /BaseFont /[A-Z]{6}\+NotoSansSC-Regular /Encoding /Identity-H", file);
		Assert.Matches(@"/Subtype /CIDFontType0 /BaseFont /[A-Z]{6}\+NotoSansSC-Regular", file);
		Assert.Matches(@"/FontFile3 \d+ 0 R", file);
		Assert.Matches(@"/Subtype /CIDFontType0C", file);
		Assert.DoesNotMatch("/CIDToGIDMap", file);
		Assert.DoesNotMatch("/FontFile2", file);
	}

	[Fact]
	public void GivenIdeographsWhenDrawnThenEachIsAWholeEmAfterTheLast()
	{
		// Arrange — 一, a single stroke, four times at 20 points
		TextBlock block = TextLayout.Layout([new StyledText("一一一一", CffFontRenderingTests.Chinese.WithSize(20))], CffFontRenderingTests.BoxWidth);
		Assert.Equal(80, block.Width, 9);

		// Act
		byte[] pdf = CffFontRenderingTests.Write(writer => TextDrawer.Draw(writer, CffFontRenderingTests.PageHeight, block, CffFontRenderingTests.BoxLeft, 0, CffFontRenderingTests.BoxWidth, TextAlignment.Left));

		// Assert
		List<(char Character, double Left, double Right, double Bottom, double Top)> boxes = PdfiumText.ReadBoxes(pdf);
		Assert.Equal(4, boxes.Count);

		for (int index = 1; index < boxes.Count; index++)
		{
			Assert.Equal(20, boxes[index].Left - boxes[index - 1].Left, 1);
		}

		Assert.InRange(boxes[0].Left, CffFontRenderingTests.BoxLeft, CffFontRenderingTests.BoxLeft + 2);
	}

	[Fact]
	public void GivenACffFontThatMayNotBeSubsetWhenRenderedThenItIsEmbeddedWholeAndLooksTheSame()
	{
		// Arrange — Noto Sans SC with its licence's no-subsetting bit set
		byte[] data = TestFonts.ReadBytes("NotoSansSC-Subset.otf");
		data[TestFonts.NotoSansSC.Directory.Get("OS/2").FileOffset + 8] = 0x01;
		FontFace whole = FontFace.FromBytes(data);
		Assert.True(whole.Font.Embedding.NoSubsetting);
		TextStyle wholeStyle = TextStyle.Default.WithFamily(FontFamily.Create("Whole", whole)).WithSize(24);
		TextBlock wholeBlock = TextLayout.Layout([new StyledText("你好，世界", wholeStyle)], CffFontRenderingTests.BoxWidth);
		TextBlock subsetBlock = TextLayout.Layout([new StyledText("你好，世界", CffFontRenderingTests.Chinese.WithSize(24))], CffFontRenderingTests.BoxWidth);

		// Act
		byte[] wholePdf = CffFontRenderingTests.Write(writer => TextDrawer.Draw(writer, CffFontRenderingTests.PageHeight, wholeBlock, CffFontRenderingTests.BoxLeft, 0, CffFontRenderingTests.BoxWidth, TextAlignment.Left));
		byte[] subsetPdf = CffFontRenderingTests.Write(writer => TextDrawer.Draw(writer, CffFontRenderingTests.PageHeight, subsetBlock, CffFontRenderingTests.BoxLeft, 0, CffFontRenderingTests.BoxWidth, TextAlignment.Left));

		// Assert — no tag, every glyph, and the same pixels as the subset's
		string file = Encoding.Latin1.GetString(wholePdf);
		Assert.Matches(@"/BaseFont /NotoSansSC-Regular /CIDSystemInfo", file);
		Assert.Equal("你好，世界", PdfiumText.Read(wholePdf));
		Assert.True(wholePdf.Length > subsetPdf.Length + 50_000);
		RenderedPage wholePage = RenderedPage.FromPdf(wholePdf, 0, CffFontRenderingTests.PageWidth, CffFontRenderingTests.PageHeight, 4);
		RenderedPage subsetPage = RenderedPage.FromPdf(subsetPdf, 0, CffFontRenderingTests.PageWidth, CffFontRenderingTests.PageHeight, 4);
		Assert.Equal(subsetPage.ToGrey(), wholePage.ToGrey());
	}

	[Fact]
	public void GivenLatinAndChineseInOneParagraphWhenWrittenThenEachFontIsEmbeddedOnce()
	{
		// Arrange — Noto Sans for the Latin, Noto Sans SC for the Chinese
		TextStyle latin = TextStyle.Default.WithFamily(TestFonts.Family);
		Document document = Document.Create(PageSettings.For(MediaSize.A4), builder => builder.Content(content =>
			content.Text(text => text.Span("Hello, ", latin).Span("世界", CffFontRenderingTests.Chinese).Span("!", latin))));

		// Act
		byte[] pdf = document.ToPdf();
		string file = Encoding.Latin1.GetString(pdf);

		// Assert
		Assert.Equal("Hello, 世界!", PdfiumText.Read(pdf));
		Assert.Equal(1, Regex.Count(file, "/Subtype /CIDFontType0 "));
		Assert.Equal(1, Regex.Count(file, "/Subtype /CIDFontType2 "));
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
			writer.BeginPage(CffFontRenderingTests.PageWidth, CffFontRenderingTests.PageHeight);
			draw(writer);
			writer.EndPage();
			writer.Complete();
		}

		return output.ToArray();
	}
}
