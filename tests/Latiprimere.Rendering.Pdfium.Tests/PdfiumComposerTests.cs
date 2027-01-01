using System.Text;
using Latiprimere.Rendering.Pdfium.Tests.Builders;
using Latiprimere.Testing.Fixtures;
using Xunit;

namespace Latiprimere.Rendering.Pdfium.Tests;

/// <summary>
/// Placing a PDF's pages on the pages of a new one with PDFium (ADR 0098).
/// </summary>
public sealed class PdfiumComposerTests
{
	private const int A4Width = 595;       // Points
	private const int A4Height = 842;      // Points
	private const int Tolerance = 24;      // How far a colour may differ, of 255, as edges are smoothed

	/// <summary>A page of 400 by 300 points with a red mark at its bottom left and a blue one at its right.</summary>
	private const string Marks = "1 0 0 rg 60 70 100 50 re f 0 0 1 rg 300 200 40 50 re f";

	[Theory]
	[InlineData(RasterRotation.None)]
	[InlineData(RasterRotation.Clockwise90)]
	[InlineData(RasterRotation.Half)]
	[InlineData(RasterRotation.Counterclockwise90)]
	public void GivenAPageTurnedWhenComposedThenItLooksAsThePageRenderedTurned(RasterRotation rotation)
	{
		// Arrange: also a page turned by the PDF itself, and one cropped away from the corner
		PdfiumRasterizer rasterizer = new PdfiumRasterizer();
		byte[] pdf = PdfiumComposerTests.CreatePages("", "/Rotate 90", "/CropBox[50 60 350 260]/Rotate 270");

		for (int page = 0; page < 3; page++)
		{
			PageSize size = PdfiumComposerTests.ReadSizes(rasterizer, pdf)[page];
			PageSize turned = rotation is RasterRotation.None or RasterRotation.Half ? size : new PageSize(size.HeightPoints, size.WidthPoints);

			// Act
			byte[] composed = PdfiumComposerTests.Compose(rasterizer, pdf, new PdfSheet { Size = turned, Placements = [new PdfPlacement(page, 0, 0, turned.WidthPoints, turned.HeightPoints, rotation)] });

			// Assert
			byte[] expected = PdfiumComposerTests.Render(rasterizer, pdf, page, (int)turned.WidthPoints, (int)turned.HeightPoints, rotation);
			byte[] actual = PdfiumComposerTests.Render(rasterizer, composed, 0, (int)turned.WidthPoints, (int)turned.HeightPoints);
			Assert.Equal(0, PdfiumComposerTests.CountDifferences(expected, actual));
			Assert.Contains(actual, value => value < 100);
		}
	}

	[Fact]
	public void GivenTwoPagesOnASheetWhenComposedThenEachIsWhereItWasPlacedAtItsSize()
	{
		// Arrange: the second page half size, 100 points from the left and 400 from the top
		PdfiumRasterizer rasterizer = new PdfiumRasterizer();
		byte[] pdf = PdfiumComposerTests.CreatePages("", "");

		PdfSheet sheet = new PdfSheet
		{
			Size = new PageSize(PdfiumComposerTests.A4Width, PdfiumComposerTests.A4Height),
			Placements = [new PdfPlacement(0, 0, 0, 400, 300), new PdfPlacement(1, 100, 400, 200, 150)]
		};

		// Act
		byte[] composed = PdfiumComposerTests.Compose(rasterizer, pdf, sheet);

		// Assert: the red mark's middle, 110 across and 95 up in the page
		Assert.Equal([new PageSize(PdfiumComposerTests.A4Width, PdfiumComposerTests.A4Height)], PdfiumComposerTests.ReadSizes(rasterizer, composed));
		byte[] pixels = PdfiumComposerTests.Render(rasterizer, composed, 0, PdfiumComposerTests.A4Width, PdfiumComposerTests.A4Height);
		Assert.Equal((255, 0, 0), PdfiumComposerTests.GetColour(pixels, 110, 205));
		Assert.Equal((255, 0, 0), PdfiumComposerTests.GetColour(pixels, 155, 502));
		Assert.Equal((255, 255, 255), PdfiumComposerTests.GetColour(pixels, 155, 350));
	}

	[Fact]
	public void GivenSheetsWithDifferentNumbersOfPagesWhenComposedThenNoneHasMoreThanItsOwn()
	{
		// Arrange: sixteen pages, then none, then one
		PdfiumRasterizer rasterizer = new PdfiumRasterizer();
		byte[] pdf = PdfiumComposerTests.CreatePages("", "");
		PageSize size = new PageSize(400, 300);
		PdfPlacement[] sixteen = [.. Enumerable.Range(0, 16).Select(slot => new PdfPlacement(slot % 2, slot % 4 * 100, slot / 4 * 75, 100, 75))];

		// Act
		byte[] composed = PdfiumComposerTests.Compose
		(
			rasterizer,
			pdf,
			new PdfSheet { Size = size, Placements = sixteen },
			new PdfSheet { Size = size },
			new PdfSheet { Size = size, Placements = [new PdfPlacement(1, 0, 0, 400, 300)] }
		);

		// Assert: in the first, the last page's red mark too
		Assert.Equal([size, size, size], PdfiumComposerTests.ReadSizes(rasterizer, composed));
		Assert.Equal((255, 0, 0), PdfiumComposerTests.GetColour(PdfiumComposerTests.Render(rasterizer, composed, 0, 400, 300), 327, 276, 400));
		Assert.All(PdfiumComposerTests.Render(rasterizer, composed, 1, 400, 300), value => Assert.Equal(255, value));
		Assert.Equal(0, PdfiumComposerTests.CountDifferences(PdfiumComposerTests.Render(rasterizer, pdf, 1, 400, 300), PdfiumComposerTests.Render(rasterizer, composed, 2, 400, 300)));
	}

	[Fact]
	public void GivenMoreSheetsThanAreMadeAtOnceWhenComposedThenEveryOneIsThereInOrder()
	{
		// Arrange: 100 are made at a time
		PdfiumRasterizer rasterizer = new PdfiumRasterizer();
		byte[] pdf = PdfiumComposerTests.CreatePages("");
		PdfSheet[] sheets = [.. Enumerable.Range(0, 201).Select(index => new PdfSheet { Size = new PageSize(300 + index, 300), Placements = [new PdfPlacement(0, 0, 0, 200, 150)] })];

		// Act
		byte[] composed = PdfiumComposerTests.Compose(rasterizer, pdf, sheets);

		// Assert
		Assert.Equal(sheets.Select(sheet => sheet.Size), PdfiumComposerTests.ReadSizes(rasterizer, composed));
		Assert.All([0, 99, 100, 199, 200], page => Assert.Equal((255, 0, 0), PdfiumComposerTests.GetColour(PdfiumComposerTests.Render(rasterizer, composed, page, 300 + page, 300), 55, 102, 300 + page)));
	}

	[Fact]
	public void GivenTextWhenComposedInGreyThenItIsStillText()
	{
		// Arrange
		PdfiumRasterizer rasterizer = new PdfiumRasterizer();
		byte[] pdf = PdfFile.Create
		(
			"<</Type/Catalog/Pages 2 0 R>>",
			"<</Type/Pages/Kids[3 0 R]/Count 1>>",
			"<</Type/Page/Parent 2 0 R/MediaBox[0 0 400 300]/Contents 4 0 R/Resources<</Font<</F 5 0 R>>>>>>",
			PdfFile.Stream("BT /F 20 Tf 50 200 Td (STILLTEXT) Tj ET"),
			"<</Type/Font/Subtype/Type1/BaseFont/Helvetica>>"
		);

		// Act
		byte[] composed = PdfiumComposerTests.Compose(rasterizer, pdf, new PdfComposeOptions { IsGrayscale = true }, PdfiumComposerTests.CreateWholePage());

		// Assert
		Assert.Contains("(STILLTEXT) Tj", PdfFile.ReadText(composed), StringComparison.Ordinal);
		Assert.Contains(PdfiumComposerTests.Render(rasterizer, composed, 0, 400, 300), value => value < 100);
	}

	[Fact]
	public void GivenGreyWhenComposedThenColoursAreAsLightAsTheyWereAndBlankPaperStaysWhite()
	{
		// Arrange
		PdfiumRasterizer rasterizer = new PdfiumRasterizer();
		byte[] pdf = PdfiumComposerTests.CreatePages("");

		// Act
		byte[] composed = PdfiumComposerTests.Compose(rasterizer, pdf, new PdfComposeOptions { IsGrayscale = true }, PdfiumComposerTests.CreateWholePage());

		// Assert: red is lighter than blue, as in PDFium's own grey
		byte[] pixels = PdfiumComposerTests.Render(rasterizer, composed, 0, 400, 300);
		byte[] grey = PdfiumComposerTests.RenderGrey(rasterizer, pdf);
		(int Red, int Green, int Blue) red = PdfiumComposerTests.GetColour(pixels, 110, 205, 400);
		(int Red, int Green, int Blue) blue = PdfiumComposerTests.GetColour(pixels, 320, 75, 400);
		Assert.All([red, blue], colour => Assert.True(colour.Red == colour.Green && colour.Green == colour.Blue));
		Assert.InRange(red.Red, grey[(205 * 400) + 110] - 3, grey[(205 * 400) + 110] + 3);
		Assert.InRange(blue.Red, grey[(75 * 400) + 320] - 3, grey[(75 * 400) + 320] + 3);
		Assert.Equal((255, 255, 255), PdfiumComposerTests.GetColour(pixels, 10, 10, 400));
	}

	[Fact]
	public void GivenAnImageEveryPageSharesWhenComposedThenItIsWrittenOnce()
	{
		// Arrange: 30 KB of noise on each of 20 pages
		const int pages = 20;
		PdfiumRasterizer rasterizer = new PdfiumRasterizer();
		byte[] noise = new byte[30_000];
		new Random(1).NextBytes(noise);
		string kids = string.Join(' ', Enumerable.Range(5, pages).Select(number => $"{number} 0 R"));

		byte[] pdf = PdfFile.Create
		([
			"<</Type/Catalog/Pages 2 0 R>>",
			$"<</Type/Pages/Kids[{kids}]/Count {pages}/MediaBox[0 0 400 300]/Resources<</XObject<</I 3 0 R>>>>>>",
			PdfFile.Stream(Encoding.Latin1.GetString(noise), "/Type/XObject/Subtype/Image/Width 100/Height 100/BitsPerComponent 8/ColorSpace/DeviceRGB"),
			PdfFile.Stream("200 0 0 200 50 50 cm /I Do"),
			.. Enumerable.Repeat("<</Type/Page/Parent 2 0 R/Contents 4 0 R>>", pages)
		]);

		// Act
		byte[] composed = PdfiumComposerTests.Compose(rasterizer, pdf, [.. Enumerable.Range(0, pages).Select(PdfiumComposerTests.CreateWholePage)]);

		// Assert
		Assert.InRange(composed.Length, noise.Length, 2 * noise.Length);
	}

	[Fact]
	public void GivenNotesAndAFilledInFieldWhenComposedThenThoseThatPrintAreOnThePage()
	{
		// Arrange: a filled-in field, a stamp, and a stamp that is hidden
		PdfiumRasterizer rasterizer = new PdfiumRasterizer();

		byte[] pdf = PdfFile.Create
		(
			"<</Type/Catalog/Pages 2 0 R/AcroForm<</Fields[5 0 R]>>>>",
			"<</Type/Pages/Kids[3 0 R]/Count 1>>",
			"<</Type/Page/Parent 2 0 R/MediaBox[0 0 400 300]/Contents 4 0 R/Annots[5 0 R 6 0 R 7 0 R]>>",
			PdfFile.Stream("0 1 0 rg 10 10 20 20 re f"),
			"<</Type/Annot/Subtype/Widget/FT/Tx/T(Field)/Rect[100 100 150 150]/F 4/AP<</N 8 0 R>>>>",
			"<</Type/Annot/Subtype/Stamp/Rect[200 100 250 150]/F 4/AP<</N 9 0 R>>>>",
			"<</Type/Annot/Subtype/Stamp/Rect[300 100 350 150]/F 2/AP<</N 9 0 R>>>>",
			PdfFile.Stream("0 0 1 rg 0 0 50 50 re f", "/Type/XObject/Subtype/Form/BBox[0 0 50 50]"),
			PdfFile.Stream("1 0 0 rg 0 0 50 50 re f", "/Type/XObject/Subtype/Form/BBox[0 0 50 50]")
		);

		// Act: the same page twice, as on two copies of a card
		byte[] composed = PdfiumComposerTests.Compose(rasterizer, pdf, PdfiumComposerTests.CreateWholePage(), PdfiumComposerTests.CreateWholePage());

		// Assert
		byte[] pixels = PdfiumComposerTests.Render(rasterizer, composed, 1, 400, 300);
		Assert.Equal((0, 0, 255), PdfiumComposerTests.GetColour(pixels, 125, 175, 400));
		Assert.Equal((255, 0, 0), PdfiumComposerTests.GetColour(pixels, 225, 175, 400));
		Assert.Equal((255, 255, 255), PdfiumComposerTests.GetColour(pixels, 325, 175, 400));
		Assert.Equal((0, 255, 0), PdfiumComposerTests.GetColour(pixels, 20, 280, 400));
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public void GivenAFormWhenComposedThenItLooksAsThePageRendered(bool hasLayer)
	{
		// Arrange: a highlight and a text that leave their looks to the viewer too
		PdfiumRasterizer rasterizer = new PdfiumRasterizer();
		byte[] pdf = FormPdf.Create(hasLayer);

		// Act
		byte[] composed = PdfiumComposerTests.Compose(rasterizer, pdf, PdfiumComposerTests.CreateWholePage());

		// Assert
		byte[] pixels = PdfiumComposerTests.Render(rasterizer, composed, 0, 400, 300);
		Assert.Equal(0, PdfiumComposerTests.CountDifferences(PdfiumComposerTests.Render(rasterizer, pdf, 0, 400, 300), pixels));
		Assert.Equal((0, 0, 255), PdfiumComposerTests.GetColour(pixels, FormPdf.Field.X, FormPdf.Field.Y, 400));
		Assert.Equal((255, 255, 0), PdfiumComposerTests.GetColour(pixels, FormPdf.Highlight.X, FormPdf.Highlight.Y, 400));
	}

	[Fact]
	public void GivenAHighlightThatDoesNotSayHowItLooksWhenComposedThenItIsOnThePage()
	{
		// Arrange: with no form on the page
		PdfiumRasterizer rasterizer = new PdfiumRasterizer();
		byte[] pdf = PdfiumComposerTests.CreatePages("/Annots[<</Type/Annot/Subtype/Highlight/C[1 1 0]/QuadPoints[200 150 250 150 200 100 250 100]/Rect[200 100 250 150]/F 4>>]");

		// Act
		byte[] composed = PdfiumComposerTests.Compose(rasterizer, pdf, PdfiumComposerTests.CreateWholePage());

		// Assert
		byte[] pixels = PdfiumComposerTests.Render(rasterizer, composed, 0, 400, 300);
		Assert.Equal(0, PdfiumComposerTests.CountDifferences(PdfiumComposerTests.Render(rasterizer, pdf, 0, 400, 300), pixels));
		Assert.Equal((255, 255, 0), PdfiumComposerTests.GetColour(pixels, 225, 175, 400));
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public void GivenAHiddenLayerWhenComposedThenItIsRefusedAndNothingIsWritten(bool isCompressed)
	{
		// Arrange
		PdfiumRasterizer rasterizer = new PdfiumRasterizer();
		byte[] pdf = LayeredPdf.Create("/OFF[5 0 R]", isCompressed);
		using MemoryStream destination = new MemoryStream();

		// Act
		void compose()
		{
			rasterizer.Compose(PrintContent.FromPdf(new MemoryStream(pdf)), [PdfiumComposerTests.CreateWholePage()], destination, cancellationToken: TestContext.Current.CancellationToken);
		}

		// Assert
		PrintException exception = Assert.Throws<PrintException>(compose);
		Assert.Contains("Page 1 of the PDF has a hidden layer", exception.Message, StringComparison.Ordinal);
		Assert.Equal(0, destination.Length);
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public void GivenLayersThatAllShowWhenComposedThenTheyAreOnThePage(bool isCompressed)
	{
		// Arrange
		PdfiumRasterizer rasterizer = new PdfiumRasterizer();
		byte[] pdf = LayeredPdf.Create("", isCompressed);

		// Act
		byte[] composed = PdfiumComposerTests.Compose(rasterizer, pdf, PdfiumComposerTests.CreateWholePage());

		// Assert
		Assert.Equal((255, 0, 0), PdfiumComposerTests.GetColour(PdfiumComposerTests.Render(rasterizer, composed, 0, 400, 300), 225, 125, 400));
	}

	[Fact]
	public void GivenAPasswordWhenComposedThenThePagesArePlaced()
	{
		// Arrange
		PdfiumRasterizer rasterizer = new PdfiumRasterizer();
		using FileStream content = TestDocuments.Open(TestDocuments.LineArtWithPassword);
		using MemoryStream destination = new MemoryStream();
		PdfSheet sheet = new PdfSheet { Size = new PageSize(400, 300), Placements = [new PdfPlacement(0, 0, 0, 200, 300)] };

		// Act
		rasterizer.Compose(PrintContent.FromPdf(content, TestDocuments.LineArtPassword), [sheet], destination, cancellationToken: TestContext.Current.CancellationToken);

		// Assert: readable without it
		Assert.Contains(PdfiumComposerTests.Render(rasterizer, destination.ToArray(), 0, 400, 300), value => value < 100);
	}

	[Fact]
	public void GivenAPdfProtectedAgainstChangesWhenComposedThenItIsRefusedAndNothingIsWritten()
	{
		// Arrange: it opens without a password
		PdfiumRasterizer rasterizer = new PdfiumRasterizer();
		using FileStream content = TestDocuments.Open(TestDocuments.LineArtProtected);
		using MemoryStream destination = new MemoryStream();

		// Act
		void compose()
		{
			rasterizer.Compose(PrintContent.FromPdf(content), [PdfiumComposerTests.CreateWholePage()], destination, cancellationToken: TestContext.Current.CancellationToken);
		}

		// Assert
		PrintException exception = Assert.Throws<PrintException>(compose);
		Assert.Contains("protected against changes", exception.Message, StringComparison.Ordinal);
		Assert.Equal(0, destination.Length);
	}

	[Theory]
	[InlineData("/BaseState/OFF")]
	[InlineData("/BaseState/OFF/ON[4 0 R]/OFF[]")]
	public void GivenALayerHiddenInAnotherWayWhenComposedThenItIsRefused(string state)
	{
		// Arrange
		PdfiumRasterizer rasterizer = new PdfiumRasterizer();
		byte[] pdf = LayeredPdf.Create(state, isCompressed: true);

		// Act
		Action compose = () => PdfiumComposerTests.Compose(rasterizer, pdf, PdfiumComposerTests.CreateWholePage());

		// Assert
		Assert.Contains("hidden layer", Assert.Throws<PrintException>(compose).Message, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenARuleThatHidesSomethingWhileALayerShowsWhenComposedThenItIsStillHidden()
	{
		// Arrange: a red square on a rule that hides it while the green layer shows, so no layer is off
		PdfiumRasterizer rasterizer = new PdfiumRasterizer();

		byte[] pdf = PdfFile.Create
		(
			"<</Type/Catalog/Pages 2 0 R/OCProperties<</OCGs[4 0 R]/D<</OFF[]>>>>>>",
			"<</Type/Pages/Kids[3 0 R]/Count 1>>",
			"<</Type/Page/Parent 2 0 R/MediaBox[0 0 400 300]/Contents 6 0 R/Resources<</Properties<</G 4 0 R/R 5 0 R>>>>>>",
			"<</Type/OCG/Name(Green)>>",
			"<</Type/OCMD/OCGs[4 0 R]/P/AllOff>>",
			PdfFile.Stream("/OC /G BDC 0 1 0 rg 10 10 100 100 re f EMC /OC /R BDC 1 0 0 rg 200 150 50 50 re f EMC")
		);

		// Act
		byte[] composed = PdfiumComposerTests.Compose(rasterizer, pdf, PdfiumComposerTests.CreateWholePage());

		// Assert
		byte[] pixels = PdfiumComposerTests.Render(rasterizer, composed, 0, 400, 300);
		Assert.Equal((0, 255, 0), PdfiumComposerTests.GetColour(pixels, 50, 240, 400));
		Assert.Equal((255, 255, 255), PdfiumComposerTests.GetColour(pixels, 225, 125, 400));
	}

	[Fact]
	public void GivenWhatCannotBeComposedWhenComposedThenItIsRefusedByName()
	{
		// Arrange
		PdfiumRasterizer rasterizer = new PdfiumRasterizer();
		byte[] pdf = PdfiumComposerTests.CreatePages("");
		PageSize size = new PageSize(400, 300);

		ArgumentException refuse(PrintContent document, IReadOnlyList<PdfSheet> sheets, Stream destination)
		{
			return Assert.ThrowsAny<ArgumentException>(() => rasterizer.Compose(document, sheets, destination));
		}

		PrintContent open()
		{
			return PrintContent.FromPdf(new MemoryStream(pdf));
		}

		// Act and assert
		Assert.Equal("document", refuse(null!, [new PdfSheet { Size = size }], new MemoryStream()).ParamName);
		Assert.Equal("document", refuse(PrintContent.FromPng(new MemoryStream(pdf)), [new PdfSheet { Size = size }], new MemoryStream()).ParamName);
		Assert.Equal("sheets", refuse(open(), null!, new MemoryStream()).ParamName);
		Assert.Equal("sheets", refuse(open(), [], new MemoryStream()).ParamName);
		Assert.Equal("sheets", refuse(open(), [null!], new MemoryStream()).ParamName);
		Assert.Equal("sheets", refuse(open(), [new PdfSheet { Size = default }], new MemoryStream()).ParamName);
		Assert.Equal("sheets", refuse(open(), [new PdfSheet { Size = size, Placements = [new PdfPlacement(0, 0, 0, 0, 10)] }], new MemoryStream()).ParamName);
		Assert.Equal("sheets", refuse(open(), [new PdfSheet { Size = size, Placements = [new PdfPlacement(0, double.NaN, 0, 10, 10)] }], new MemoryStream()).ParamName);
		Assert.Equal("sheets", refuse(open(), [new PdfSheet { Size = size, Placements = [new PdfPlacement(0, 0, 0, 10, 10, (RasterRotation)4)] }], new MemoryStream()).ParamName);
		Assert.Contains("page 2 placed on it, but the document has 1", refuse(open(), [new PdfSheet { Size = size, Placements = [new PdfPlacement(1, 0, 0, 10, 10)] }], new MemoryStream()).Message, StringComparison.Ordinal);
		Assert.Equal("destination", refuse(open(), [new PdfSheet { Size = size }], null!).ParamName);
		Assert.Equal("destination", refuse(open(), [new PdfSheet { Size = size }], new MemoryStream([], writable: false)).ParamName);
	}

	[Fact]
	public void GivenACancelledTokenWhenComposedThenNothingIsWritten()
	{
		// Arrange
		PdfiumRasterizer rasterizer = new PdfiumRasterizer();
		using MemoryStream destination = new MemoryStream();
		CancellationToken cancelled = new CancellationToken(canceled: true);

		// Act
		void compose()
		{
			rasterizer.Compose(PrintContent.FromPdf(new MemoryStream(PdfiumComposerTests.CreatePages(""))), [PdfiumComposerTests.CreateWholePage()], destination, null, cancelled);
		}

		// Assert
		Assert.Throws<OperationCanceledException>(compose);
		Assert.Equal(0, destination.Length);
	}

	[Theory]
	[InlineData("....../Name [1]", 5, true)]
	[InlineData("....../Name [1]", 7, true)]
	[InlineData("....../Name [1]", 1, true)]
	[InlineData("....../Name [1]", 100, true)]
	[InlineData("/Name[1]...", 3, true)]
	[InlineData("/Nam./Nam./....", 3, false)]
	[InlineData("/Na", 1, false)]
	[InlineData(".../Name[].....", 1, false)]
	[InlineData(".../Name[].....", 6, false)]
	[InlineData(".../Name[].....", 100, false)]
	[InlineData("/Name[]/Name[1]", 4, true)]
	[InlineData("/Name[]/Name[1]", 100, true)]
	public void GivenANameInBlocksOfAnySizeWhenSearchedThenItIsFoundOnlyIfItCounts(string text, int blockSize, bool expected)
	{
		// Arrange
		using NameSearchStream search = new NameSearchStream("/Name"u8, "/Name[]"u8);

		// Act
		foreach (byte[] block in Encoding.Latin1.GetBytes(text).Chunk(blockSize))
		{
			search.Write(block, 0, block.Length);
		}

		// Assert
		Assert.Equal(expected, search.IsFound);
	}

	/// <summary>
	/// Makes a PDF with a page of <see cref="Marks"/>, 400 by 300 points, for each set of entries.
	/// </summary>
	/// <param name="entries">What each page's dictionary has besides.</param>
	/// <returns>The PDF.</returns>
	private static byte[] CreatePages(params string[] entries)
	{
		string kids = string.Join(' ', Enumerable.Range(4, entries.Length).Select(number => $"{number} 0 R"));

		return PdfFile.Create
		([
			"<</Type/Catalog/Pages 2 0 R>>",
			$"<</Type/Pages/Kids[{kids}]/Count {entries.Length}>>",
			PdfFile.Stream(PdfiumComposerTests.Marks),
			.. entries.Select(entry => $"<</Type/Page/Parent 2 0 R/MediaBox[0 0 400 300]/Contents 3 0 R{entry}>>")
		]);
	}

	/// <summary>
	/// Makes a sheet that is one page of 400 by 300 points.
	/// </summary>
	/// <param name="page">The page, from 0.</param>
	/// <returns>The sheet.</returns>
	private static PdfSheet CreateWholePage(int page = 0)
	{
		return new PdfSheet { Size = new PageSize(400, 300), Placements = [new PdfPlacement(page, 0, 0, 400, 300)] };
	}

	/// <summary>
	/// Composes sheets in colour.
	/// </summary>
	/// <param name="rasterizer">The composer.</param>
	/// <param name="pdf">The PDF.</param>
	/// <param name="sheets">The sheets.</param>
	/// <returns>The new PDF.</returns>
	private static byte[] Compose(PdfiumRasterizer rasterizer, byte[] pdf, params PdfSheet[] sheets)
	{
		return PdfiumComposerTests.Compose(rasterizer, pdf, PdfComposeOptions.Default, sheets);
	}

	/// <summary>
	/// Composes sheets.
	/// </summary>
	/// <param name="rasterizer">The composer.</param>
	/// <param name="pdf">The PDF.</param>
	/// <param name="options">How.</param>
	/// <param name="sheets">The sheets.</param>
	/// <returns>The new PDF.</returns>
	private static byte[] Compose(PdfiumRasterizer rasterizer, byte[] pdf, PdfComposeOptions options, params PdfSheet[] sheets)
	{
		using MemoryStream destination = new MemoryStream();
		rasterizer.Compose(PrintContent.FromPdf(new MemoryStream(pdf)), sheets, destination, options, TestContext.Current.CancellationToken);

		return destination.ToArray();
	}

	/// <summary>
	/// Reads the size of each page of a PDF.
	/// </summary>
	/// <param name="rasterizer">The rasterizer.</param>
	/// <param name="pdf">The PDF.</param>
	/// <returns>The sizes.</returns>
	private static List<PageSize> ReadSizes(PdfiumRasterizer rasterizer, byte[] pdf)
	{
		using IRasterDocument document = rasterizer.Open(new MemoryStream(pdf));

		return [.. Enumerable.Range(0, document.PageCount).Select(document.GetPageSize)];
	}

	/// <summary>
	/// Renders a page in colour.
	/// </summary>
	/// <param name="rasterizer">The rasterizer.</param>
	/// <param name="pdf">The PDF.</param>
	/// <param name="page">The page.</param>
	/// <param name="width">How wide, in pixels.</param>
	/// <param name="height">How high.</param>
	/// <param name="rotation">How far it is turned.</param>
	/// <returns>The pixels, four bytes each.</returns>
	private static byte[] Render(PdfiumRasterizer rasterizer, byte[] pdf, int page, int width, int height, RasterRotation rotation = RasterRotation.None)
	{
		using IRasterDocument document = rasterizer.Open(new MemoryStream(pdf));
		RasterBand band = RasterBand.Create(width, height, 0, height, RasterPixelFormat.Bgra32) with { Rotation = rotation };
		byte[] pixels = new byte[band.ByteCount];
		document.RenderBand(page, band, pixels);

		return pixels;
	}

	/// <summary>
	/// Renders the first page, 400 by 300 points, in PDFium's own grey.
	/// </summary>
	/// <param name="rasterizer">The rasterizer.</param>
	/// <param name="pdf">The PDF.</param>
	/// <returns>The pixels, a byte each.</returns>
	private static byte[] RenderGrey(PdfiumRasterizer rasterizer, byte[] pdf)
	{
		using IRasterDocument document = rasterizer.Open(new MemoryStream(pdf));
		RasterBand band = RasterBand.Create(400, 300, 0, 300, RasterPixelFormat.Gray8);
		byte[] pixels = new byte[band.ByteCount];
		document.RenderBand(0, band, pixels);

		return pixels;
	}

	/// <summary>
	/// Counts the bytes of two pictures that differ by more than smoothing.
	/// </summary>
	/// <param name="expected">One.</param>
	/// <param name="actual">The other.</param>
	/// <returns>How many.</returns>
	private static int CountDifferences(byte[] expected, byte[] actual)
	{
		Assert.Equal(expected.Length, actual.Length);

		return expected.Zip(actual).Count(pair => Math.Abs(pair.First - pair.Second) > PdfiumComposerTests.Tolerance);
	}

	/// <summary>
	/// Reads a pixel's colour.
	/// </summary>
	/// <param name="pixels">The picture.</param>
	/// <param name="x">How far across.</param>
	/// <param name="y">How far down.</param>
	/// <param name="width">The picture's width.</param>
	/// <returns>Its red, green and blue.</returns>
	private static (int Red, int Green, int Blue) GetColour(byte[] pixels, int x, int y, int width = PdfiumComposerTests.A4Width)
	{
		int start = ((y * width) + x) * 4;

		return (pixels[start + 2], pixels[start + 1], pixels[start]);
	}
}
