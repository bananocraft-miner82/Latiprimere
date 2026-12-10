using System.IO.Compression;
using System.Text;
using Latiprimere.Ipp.Documents;
using Latiprimere.Rendering;
using Latiprimere.Rendering.Pdfium;
using Xunit;

namespace Latiprimere.Ipp.Tests.Documents;

/// <summary>
/// The PDF writer's drawing for documents (ADR 0078, D10): the standard 14 fonts with kerning, colour, paths, curves,
/// dashes, clipping, the graphics state and the document's information. Pages are rendered by PDFium at a pixel a
/// point, or read back in their canonical form, with streams inflated.
/// </summary>
public sealed class PdfDocumentWriterDrawingTests
{
	private const double Width = 200;  // The test page's width, in points
	private const double Height = 100; // Its height, in points

	[Fact]
	public void GivenTextInTwoStandardFontsWhenWrittenThenEachIsAFontResourceWithItsEncoding()
	{
		// Arrange
		byte[] hello = Encoding.ASCII.GetBytes("Hello");

		// Act
		string pdf = PdfDocumentWriterDrawingTests.WriteOnePage(writer =>
		{
			writer.DrawText(PdfStandardFont.HelveticaBold, 12, 10, 50, [new PdfTextSegment(hello, 0)]);
			writer.DrawText(PdfStandardFont.Symbol, 12, 10, 30, [new PdfTextSegment("ab"u8.ToArray(), 0)]);
			writer.DrawText(PdfStandardFont.HelveticaBold, 12, 10, 10, [new PdfTextSegment(hello, 0)]);
		});

		// Assert — one resource a font, WinAnsiEncoding for text fonts and none for Symbol, which has its own
		Assert.Contains("/BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding", pdf, StringComparison.Ordinal);
		Assert.Contains("/BaseFont /Symbol", pdf, StringComparison.Ordinal);
		Assert.DoesNotContain("/BaseFont /Symbol /Encoding", pdf, StringComparison.Ordinal);
		Assert.Equal(2, PdfDocumentWriterDrawingTests.Count(pdf, "/Type /Font"));
		Assert.Equal(2, PdfDocumentWriterDrawingTests.Count(pdf, "/F1 12 Tf"));
		Assert.Equal(1, PdfDocumentWriterDrawingTests.Count(pdf, "/F2 12 Tf"));
	}

	[Fact]
	public void GivenSegmentsWithAdjustmentsWhenWrittenThenTheyAreATjArray()
	{
		// Arrange — A and V kerned 70 thousandths closer
		PdfTextSegment[] segments = [new PdfTextSegment("A"u8.ToArray(), 70), new PdfTextSegment("V"u8.ToArray(), 0)];

		// Act
		string pdf = PdfDocumentWriterDrawingTests.WriteOnePage(writer => writer.DrawText(PdfStandardFont.Helvetica, 10, 5, 5, segments, 1, 2));

		// Assert — spacing set inside a saved state, so it doesn't leak to later text
		Assert.Contains("[(A) 70 (V)] TJ", pdf, StringComparison.Ordinal);
		Assert.Contains("1 Tc", pdf, StringComparison.Ordinal);
		Assert.Contains("2 Tw", pdf, StringComparison.Ordinal);
		Assert.Contains("q", pdf, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenKerningInATjArrayWhenRenderedThenPdfiumMovesTheNextCharacterBack()
	{
		// Arrange — two Hs at 50 points, the second pulled back 10 points
		byte[] h = "H"u8.ToArray();

		// Act
		RenderedPage plain = PdfDocumentWriterDrawingTests.Render(writer => writer.DrawText(PdfStandardFont.Helvetica, 50, 10, 30, [new PdfTextSegment(h, 0), new PdfTextSegment(h, 0)]));
		RenderedPage kerned = PdfDocumentWriterDrawingTests.Render(writer => writer.DrawText(PdfStandardFont.Helvetica, 50, 10, 30, [new PdfTextSegment(h, 200), new PdfTextSegment(h, 0)]));

		// Assert
		Assert.Equal(10, PdfDocumentWriterDrawingTests.InkRight(plain) - PdfDocumentWriterDrawingTests.InkRight(kerned), 1.5);
	}

	[Fact]
	public void GivenFillAndStrokeColoursWhenAPathIsFilledAndStrokedThenEachPartHasItsColour()
	{
		// Arrange
		Action<PdfDocumentWriter> draw = writer =>
		{
			writer.SetFillColor(1, 0, 0);
			writer.SetStrokeColor(0, 0, 1);
			writer.SetLineWidth(10);
			writer.AppendRectangle(50, 20, 100, 60);
			writer.FillAndStrokePath();
		};

		// Act
		RenderedPage page = PdfDocumentWriterDrawingTests.Render(draw);

		// Assert — the middle red, the edge blue; PDF's y runs up, the picture's down
		Assert.Equal((255, 0, 0), page.GetRgb(100, 50));
		Assert.Equal((0, 0, 255), page.GetRgb(50, 50));
		Assert.Equal((255, 255, 255), page.GetRgb(10, 50));
	}

	[Fact]
	public void GivenAGreyWhenSetThenItIsWrittenInDeviceGray()
	{
		// Arrange and Act
		string pdf = PdfDocumentWriterDrawingTests.WriteOnePage(writer =>
		{
			writer.SetFillColor(0.5, 0.5, 0.5);
			writer.SetStrokeColor(0.2, 0.4, 0.6);
		});

		// Assert
		Assert.Contains("0.5 g", pdf, StringComparison.Ordinal);
		Assert.Contains("0.2 0.4 0.6 RG", pdf, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenACurveWhenFilledThenPdfiumFillsTheShapeItBounds()
	{
		// Arrange — a half disc above the line from (50, 20) to (150, 20), bulging to about y = 95
		Action<PdfDocumentWriter> draw = writer =>
		{
			writer.MoveTo(50, 20);
			writer.CurveTo(50, 120, 150, 120, 150, 20);
			writer.ClosePath();
			writer.FillPath();
		};

		// Act
		RenderedPage page = PdfDocumentWriterDrawingTests.Render(draw);

		// Assert — inside at the middle; outside near the corners the curve cuts off
		Assert.Equal((0, 0, 0), page.GetRgb(100, 100 - 50));
		Assert.Equal((255, 255, 255), page.GetRgb(52, 100 - 90));
		Assert.Equal((255, 255, 255), page.GetRgb(100, 100 - 98));
	}

	[Fact]
	public void GivenADashWhenALineIsStrokedThenItHasGaps()
	{
		// Arrange — 10 on, 10 off, along y = 50
		Action<PdfDocumentWriter> draw = writer =>
		{
			writer.SetLineWidth(4);
			writer.SetLineCap(PdfLineCap.Butt);
			writer.SetDash([10, 10], 0);
			writer.MoveTo(0, 50);
			writer.LineTo(200, 50);
			writer.StrokePath();
		};

		// Act
		RenderedPage page = PdfDocumentWriterDrawingTests.Render(draw);

		// Assert
		Assert.Equal((0, 0, 0), page.GetRgb(5, 50));
		Assert.Equal((255, 255, 255), page.GetRgb(15, 50));
		Assert.Equal((0, 0, 0), page.GetRgb(25, 50));
	}

	[Fact]
	public void GivenAClipWhenARectangleIsFilledThenOnlyTheClippedPartIsDrawnUntilTheStateIsRestored()
	{
		// Arrange
		Action<PdfDocumentWriter> draw = writer =>
		{
			writer.SaveState();
			writer.AppendRectangle(0, 0, 100, 100);
			writer.ClipPath();
			writer.FillRectangle(50, 0, 100, 50, 0, 0, 0);
			writer.RestoreState();
			writer.FillRectangle(50, 60, 100, 20, 0, 0, 0);
		};

		// Act
		RenderedPage page = PdfDocumentWriterDrawingTests.Render(draw);

		// Assert — the first rectangle stops at x = 100; the second, after the restore, doesn't
		Assert.Equal((0, 0, 0), page.GetRgb(75, 75));
		Assert.Equal((255, 255, 255), page.GetRgb(125, 75));
		Assert.Equal((0, 0, 0), page.GetRgb(125, 30));
	}

	[Fact]
	public void GivenATransformWhenARectangleIsFilledThenItIsMoved()
	{
		// Arrange
		Action<PdfDocumentWriter> draw = writer =>
		{
			writer.SaveState();
			writer.Transform(new PdfMatrix(1, 0, 0, 1, 100, 0));
			writer.FillRectangle(0, 0, 20, 20, 0, 0, 0);
			writer.RestoreState();
		};

		// Act
		RenderedPage page = PdfDocumentWriterDrawingTests.Render(draw);

		// Assert
		Assert.Equal((255, 255, 255), page.GetRgb(10, 90));
		Assert.Equal((0, 0, 0), page.GetRgb(110, 90));
	}

	[Fact]
	public void GivenTheDocumentsInformationWhenWrittenThenItIsInTheInfoDictionaryWithUnicodeAsUtf16()
	{
		// Arrange
		using MemoryStream output = new MemoryStream();

		// Act
		using (PdfDocumentWriter writer = new PdfDocumentWriter(output) { Title = "Invoice (May)", Author = "Zo\u00EB", Subject = "Test", Creator = "Tests" })
		{
			writer.BeginPage(PdfDocumentWriterDrawingTests.Width, PdfDocumentWriterDrawingTests.Height);
			writer.EndPage();
			writer.Complete();
		}

		// Assert — Zoë as UTF-16BE with its byte order mark
		string pdf = Encoding.Latin1.GetString(output.ToArray());
		Assert.Contains("/Title (Invoice \\(May\\))", pdf, StringComparison.Ordinal);
		Assert.Contains("/Author <FEFF005A006F00EB>", pdf, StringComparison.Ordinal);
		Assert.Contains("/Subject (Test)", pdf, StringComparison.Ordinal);
		Assert.Contains("/Creator (Tests)", pdf, StringComparison.Ordinal);
		Assert.Contains("/Producer (Latiprimere)", pdf, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenAStateLeftSavedWhenThePageEndsThenThrowsInvalidOperation()
	{
		// Arrange
		using PdfDocumentWriter writer = PdfDocumentWriterDrawingTests.StartPage();
		writer.SaveState();

		// Act
		Action end = writer.EndPage;

		// Assert
		Assert.Throws<InvalidOperationException>(end);
	}

	[Fact]
	public void GivenNoStateSavedWhenRestoredThenThrowsInvalidOperation()
	{
		// Arrange
		using PdfDocumentWriter writer = PdfDocumentWriterDrawingTests.StartPage();

		// Act
		Action restore = writer.RestoreState;

		// Assert
		Assert.Throws<InvalidOperationException>(restore);
	}

	[Fact]
	public void GivenAPathLeftOpenWhenThePageEndsOrTextIsDrawnThenThrowsInvalidOperation()
	{
		// Arrange
		using PdfDocumentWriter writer = PdfDocumentWriterDrawingTests.StartPage();
		writer.MoveTo(0, 0);

		// Act
		Action end = writer.EndPage;
		Action text = () => writer.DrawText(PdfStandardFont.Helvetica, 10, 0, 0, [new PdfTextSegment("a"u8.ToArray(), 0)]);

		// Assert
		Assert.Throws<InvalidOperationException>(end);
		Assert.Throws<InvalidOperationException>(text);
	}

	[Fact]
	public void GivenNoPathWhenOneIsExtendedOrPaintedThenThrowsInvalidOperation()
	{
		// Arrange
		using PdfDocumentWriter writer = PdfDocumentWriterDrawingTests.StartPage();

		// Act
		Action[] actions = [() => writer.LineTo(1, 1), () => writer.CurveTo(1, 1, 2, 2, 3, 3), writer.ClosePath, () => writer.FillPath(), writer.StrokePath, writer.ClipPath, writer.EndPath];

		// Assert
		Assert.All(actions, action => Assert.Throws<InvalidOperationException>(action));
	}

	[Theory]
	[InlineData(new double[0])]
	[InlineData(new[] { 0.0, 0.0 })]
	[InlineData(new[] { -1.0, 2.0 })]
	public void GivenADashPatternThatIsntOneWhenSetThenThrowsArgumentException(double[] lengths)
	{
		// Arrange
		using PdfDocumentWriter writer = PdfDocumentWriterDrawingTests.StartPage();

		// Act
		Action set = () => writer.SetDash(lengths, 0);

		// Assert — an empty pattern is a solid line, so only one that draws nothing, or goes backwards, is refused
		if (lengths.Length == 0)
		{
			set();
		}
		else
		{
			Assert.Throws<ArgumentException>(set);
		}
	}

	[Fact]
	public void GivenANumberThatIsntFiniteWhenDrawingThenThrowsArgumentOutOfRangeAndWritesNothing()
	{
		// Arrange
		using PdfDocumentWriter writer = PdfDocumentWriterDrawingTests.StartPage();

		// Act
		Action[] actions =
		[
			() => writer.MoveTo(double.NaN, 0),
			() => writer.SetLineWidth(double.PositiveInfinity),
			() => writer.SetFillColor(0, double.NaN, 0),
			() => writer.SetFillColor(0, 1.5, 0),
			() => writer.Transform(new PdfMatrix(1, 0, 0, 1, double.NaN, 0)),
		];

		// Assert — the page still ends, so nothing half-written was left
		Assert.All(actions, action => Assert.Throws<ArgumentOutOfRangeException>(action));
		writer.EndPage();
	}

	/// <summary>
	/// Starts a writer on a page.
	/// </summary>
	/// <returns>The writer.</returns>
	private static PdfDocumentWriter StartPage()
	{
		PdfDocumentWriter writer = new PdfDocumentWriter(new MemoryStream());
		writer.BeginPage(PdfDocumentWriterDrawingTests.Width, PdfDocumentWriterDrawingTests.Height);

		return writer;
	}

	/// <summary>
	/// Writes a one-page document and reads it back as text, with each compressed stream inflated after it.
	/// </summary>
	/// <param name="draw">Draws on the page.</param>
	/// <returns>The document's text.</returns>
	private static string WriteOnePage(Action<PdfDocumentWriter> draw)
	{
		byte[] pdf = PdfDocumentWriterDrawingTests.Write(draw);
		string file = Encoding.Latin1.GetString(pdf);
		StringBuilder text = new StringBuilder(file);

		for (int at = file.IndexOf(">>\nstream\n", StringComparison.Ordinal); at >= 0; at = file.IndexOf(">>\nstream\n", at + 1, StringComparison.Ordinal))
		{
			int start = at + ">>\nstream\n".Length;
			int end = file.IndexOf("\nendstream", start, StringComparison.Ordinal);
			string dictionary = file[file.LastIndexOf("obj", at, StringComparison.Ordinal)..at];

			if (dictionary.Contains("/FlateDecode", StringComparison.Ordinal))
			{
				using ZLibStream inflater = new ZLibStream(new MemoryStream(pdf, start, end - start), CompressionMode.Decompress);
				using MemoryStream inflated = new MemoryStream();
				inflater.CopyTo(inflated);
				text.Append('\n').Append(Encoding.Latin1.GetString(inflated.ToArray()));
			}
		}

		return text.ToString();
	}

	/// <summary>
	/// Writes a one-page document.
	/// </summary>
	/// <param name="draw">Draws on the page.</param>
	/// <returns>The PDF.</returns>
	private static byte[] Write(Action<PdfDocumentWriter> draw)
	{
		using MemoryStream output = new MemoryStream();

		using (PdfDocumentWriter writer = new PdfDocumentWriter(output))
		{
			writer.BeginPage(PdfDocumentWriterDrawingTests.Width, PdfDocumentWriterDrawingTests.Height);
			draw(writer);
			writer.EndPage();
			writer.Complete();
		}

		return output.ToArray();
	}

	/// <summary>
	/// Writes a one-page document and renders it at a pixel a point.
	/// </summary>
	/// <param name="draw">Draws on the page.</param>
	/// <returns>The rendered page.</returns>
	private static RenderedPage Render(Action<PdfDocumentWriter> draw)
	{
		using MemoryStream input = new MemoryStream(PdfDocumentWriterDrawingTests.Write(draw));
		using IRasterDocument document = new PdfiumRasterizer().Open(input);

		RasterBand band = RasterBand.Create((int)PdfDocumentWriterDrawingTests.Width, (int)PdfDocumentWriterDrawingTests.Height, 0, (int)PdfDocumentWriterDrawingTests.Height);
		byte[] pixels = new byte[band.ByteCount];
		document.RenderBand(0, band, pixels);

		return new RenderedPage(pixels, band.Stride);
	}

	/// <summary>
	/// Finds the rightmost column with ink.
	/// </summary>
	/// <param name="page">The page.</param>
	/// <returns>The column.</returns>
	private static int InkRight(RenderedPage page)
	{
		for (int x = (int)PdfDocumentWriterDrawingTests.Width - 1; x >= 0; x--)
		{
			if (page.CountDark(x, 0, 1, (int)PdfDocumentWriterDrawingTests.Height) > 0)
			{
				return x;
			}
		}

		return -1;
	}

	/// <summary>
	/// Counts a string's occurrences in another.
	/// </summary>
	/// <param name="text">The text searched.</param>
	/// <param name="value">The string looked for.</param>
	/// <returns>How many times it occurs.</returns>
	private static int Count(string text, string value)
	{
		int count = 0;

		for (int index = text.IndexOf(value, StringComparison.Ordinal); index >= 0; index = text.IndexOf(value, index + 1, StringComparison.Ordinal))
		{
			count++;
		}

		return count;
	}
}
