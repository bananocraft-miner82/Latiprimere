using Xunit;

namespace Latiprimere.Common.Tests.Choices;

public sealed class PrinterChoicesTests
{
	[Fact]
	public void GivenAPrinterThatListsPaperWhenListedThenItsOwnIsGivenOnce()
	{
		// Arrange
		PrinterCapabilities capabilities = new PrinterCapabilities { MediaSizes = [MediaSize.A5, MediaSize.A4, MediaSize.A5] };

		// Act
		IEnumerable<MediaSize> paper = PrinterChoices.ListPaper(capabilities);

		// Assert
		Assert.Equal([MediaSize.A5, MediaSize.A4], paper);
	}

	[Fact]
	public void GivenAPrinterThatSaysNothingWhenPaperIsListedThenTheCommonSizesAreGiven()
	{
		// Arrange
		PrinterCapabilities capabilities = new PrinterCapabilities();

		// Act
		IEnumerable<MediaSize> paper = PrinterChoices.ListPaper(capabilities);

		// Assert
		Assert.Contains(MediaSize.A4, paper);
		Assert.Contains(MediaSize.Letter, paper);
	}

	[Fact]
	public void GivenAPrinterWithOnlyARangeWhenPaperIsListedThenOnlyCommonSizesThatFitAreGiven()
	{
		// Arrange
		MediaSizeRange roll = new MediaSizeRange
		{
			MinWidthMillimeters = 20,
			MaxWidthMillimeters = 104,
			MinHeightMillimeters = 10,
			MaxHeightMillimeters = 990
		};

		// Act
		IEnumerable<MediaSize> paper = PrinterChoices.ListPaper(new PrinterCapabilities { CustomMediaSizes = [roll] });

		// Assert
		Assert.Contains(MediaSize.Photo4x6, paper);
		Assert.DoesNotContain(MediaSize.A4, paper);
	}

	[Theory]
	[InlineData(null, 1, new[] { 8 })]
	[InlineData(6, 1, new[] { 2, 4, 6, 8 })]
	[InlineData(6, 3, new[] { 2, 3, 4, 6, 8 })]
	[InlineData(6, 12, new[] { 2, 4, 6, 8 })]
	public void GivenPagesPerSheetWhenListedThenThePrintersAndThoseLatiprimerePlacesAreGiven(int? most, int asked, int[] expected)
	{
		// Arrange — a printer that places 1 and 8 itself, and the most Latiprimere places
		PrinterCapabilities capabilities = new PrinterCapabilities { PagesPerSheet = [8, 1], MaxPagesPerSheet = most };

		// Act
		IEnumerable<int> counts = PrinterChoices.ListPagesPerSheet(capabilities, asked);

		// Assert
		Assert.Equal(expected, counts);
	}
}
