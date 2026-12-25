using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using Latiprimere.Documents.Tests.Fonts;
using Latiprimere.Documents.Text;
using Xunit;

namespace Latiprimere.Documents.Tests.Text;

/// <summary>
/// Bold and italic faces a family hasn't got, made from its regular face (ADR 0089, D8): bold stroked and widened,
/// italic slanted, both drawn in the regular face's embedded font, and rendered by PDFium.
/// </summary>
public sealed class MadeFaceRenderingTests
{
	private const double PageWidth = 300;  // The page's width, in points
	private const double PageHeight = 100; // Its height, in points
	private const double BoxLeft = 20;     // The text box's left, in points
	private const double BoxWidth = 260;   // Its width, in points

	private static readonly TextStyle Regular = TextStyle.Default.WithFamily(FontFamily.Create("Noto Sans", TestFonts.NotoSansFace)).WithSize(40);

	[Fact]
	public void GivenAMadeBoldWhenDrawnThenItIsTheRegularFontStrokedAndFilledAndReadsBack()
	{
		// Act
		byte[] pdf = MadeFaceRenderingTests.Write(MadeFaceRenderingTests.Regular.Bold(), "Hello");
		string file = MadeFaceRenderingTests.ReadAll(pdf);

		// Assert — a line a thirtieth of the size, in the text's colour, and the glyphs moved on by it
		Assert.Equal("Hello", PdfiumText.Read(pdf));
		Assert.Contains("1.3333 w", file, StringComparison.Ordinal);
		Assert.Matches(@"q BT /F\d+ 40 Tf 1\.3333 Tc 2 Tr [\d.]+ [\d.]+ Td", file);
		Assert.Equal(1, Regex.Count(file, "/Subtype /CIDFontType2 "));
		Assert.Matches(@"/BaseFont /[A-Z]{6}\+NotoSans-Regular", file);
	}

	[Fact]
	public void GivenAMadeBoldWhenLaidOutThenEachCharacterIsWiderByItsStroke()
	{
		// Act
		double regular = TextLayout.Layout([new StyledText("HHHH", MadeFaceRenderingTests.Regular)], double.PositiveInfinity).Width;
		double bold = TextLayout.Layout([new StyledText("HHHH", MadeFaceRenderingTests.Regular.Bold())], double.PositiveInfinity).Width;

		// Assert
		Assert.Equal(4 * 40.0 / 30, bold - regular, 9);
	}

	[Fact]
	public void GivenAMadeBoldWhenRenderedThenItHasMoreInkThanTheRegularFace()
	{
		// Act
		RenderedPage regular = MadeFaceRenderingTests.Render(MadeFaceRenderingTests.Regular, "Hello");
		RenderedPage bold = MadeFaceRenderingTests.Render(MadeFaceRenderingTests.Regular.Bold(), "Hello");

		// Assert — about a third more, as Noto Sans's real bold has
		double ratio = (double)MadeFaceRenderingTests.CountInk(bold) / MadeFaceRenderingTests.CountInk(regular);
		Assert.InRange(ratio, 1.2, 1.8);
	}

	[Fact]
	public void GivenAMadeItalicWhenDrawnThenItsGlyphsLeanByTwelveDegrees()
	{
		// Act
		byte[] pdf = MadeFaceRenderingTests.Write(MadeFaceRenderingTests.Regular.Italic(), "l");
		RenderedPage italic = RenderedPage.FromPdf(pdf, 0, MadeFaceRenderingTests.PageWidth, MadeFaceRenderingTests.PageHeight, 4);
		RenderedPage upright = MadeFaceRenderingTests.Render(MadeFaceRenderingTests.Regular, "l");

		// Assert — the text matrix slants by tan 12°; an l's top is further right than its foot by that much of its
		// height, and an upright l's isn't
		Assert.Contains("1 0 0.2126 1 ", MadeFaceRenderingTests.ReadAll(pdf), StringComparison.Ordinal);
		Assert.Equal("l", PdfiumText.Read(pdf));
		(int top, int bottom) = MadeFaceRenderingTests.FindInkRows(italic);
		double lean = (italic.FindInk(top, top + 4)!.Value.Left - italic.FindInk(bottom - 4, bottom)!.Value.Left) / (double)(bottom - top);
		(int uprightTop, int uprightBottom) = MadeFaceRenderingTests.FindInkRows(upright);
		Assert.InRange(lean, 0.17, 0.26);
		Assert.InRange(upright.FindInk(uprightTop, uprightTop + 4)!.Value.Left - upright.FindInk(uprightBottom - 4, uprightBottom)!.Value.Left, -1, 1);
	}

	[Fact]
	public void GivenRegularAndMadeFacesInOneParagraphWhenWrittenThenTheRegularFontIsEmbeddedOnce()
	{
		// Arrange
		TextStyle style = MadeFaceRenderingTests.Regular.WithSize(10);
		Document document = Document.Create(PageSettings.For(MediaSize.A6), builder => builder.Content(content =>
			content.Text(text => text.Span("Plain ", style).Span("bold ", style.Bold()).Span("italic ", style.Italic()).Span("both", style.Bold().Italic()))));

		// Act
		byte[] pdf = document.ToPdf();
		string file = Encoding.Latin1.GetString(pdf);

		// Assert
		Assert.Equal("Plain bold italic both", PdfiumText.Read(pdf));
		Assert.Equal(1, Regex.Count(file, "/Subtype /CIDFontType2 "));
	}

	[Fact]
	public void GivenASlantThatIsntANumberWhenDrawnThenTheWriterRefusesIt()
	{
		// Arrange
		using MemoryStream output = new MemoryStream();
		using PdfDocumentWriter writer = new PdfDocumentWriter(output);
		writer.BeginPage(100, 100);

		// Act and assert
		Assert.Throws<ArgumentOutOfRangeException>("slant", () => writer.DrawText(TestFonts.NotoSans, 10, 10, 10, [], slant: double.NaN));
	}

	/// <summary>
	/// Reads a PDF as text, its compressed streams inflated in place.
	/// </summary>
	/// <param name="pdf">The PDF.</param>
	/// <returns>Its text.</returns>
	private static string ReadAll(byte[] pdf)
	{
		string file = Encoding.Latin1.GetString(pdf);
		StringBuilder text = new StringBuilder();
		int at = 0;

		foreach (Match stream in Regex.Matches(file, "stream\n(.*?)\nendstream", RegexOptions.Singleline))
		{
			text.Append(file, at, stream.Index - at);
			byte[] data = Encoding.Latin1.GetBytes(stream.Groups[1].Value);

			try
			{
				using ZLibStream inflater = new ZLibStream(new MemoryStream(data), CompressionMode.Decompress);
				using StreamReader reader = new StreamReader(inflater, Encoding.Latin1);
				text.Append(reader.ReadToEnd());
			}
			catch (InvalidDataException)
			{
				text.Append(stream.Value);
			}

			at = stream.Index + stream.Length;
		}

		return text.Append(file, at, file.Length - at).ToString();
	}

	/// <summary>
	/// Writes a one-page PDF of text.
	/// </summary>
	/// <param name="style">The text's style.</param>
	/// <param name="text">The text.</param>
	/// <returns>The PDF.</returns>
	private static byte[] Write(TextStyle style, string text)
	{
		TextBlock block = TextLayout.Layout([new StyledText(text, style)], MadeFaceRenderingTests.BoxWidth);
		using MemoryStream output = new MemoryStream();

		using (PdfDocumentWriter writer = new PdfDocumentWriter(output))
		{
			writer.BeginPage(MadeFaceRenderingTests.PageWidth, MadeFaceRenderingTests.PageHeight);
			TextDrawer.Draw(writer, MadeFaceRenderingTests.PageHeight, block, MadeFaceRenderingTests.BoxLeft, 0, MadeFaceRenderingTests.BoxWidth, TextAlignment.Left);
			writer.EndPage();
			writer.Complete();
		}

		return output.ToArray();
	}

	/// <summary>
	/// Writes a one-page PDF of text and renders it at 4 pixels a point.
	/// </summary>
	/// <param name="style">The text's style.</param>
	/// <param name="text">The text.</param>
	/// <returns>The page.</returns>
	private static RenderedPage Render(TextStyle style, string text)
	{
		return RenderedPage.FromPdf(MadeFaceRenderingTests.Write(style, text), 0, MadeFaceRenderingTests.PageWidth, MadeFaceRenderingTests.PageHeight, 4);
	}

	/// <summary>
	/// Counts a page's dark pixels.
	/// </summary>
	/// <param name="page">The page.</param>
	/// <returns>How many are darker than mid-grey.</returns>
	private static int CountInk(RenderedPage page)
	{
		return page.ToGrey().Count(value => value < 128);
	}

	/// <summary>
	/// Finds the first and last rows with ink.
	/// </summary>
	/// <param name="page">The page.</param>
	/// <returns>The rows.</returns>
	private static (int Top, int Bottom) FindInkRows(RenderedPage page)
	{
		List<int> rows = Enumerable.Range(0, page.Height).Where(row => page.FindInk(row, row + 1) is not null).ToList();

		return (rows[0], rows[^1] + 1);
	}
}
