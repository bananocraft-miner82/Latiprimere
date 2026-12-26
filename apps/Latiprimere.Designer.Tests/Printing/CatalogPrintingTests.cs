using Latiprimere.Designer.Printing;
using Xunit;

namespace Latiprimere.Designer.Tests.Printing;

/// <summary>
/// The paper offered for a printer: what it lists, with the document's own where a range the printer takes has it.
/// </summary>
public sealed class CatalogPrintingTests
{
	[Theory]
	[InlineData(80, 59.08, true)]
	[InlineData(80, 5, false)]
	[InlineData(102, 59.08, false)]
	public void GivenAPrinterOfRollsWhenItsPaperIsOfferedThenTheDocumentsIsFirstIfItFits(double width, double height, bool isOffered)
	{
		// Arrange
		MediaSize designedOn = MediaSize.Custom(width, height);

		PrinterCapabilities capabilities = new PrinterCapabilities
		{
			MediaSizes = [MediaSize.A6],
			CustomMediaSizes = [new MediaSizeRange { MinWidthMillimeters = 80, MaxWidthMillimeters = 80, MinHeightMillimeters = 20, MaxHeightMillimeters = 2000, IsRoll = true }],
		};

		// Act
		IReadOnlyList<MediaSize> paper = CatalogPrinting.PaperOf(capabilities, designedOn);

		// Assert
		Assert.Equal(isOffered ? [designedOn, MediaSize.A6] : [MediaSize.A6], paper);
	}

	[Fact]
	public void GivenAPrinterThatListsTheDocumentsPaperWhenItIsOfferedThenItIsThereOnce()
	{
		// Arrange
		PrinterCapabilities capabilities = new PrinterCapabilities
		{
			MediaSizes = [MediaSize.A4, MediaSize.A6],
			CustomMediaSizes = [new MediaSizeRange { MinWidthMillimeters = 50, MaxWidthMillimeters = 300, MinHeightMillimeters = 50, MaxHeightMillimeters = 500 }],
		};

		// Act and Assert
		Assert.Equal(capabilities.MediaSizes, CatalogPrinting.PaperOf(capabilities, MediaSize.A6));
		Assert.Equal(CatalogPrinting.CommonSizes, CatalogPrinting.PaperOf(new PrinterCapabilities(), MediaSize.Custom(80, 100)));
	}
}
