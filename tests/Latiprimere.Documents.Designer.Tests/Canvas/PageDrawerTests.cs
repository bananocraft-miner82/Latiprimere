using Latiprimere.Documents.Designer.Canvas;
using Latiprimere.Documents.Designer.Tests.Builders;
using Xunit;

namespace Latiprimere.Documents.Designer.Tests.Canvas;

/// <summary>
/// The canvas's pages drawn with PDFium (ADR 0081, D6), at the zoom, within a limit on the pixels.
/// </summary>
public sealed class PageDrawerTests
{
	[Fact]
	public void GivenALayoutWhenDrawnAtAPixelAPointThenEachPageIsItsSizeInPixelsWithInkOnIt()
	{
		// Arrange
		CanvasLayout layout = CanvasLayout.LayOut(SampleDocuments.Containers());

		// Act
		CanvasPage page = Assert.Single(PageDrawer.Draw(layout, 1, TestContext.Current.CancellationToken));

		// Assert
		Assert.Equal(595, page.PixelWidth);
		Assert.Equal(842, page.PixelHeight);
		Assert.Equal(595 * 842 * 4, page.Pixels!.Length);
		Assert.Equal(255, page.Pixels[0]);
		Assert.Contains(page.Pixels, value => value < 64);
	}

	[Fact]
	public void GivenAZoomTooLargeWhenDrawnThenThePixelsStayWithinTheLimit()
	{
		// Arrange
		CanvasLayout layout = CanvasLayout.LayOut(SampleDocuments.Containers());

		// Act
		CanvasPage page = Assert.Single(PageDrawer.Draw(layout, 40, TestContext.Current.CancellationToken));

		// Assert
		Assert.True((long)page.PixelWidth * page.PixelHeight <= PageDrawer.MaxPixels * 1.01);
		Assert.True(page.PixelWidth > 3000);
	}
}
