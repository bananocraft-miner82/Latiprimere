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
