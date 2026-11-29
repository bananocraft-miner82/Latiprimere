using Xunit;

namespace Latiprimere.Rendering.Pdfium.Tests;

public sealed class PdfiumOptionsTests
{
	[Fact]
	public void GivenNewOptionsWhenReadThenTheyHoldTheDefaults()
	{
		// Arrange
		PdfiumOptions options = new PdfiumOptions();

		// Act
		int maxDocumentBytes = options.MaxDocumentBytes;
		long? maxOpenDocumentBytes = options.MaxOpenDocumentBytes;
		TimeSpan renderTimeout = options.RenderTimeout;

		// Assert — 512 MiB a document, with no limit on documents open together
		Assert.Equal(512 * 1024 * 1024, maxDocumentBytes);
		Assert.Null(maxOpenDocumentBytes);
		Assert.Equal(TimeSpan.FromMinutes(2), renderTimeout);
	}

	[Theory]
	[InlineData(0L)]
	[InlineData(-1L)]
	public void GivenOpenDocumentLimitThatIsntPositiveWhenSetThenThrowsArgumentOutOfRangeException(long value)
	{
		// Arrange — value provided by InlineData above
		PdfiumOptions options = new PdfiumOptions();

		// Act
		Action set = () => options.MaxOpenDocumentBytes = value;

		// Assert
		Assert.Throws<ArgumentOutOfRangeException>(set);
	}

	[Fact]
	public void GivenOpenDocumentLimitSetThenClearedWhenReadThenThereIsNoLimit()
	{
		// Arrange
		PdfiumOptions options = new PdfiumOptions { MaxOpenDocumentBytes = 1024 };

		// Act
		options.MaxOpenDocumentBytes = null;

		// Assert
		Assert.Null(options.MaxOpenDocumentBytes);
	}

	[Theory]
	[InlineData(0)]
	[InlineData(-1)]
	public void GivenMaximumSizeThatIsntPositiveWhenSetThenThrowsArgumentOutOfRangeException(int value)
	{
		// Arrange — value provided by InlineData above
		PdfiumOptions options = new PdfiumOptions();

		// Act
		Action set = () => options.MaxDocumentBytes = value;

		// Assert
		Assert.Throws<ArgumentOutOfRangeException>(set);
	}

	[Theory]
	[InlineData(0)]
	[InlineData(-1000)]
	[InlineData(366L * 24 * 60 * 60 * 1000)]
	public void GivenRenderTimeoutOutOfRangeWhenSetThenThrowsArgumentOutOfRangeException(long milliseconds)
	{
		// Arrange — zero, negative, or longer than a year (provided by InlineData above)
		PdfiumOptions options = new PdfiumOptions();

		// Act
		Action set = () => options.RenderTimeout = TimeSpan.FromMilliseconds(milliseconds);

		// Assert
		Assert.Throws<ArgumentOutOfRangeException>(set);
	}

	[Fact]
	public void GivenInfiniteRenderTimeoutWhenSetThenItIsKept()
	{
		// Arrange
		PdfiumOptions options = new PdfiumOptions();

		// Act
		options.RenderTimeout = Timeout.InfiniteTimeSpan;

		// Assert
		Assert.Equal(Timeout.InfiniteTimeSpan, options.RenderTimeout);
	}
}
