using Latiprimere.Rendering;
using Latiprimere.Windows.Gdi;
using Latiprimere.Windows.Tests.Fakes;
using Xunit;

namespace Latiprimere.Windows.Tests.Gdi;

/// <summary>
/// Whether a page has colour, for a job in <see cref="ColorMode.Auto"/> (ADR 0067).
/// </summary>
public sealed class PageColorCheckTests
{
	[Fact]
	public void GivenPagesWithAColouredMarkAGreyOneAndNoneWhenCheckedThenOnlyTheColouredOneHasColour()
	{
		// Arrange — a mark two pixels square, at 50 dpi and up, is still seen; greys a little apart are still grey
		using FakeRasterDocument document = new FakeRasterDocument(3)
		{
			RedPages = new HashSet<int> { 1 },
			GreyPages = new HashSet<int> { 2 }
		};

		// Act
		bool[] hasColor = [.. Enumerable.Range(0, 3).Select(page => PageColorCheck.HasColor(document, page))];

		// Assert
		Assert.Equal([false, true, false], hasColor);
	}

	[Fact]
	public void GivenAPageAsLargeAsAPdfAllowsWhenCheckedThenItIsRenderedNoLargerThanTheCapAndTheMarkIsStillSeen()
	{
		// Arrange — 200 inches square would be 10,000 pixels each way at 50 dpi, 400 MB
		using FakeRasterDocument document = new FakeRasterDocument(1)
		{
			Size = new PageSize(14_400, 14_400),
			RedPages = new HashSet<int> { 0 }
		};

		// Act
		bool hasColor = PageColorCheck.HasColor(document, 0);

		// Assert
		RasterBand band = Assert.Single(document.Bands);
		Assert.Equal((PageColorCheck.MaxSide, PageColorCheck.MaxSide), (band.PageWidth, band.PageHeight));
		Assert.True(hasColor);
	}
}
