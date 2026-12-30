using Latiprimere.Rendering.Pdfium.Tests.Builders;
using Latiprimere.Testing.Fixtures;
using Xunit;

namespace Latiprimere.Rendering.Pdfium.Tests;

/// <summary>
/// Combining PDFs into one with PDFium, so several documents print as one job (ADR 0087).
/// </summary>
public sealed class PdfiumCombinerTests
{
	[Fact]
	public void GivenOnePageAndThreePagePdfsWhenCombinedThenTheResultHasEveryPageInOrder()
	{
		// Arrange
		PdfiumRasterizer rasterizer = new PdfiumRasterizer();
		using FileStream cover = TestDocuments.Open(TestDocuments.MixedOnePage);
		using FileStream body = TestDocuments.Open(TestDocuments.ThreePages);
		using MemoryStream combined = new MemoryStream();

		// Act
		int pages = rasterizer.Combine([PrintContent.FromPdf(cover), PrintContent.FromPdf(body)], combined);

		// Assert
		Assert.Equal(4, pages);
		List<PageSize> sizes = PdfiumCombinerTests.ReadSizes(rasterizer, combined);

		Assert.Equal
		(
			[.. PdfiumCombinerTests.ReadSizes(rasterizer, TestDocuments.MixedOnePage), .. PdfiumCombinerTests.ReadSizes(rasterizer, TestDocuments.ThreePages)],
			sizes
		);
	}

	[Fact]
	public void GivenPageMultipleOfTwoWhenCombinedThenAnOddDocumentIsFollowedByABlankPageOfItsLastPagesSize()
	{
		// Arrange
		PdfiumRasterizer rasterizer = new PdfiumRasterizer();
		using FileStream cover = TestDocuments.Open(TestDocuments.MixedOnePage);
		using FileStream body = TestDocuments.Open(TestDocuments.ThreePages);
		using MemoryStream combined = new MemoryStream();

		// Act
		int pages = rasterizer.Combine([PrintContent.FromPdf(cover), PrintContent.FromPdf(body)], combined, new PdfCombineOptions { PageMultiple = 2 });

		// Assert: the cover, a blank back for it, then the body, which starts on a new sheet
		Assert.Equal(5, pages);
		combined.Position = 0;
		using IRasterDocument document = rasterizer.Open(combined);
		Assert.Equal(5, document.PageCount);
		Assert.Equal(document.GetPageSize(0), document.GetPageSize(1));
		Assert.True(PdfiumCombinerTests.IsBlank(document, 1));
		Assert.False(PdfiumCombinerTests.IsBlank(document, 0));
		Assert.False(PdfiumCombinerTests.IsBlank(document, 2));
	}

	[Fact]
	public void GivenPageMultipleWhenTheLastDocumentIsOddThenNoBlankPageFollowsIt()
	{
		// Arrange
		PdfiumRasterizer rasterizer = new PdfiumRasterizer();
		using FileStream body = TestDocuments.Open(TestDocuments.ThreePages);
		using FileStream back = TestDocuments.Open(TestDocuments.MixedOnePage);
		using MemoryStream combined = new MemoryStream();

		// Act
		int pages = rasterizer.Combine([PrintContent.FromPdf(body), PrintContent.FromPdf(back)], combined, new PdfCombineOptions { PageMultiple = 2 });

		// Assert: three pages and a blank, then the last page with nothing after it
		Assert.Equal(5, pages);
		combined.Position = 0;
		using IRasterDocument document = rasterizer.Open(combined);
		Assert.True(PdfiumCombinerTests.IsBlank(document, 3));
		Assert.False(PdfiumCombinerTests.IsBlank(document, 4));
	}

	[Fact]
	public void GivenPageMultipleOfFourWhenCombinedThenEachDocumentButTheLastIsPaddedToAMultipleOfFour()
	{
		// Arrange: two pages a sheet, two-sided
		PdfiumRasterizer rasterizer = new PdfiumRasterizer();
		using FileStream cover = TestDocuments.Open(TestDocuments.MixedOnePage);
		using FileStream body = TestDocuments.Open(TestDocuments.ThreePages);
		using FileStream back = TestDocuments.Open(TestDocuments.MixedOnePage);
		using MemoryStream combined = new MemoryStream();

		// Act
		int pages = rasterizer.Combine
		(
			[PrintContent.FromPdf(cover), PrintContent.FromPdf(body), PrintContent.FromPdf(back)],
			combined,
			new PdfCombineOptions { PageMultiple = 4 }
		);

		// Assert: 1 + 3 blanks, 3 + 1 blank, 1
		Assert.Equal(9, pages);
	}

	[Fact]
	public void GivenPasswordProtectedPdfWithItsPasswordWhenCombinedThenItsPagesAreIncludedAndTheResultNeedsNoPassword()
	{
		// Arrange
		PdfiumRasterizer rasterizer = new PdfiumRasterizer();
		using FileStream cover = TestDocuments.Open(TestDocuments.MixedOnePage);
		using FileStream locked = TestDocuments.Open(TestDocuments.LineArtWithPassword);
		using MemoryStream combined = new MemoryStream();

		// Act
		int pages = rasterizer.Combine([PrintContent.FromPdf(cover), PrintContent.FromPdf(locked, TestDocuments.LineArtPassword)], combined);

		// Assert
		combined.Position = 0;
		using IRasterDocument document = rasterizer.Open(combined);
		Assert.Equal(pages, document.PageCount);
		Assert.True(pages >= 2);
	}

	[Fact]
	public void GivenPasswordProtectedPdfWithoutItsPasswordWhenCombinedThenThrowsPrintExceptionAndWritesNothing()
	{
		// Arrange
		PdfiumRasterizer rasterizer = new PdfiumRasterizer();
		using FileStream cover = TestDocuments.Open(TestDocuments.MixedOnePage);
		using FileStream locked = TestDocuments.Open(TestDocuments.LineArtWithPassword);
		using MemoryStream combined = new MemoryStream();

		// Act
		Action combine = () => rasterizer.Combine([PrintContent.FromPdf(cover), PrintContent.FromPdf(locked)], combined);

		// Assert
		Assert.Throws<PrintException>(combine);
		Assert.Equal(0, combined.Length);
	}

	[Fact]
	public void GivenDamagedPdfWhenCombinedThenThrowsPrintExceptionAndWritesNothing()
	{
		// Arrange
		PdfiumRasterizer rasterizer = new PdfiumRasterizer();
		using FileStream cover = TestDocuments.Open(TestDocuments.MixedOnePage);
		using MemoryStream damaged = new MemoryStream("%PDF-1.7 not really"u8.ToArray());
		using MemoryStream combined = new MemoryStream();

		// Act
		Action combine = () => rasterizer.Combine([PrintContent.FromPdf(cover), PrintContent.FromPdf(damaged)], combined);

		// Assert
		Assert.Throws<PrintException>(combine);
		Assert.Equal(0, combined.Length);
	}

	[Fact]
	public void GivenDocumentThatIsntAPdfWhenCombinedThenThrowsArgumentExceptionBeforeReadingAnything()
	{
		// Arrange
		PdfiumRasterizer rasterizer = new PdfiumRasterizer();
		using FileStream cover = TestDocuments.Open(TestDocuments.MixedOnePage);
		using MemoryStream combined = new MemoryStream();

		// Act
		Action combine = () => rasterizer.Combine([PrintContent.FromPdf(cover), PrintContent.FromText("Hello")], combined);

		// Assert
		ArgumentException exception = Assert.Throws<ArgumentException>(combine);
		Assert.Equal("documents", exception.ParamName);
		Assert.Equal(0, cover.Position);
	}

	[Fact]
	public void GivenEmptyListWhenCombinedThenThrowsArgumentException()
	{
		// Arrange
		PdfiumRasterizer rasterizer = new PdfiumRasterizer();
		using MemoryStream combined = new MemoryStream();

		// Act
		Action combine = () => rasterizer.Combine([], combined);

		// Assert
		ArgumentException exception = Assert.Throws<ArgumentException>(combine);
		Assert.Equal("documents", exception.ParamName);
	}

	[Fact]
	public void GivenDestinationThatCantBeWrittenWhenCombinedThenThrowsArgumentException()
	{
		// Arrange
		PdfiumRasterizer rasterizer = new PdfiumRasterizer();
		using FileStream cover = TestDocuments.Open(TestDocuments.MixedOnePage);
		using MemoryStream readOnly = new MemoryStream([], writable: false);

		// Act
		Action combine = () => rasterizer.Combine([PrintContent.FromPdf(cover)], readOnly);

		// Assert
		ArgumentException exception = Assert.Throws<ArgumentException>(combine);
		Assert.Equal("destination", exception.ParamName);
	}

	[Fact]
	public void GivenDestinationThatFailsWhenCombinedThenItsFailureIsThrown()
	{
		// Arrange
		PdfiumRasterizer rasterizer = new PdfiumRasterizer();
		using FileStream cover = TestDocuments.Open(TestDocuments.MixedOnePage);
		using FailingWriteStream destination = new FailingWriteStream();

		// Act
		Action combine = () => rasterizer.Combine([PrintContent.FromPdf(cover)], destination);

		// Assert
		IOException exception = Assert.Throws<IOException>(combine);
		Assert.Equal(FailingWriteStream.Message, exception.Message);
	}

	[Fact]
	public void GivenABudgetWhenCombinedThenNothingIsHeldAfterwards()
	{
		// Arrange
		PdfiumRasterizer rasterizer = new PdfiumRasterizer(new PdfiumOptions { MaxOpenDocumentBytes = 64L * 1024 * 1024 });
		using FileStream cover = TestDocuments.Open(TestDocuments.MixedOnePage);
		using FileStream body = TestDocuments.Open(TestDocuments.ThreePages);
		using MemoryStream combined = new MemoryStream();

		// Act
		rasterizer.Combine([PrintContent.FromPdf(cover), PrintContent.FromPdf(body)], combined);

		// Assert
		Assert.Equal(0, rasterizer.Budget!.Held); // Not null: MaxOpenDocumentBytes is set above
	}

	[Fact]
	public void GivenABudgetTooSmallForBothWhenCombinedThenThrowsPrintExceptionAndNothingIsHeld()
	{
		// Arrange: room for one document, not two
		long oneDocument;

		using (FileStream measured = TestDocuments.Open(TestDocuments.MixedHundredPages))
		{
			oneDocument = measured.Length + 1;
		}

		PdfiumRasterizer rasterizer = new PdfiumRasterizer(new PdfiumOptions { MaxOpenDocumentBytes = oneDocument });
		using FileStream first = TestDocuments.Open(TestDocuments.MixedHundredPages);
		using FileStream second = TestDocuments.Open(TestDocuments.MixedHundredPages);
		using MemoryStream combined = new MemoryStream();

		// Act
		Action combine = () => rasterizer.Combine([PrintContent.FromPdf(first), PrintContent.FromPdf(second)], combined);

		// Assert
		Assert.Throws<PrintException>(combine);
		Assert.Equal(0, rasterizer.Budget!.Held); // Not null: MaxOpenDocumentBytes is set above
		Assert.Equal(0, combined.Length);
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public void GivenADocumentWithAHiddenLayerWhenCombinedThenItIsNamedAndNothingIsWritten(bool isCompressed)
	{
		// Arrange
		PdfiumRasterizer rasterizer = new PdfiumRasterizer();
		using FileStream cover = TestDocuments.Open(TestDocuments.MixedOnePage);
		using MemoryStream layers = new MemoryStream(LayeredPdf.Create("/OFF[5 0 R]", isCompressed));
		using MemoryStream combined = new MemoryStream();

		// Act
		Action combine = () => rasterizer.Combine([PrintContent.FromPdf(cover), PrintContent.FromPdf(layers)], combined);

		// Assert
		PrintException exception = Assert.Throws<PrintException>(combine);
		Assert.Contains("Document 2 can't be combined with the others: its page 1 has a hidden layer", exception.Message, StringComparison.Ordinal);
		Assert.Equal(0, combined.Length);
	}

	[Fact]
	public void GivenADocumentWhoseLayersAllShowWhenCombinedThenItsPagesAreIncluded()
	{
		// Arrange
		PdfiumRasterizer rasterizer = new PdfiumRasterizer();
		using FileStream cover = TestDocuments.Open(TestDocuments.MixedOnePage);
		using MemoryStream layers = new MemoryStream(LayeredPdf.Create("", isCompressed: false));
		using MemoryStream combined = new MemoryStream();

		// Act
		int pages = rasterizer.Combine([PrintContent.FromPdf(cover), PrintContent.FromPdf(layers)], combined);

		// Assert
		Assert.Equal(2, pages);
		Assert.Equal((255, 0, 0), PdfiumCombinerTests.ReadPixel(rasterizer, combined, 1, 225, 125));
	}

	[Fact]
	public void GivenAFilledInFormWhenCombinedThenItsFieldsAreStillFieldsAndShowWhatWasFilledIn()
	{
		// Arrange
		PdfiumRasterizer rasterizer = new PdfiumRasterizer();
		using FileStream cover = TestDocuments.Open(TestDocuments.MixedOnePage);
		using MemoryStream form = new MemoryStream(FormPdf.Create(hasLayer: true, isHidden: false));
		using MemoryStream combined = new MemoryStream();

		// Act
		rasterizer.Combine([PrintContent.FromPdf(cover), PrintContent.FromPdf(form)], combined);

		// Assert: a printer that takes PDFs draws them itself, so they have to be real fields
		(int Red, int Green, int Blue)[,] pixels = PdfiumCombinerTests.Render(rasterizer, combined, 1);
		Assert.Contains("/Widget", PdfFile.ReadText(combined.ToArray()), StringComparison.Ordinal);
		Assert.DoesNotContain("/Subtype(Stamp)", PdfFile.ReadText(combined.ToArray()), StringComparison.Ordinal);
		Assert.Equal((0, 0, 255), pixels[FormPdf.Field.X, FormPdf.Field.Y]);
		Assert.InRange(FormPdf.CountText((x, y) => pixels[x, y]), 500, 5000);
	}

	[Fact]
	public void GivenAFieldOnALayerThatShowsWhenCombinedThenItIsNotMarkedAsHidden()
	{
		// Arrange
		PdfiumRasterizer rasterizer = new PdfiumRasterizer();
		using MemoryStream form = new MemoryStream(FormPdf.Create(hasLayer: true, isHidden: false));
		using MemoryStream combined = new MemoryStream();

		// Act
		rasterizer.Combine([PrintContent.FromPdf(form)], combined);

		// Assert: 4 is for printing, and 6 would be hidden too
		string field = Assert.Single(PdfFile.ReadText(combined.ToArray()).Split("endobj"), written => written.Contains("/T(F)", StringComparison.Ordinal));
		Assert.Matches("/F 4[^0-9]", field);
	}

	[Fact]
	public void GivenAFieldOnALayerThatMayBeHiddenWhenCombinedThenItsDocumentIsNamedAndNothingIsWritten()
	{
		// Arrange
		PdfiumRasterizer rasterizer = new PdfiumRasterizer();
		using FileStream cover = TestDocuments.Open(TestDocuments.MixedOnePage);
		using MemoryStream form = new MemoryStream(FormPdf.Create(hasLayer: true));
		using MemoryStream combined = new MemoryStream();

		// Act
		Action combine = () => rasterizer.Combine([PrintContent.FromPdf(cover), PrintContent.FromPdf(form)], combined);

		// Assert
		PrintException exception = Assert.Throws<PrintException>(combine);
		Assert.Contains("Document 2 can't be combined with the others: its page 1 has a form field on a layer", exception.Message, StringComparison.Ordinal);
		Assert.Equal(0, combined.Length);
	}

	[Theory]
	[InlineData("/OFF[]", true)]
	[InlineData("", true)]
	[InlineData("/OFF[]/BaseState/OFF", false)]
	[InlineData("/OFF[4 0 R]", false)]
	public void GivenLayersWhenCombinedThenPagesAreComparedOnlyIfOneMayBeHidden(string state, bool isCombined)
	{
		// Arrange: a comparison would take longer than this allows
		PdfiumRasterizer rasterizer = new PdfiumRasterizer(new PdfiumOptions { RenderTimeout = TimeSpan.FromTicks(1) });
		using MemoryStream layers = new MemoryStream(LayeredPdf.Create(state, isCompressed: false));
		using MemoryStream combined = new MemoryStream();

		// Act
		Exception? refused = Record.Exception(() => rasterizer.Combine([PrintContent.FromPdf(layers)], combined));

		// Assert
		Assert.Equal(isCombined, refused is null);
		Assert.True(refused is null or PrintException);
	}

	/// <summary>
	/// Reads the colour of a point on a page of 400 by 300 points.
	/// </summary>
	/// <param name="rasterizer">The rasterizer.</param>
	/// <param name="content">The PDF.</param>
	/// <param name="pageIndex">The page.</param>
	/// <param name="x">How far across.</param>
	/// <param name="y">How far down.</param>
	/// <returns>Its red, green and blue.</returns>
	private static (int Red, int Green, int Blue) ReadPixel(PdfiumRasterizer rasterizer, MemoryStream content, int pageIndex, int x, int y)
	{
		return PdfiumCombinerTests.Render(rasterizer, content, pageIndex)[x, y];
	}

	/// <summary>
	/// Renders a page of 400 by 300 points, a pixel to a point.
	/// </summary>
	/// <param name="rasterizer">The rasterizer.</param>
	/// <param name="content">The PDF.</param>
	/// <param name="pageIndex">The page.</param>
	/// <returns>Each pixel's red, green and blue, by how far across and down it is.</returns>
	private static (int Red, int Green, int Blue)[,] Render(PdfiumRasterizer rasterizer, MemoryStream content, int pageIndex)
	{
		content.Position = 0;
		using IRasterDocument document = rasterizer.Open(content);
		RasterBand band = RasterBand.Create(400, 300, 0, 300, RasterPixelFormat.Bgra32);
		byte[] bytes = new byte[band.ByteCount];
		document.RenderBand(pageIndex, band, bytes);
		(int Red, int Green, int Blue)[,] pixels = new (int Red, int Green, int Blue)[400, 300];

		for (int index = 0; index < 400 * 300; index++)
		{
			pixels[index % 400, index / 400] = (bytes[(index * 4) + 2], bytes[(index * 4) + 1], bytes[index * 4]);
		}

		return pixels;
	}

	/// <summary>
	/// Reads the size of each page of a test document.
	/// </summary>
	/// <param name="rasterizer">The rasterizer.</param>
	/// <param name="fileName">The test document's file name.</param>
	/// <returns>The sizes.</returns>
	private static List<PageSize> ReadSizes(PdfiumRasterizer rasterizer, string fileName)
	{
		using FileStream content = TestDocuments.Open(fileName);

		return PdfiumCombinerTests.ReadSizes(rasterizer, content);
	}

	/// <summary>
	/// Reads the size of each page of a PDF, from its start.
	/// </summary>
	/// <param name="rasterizer">The rasterizer.</param>
	/// <param name="content">The PDF.</param>
	/// <returns>The sizes.</returns>
	private static List<PageSize> ReadSizes(PdfiumRasterizer rasterizer, Stream content)
	{
		content.Position = 0;
		using IRasterDocument document = rasterizer.Open(content);

		return Enumerable.Range(0, document.PageCount).Select(document.GetPageSize).ToList();
	}

	/// <summary>
	/// Renders a page at a low resolution and tells whether every pixel is white.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="pageIndex">The page.</param>
	/// <returns>True if it is blank.</returns>
	private static bool IsBlank(IRasterDocument document, int pageIndex)
	{
		PageSize size = document.GetPageSize(pageIndex);
		int width = (int)Math.Ceiling(size.WidthPoints / 4);
		int height = (int)Math.Ceiling(size.HeightPoints / 4);
		RasterBand band = RasterBand.Create(width, height, 0, height, RasterPixelFormat.Gray8);
		byte[] pixels = new byte[band.ByteCount];

		document.RenderBand(pageIndex, band, pixels);

		return pixels.All(pixel => pixel == 255);
	}

	/// <summary>
	/// A stream that fails every write, as a full disk would.
	/// </summary>
	private sealed class FailingWriteStream : MemoryStream
	{
		/// <summary>The failure's message.</summary>
		internal const string Message = "The disk is full.";

		/// <inheritdoc/>
		public override void Write(byte[] buffer, int offset, int count)
		{
			throw new IOException(FailingWriteStream.Message);
		}

		/// <inheritdoc/>
		public override void Write(ReadOnlySpan<byte> buffer)
		{
			throw new IOException(FailingWriteStream.Message);
		}
	}
}
