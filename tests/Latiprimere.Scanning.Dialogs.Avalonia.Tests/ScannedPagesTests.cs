using Latiprimere.Rendering;
using Latiprimere.Scanning.Dialogs.Avalonia.Tests.Fakes;
using Latiprimere.Scanning.Tests.Fixtures;
using Xunit;

namespace Latiprimere.Scanning.Dialogs.Avalonia.Tests;

/// <summary>
/// <see cref="ScannedPages"/> and <see cref="ScannedPage"/>, what the app gets.
/// </summary>
public sealed class ScannedPagesTests
{
	[Fact]
	public async Task GivenPagesWhenSavedAsPdfThenEachIsTurnedAndOfItsSize()
	{
		// Arrange — 80 by 101 and 102 pixels, at 40 and 80 dots per inch
		using ScannedPages pages = new ScannedPages
		([
			new ScannedPage(OfficeScanJob.MakePage(1), 40, RasterRotation.None),
			new ScannedPage(OfficeScanJob.MakePage(2), 80, RasterRotation.Clockwise90)
		]);

		using MemoryStream output = new MemoryStream();

		// Act
		await pages.SaveAsPdfAsync(output, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal([(144, 182), (92, 72)], ScannedPdf.GetPageSizes(output.ToArray()));
		Assert.True(output.CanWrite);
	}

	[Fact]
	public void GivenPagesWhenReadThenEachIsAsScanned()
	{
		// Arrange
		byte[] jpeg = OfficeScanJob.MakePage(1);
		using ScannedPages pages = new ScannedPages([new ScannedPage(jpeg, null, RasterRotation.Half)]);

		// Act
		ScannedPage page = Assert.Single(pages);
		using Stream stream = page.OpenRead();
		using MemoryStream copy = new MemoryStream();
		stream.CopyTo(copy);

		// Assert
		Assert.Equal((1, jpeg.Length, false), (pages.Count, page.Jpeg.Length, stream.CanWrite));
		Assert.Equal(jpeg, copy.ToArray());
		Assert.Same(page, pages[0]);
		Assert.Null(page.Resolution);
		Assert.Equal(RasterRotation.Half, page.Rotation);
		Assert.Throws<ArgumentOutOfRangeException>(() => pages[1]);
		Assert.Throws<ArgumentOutOfRangeException>(() => pages[-1]);
	}

	[Fact]
	public void GivenWhatNoPdfTakesWhenAPageIsMadeThenItIsRefused()
	{
		// Arrange
		byte[] jpeg = OfficeScanJob.MakePage(1);

		// Act and assert
		Assert.Throws<ArgumentNullException>("jpeg", () => new ScannedPage(null!));
		Assert.Throws<ArgumentOutOfRangeException>("resolution", () => new ScannedPage(jpeg, 0));
		Assert.Throws<ArgumentOutOfRangeException>("rotation", () => new ScannedPage(jpeg, 300, (RasterRotation)4));
		Assert.Throws<ArgumentOutOfRangeException>("rotation", () => new ScannedPage(jpeg, 300, (RasterRotation)(-1)));
		Assert.Throws<ArgumentNullException>("pages", () => new ScannedPages(null!));
	}

	[Fact]
	public async Task GivenDisposedPagesWhenUsedThenTheyAreGone()
	{
		// Arrange
		ScannedPages pages = new ScannedPages([new ScannedPage(OfficeScanJob.MakePage(1), 300, RasterRotation.None)]);
		ScannedPage page = pages[0];

		// Act
		pages.Dispose();
		pages.Dispose();

		// Assert
		Assert.Throws<ObjectDisposedException>(() => page.Jpeg);
		Assert.Throws<ObjectDisposedException>(page.OpenRead);
		await Assert.ThrowsAsync<ObjectDisposedException>(() => pages.SaveAsPdfAsync(new MemoryStream(), TestContext.Current.CancellationToken));
	}
}
