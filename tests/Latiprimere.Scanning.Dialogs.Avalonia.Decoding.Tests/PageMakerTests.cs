using Latiprimere.FakeEsclScanner;
using Latiprimere.Scanning.Dialogs.Avalonia.Decoding.Tests.Fixtures;
using Latiprimere.Scanning.Dialogs.Avalonia.Views;
using Latiprimere.Scanning.Tests.Fixtures;
using Xunit;

namespace Latiprimere.Scanning.Dialogs.Avalonia.Decoding.Tests;

/// <summary>
/// <see cref="PageMaker"/>: a page made again as it was adjusted, with Avalonia's real JPEG decoder and encoder.
/// </summary>
public sealed class PageMakerTests
{
	/// <summary>The resolution most of the test pages are said to have.</summary>
	private const int Dpi = 100;

	[Theory]
	[InlineData(1, "rgb/wk-")]
	[InlineData(2, "bgr/-kw")]
	[InlineData(3, "-kw/bgr")]
	[InlineData(4, "wk-/rgb")]
	[InlineData(5, "rw/gk/b-")]
	[InlineData(6, "wr/kg/-b")]
	[InlineData(7, "-b/kg/wr")]
	[InlineData(8, "b-/gk/rw")]
	public async Task GivenAPageStoredAnotherWayWhenMadeThenItIsStoredUpright(int orientation, string expected)
	{
		// Arrange
		byte[] scanned = TestJpeg.Create("rgb/wk-", orientation);

		// Act
		byte[] made = await MakeAsync(scanned, Dpi, new PageAdjustments { Contrast = 1 });

		// Assert
		PageImage image = JpegReader.Read(made);
		Assert.Equal((expected, 1), (TestJpeg.Read(made), image.Orientation));
	}

	[Theory]
	[InlineData(1, "g/b/r")]
	[InlineData(6, "rbg")]
	public async Task GivenACropWhenMadeThenWhatIsCutOffIsInNeitherTheJpegNorThePdf(int orientation, string expected)
	{
		// Arrange — what is black is on the left as stored, so at the top once 6 has turned it a quarter clockwise
		byte[] scanned = TestJpeg.Create("kg/kb/kr", orientation);
		PageCrop crop = orientation == 1 ? new PageCrop(ToMillimetres(TestJpeg.Block), 0, 0, 0) : new PageCrop(0, ToMillimetres(TestJpeg.Block), 0, 0);

		// Act
		byte[] made = await MakeAsync(scanned, Dpi, new PageAdjustments { Crop = crop });
		using ScannedPages pages = new ScannedPages([new ScannedPage(made, Dpi)]);
		using MemoryStream pdf = new MemoryStream();
		await pages.SaveAsPdfAsync(pdf, TestContext.Current.CancellationToken);

		// Assert — the original has it, and more than an image
		Assert.Equal(expected, TestJpeg.Read(made));
		(int width, int height, int[] pixels) = TestJpeg.Decode(made);
		Assert.Contains(TestJpeg.Decode(scanned).Pixels, IsBlack);
		Assert.DoesNotContain(pixels, IsBlack);
		Assert.True(scanned.AsSpan().IndexOf(TestJpeg.Secret) > 0);
		Assert.Equal(-1, made.AsSpan().IndexOf(TestJpeg.Secret));
		Assert.Equal(-1, made.AsSpan().IndexOf("Exif"u8));
		Assert.Equal(-1, pdf.ToArray().AsSpan().IndexOf(TestJpeg.Secret));
		(int, int) expectedSize = ((int)Math.Round(width * 72.0 / Dpi), (int)Math.Round(height * 72.0 / Dpi));
		Assert.Equal([expectedSize], ScannedPdf.GetPageSizes(pdf.ToArray()));
	}

	[Fact]
	public async Task GivenEveryAdjustmentWhenMadeThenAllAreInOneJpeg()
	{
		// Arrange
		byte[] scanned = TestJpeg.Create("----/-gg-/-gg-/----");
		PageAdjustments adjustments = new PageAdjustments { Angle = 10, Crop = new PageCrop(ToMillimetres(5), ToMillimetres(6), ToMillimetres(7), ToMillimetres(8)), Brightness = 60, Contrast = 60 };

		// Act
		byte[] made = await MakeAsync(scanned, Dpi, adjustments);

		// Assert — the grey went white, and green stayed in the middle
		(int width, int height, int[] pixels) = TestJpeg.Decode(made);
		Assert.Equal((116, 114), (width, height));
		Assert.Equal(unchecked((int)0xFFFFFFFF), pixels[(8 * width) + 8]);
		int middle = pixels[(height / 2 * width) + (width / 2)];
		Assert.True((middle & 0xFF00) > 0xF000 && (middle & 0xFF) < 0xC0, $"{middle:X}");
	}

	[Theory]
	[InlineData(null, 6, 100, 200)]
	[InlineData(null, 1, 200, 100)]
	[InlineData(150, 6, 150, 150)]
	public async Task GivenAPageWhenMadeThenItsNewFileSaysItsSizeOnPaperAndThePdfHasIt(int? resolution, int orientation, double dpiX, double dpiY)
	{
		// Arrange — the file says 200 dpi across and 100 down, as stored
		byte[] scanned = TestJpeg.Create("rgb/wk-", orientation, (200, 100));
		using ScannedPages before = new ScannedPages([new ScannedPage(scanned, resolution)]);

		// Act
		byte[] made = await MakeAsync(scanned, resolution, new PageAdjustments { Brightness = 1 });

		// Assert
		PageImage image = JpegReader.Read(made);
		using ScannedPages after = new ScannedPages([new ScannedPage(made, resolution)]);
		using MemoryStream pdfBefore = new MemoryStream();
		using MemoryStream pdfAfter = new MemoryStream();
		await before.SaveAsPdfAsync(pdfBefore, TestContext.Current.CancellationToken);
		await after.SaveAsPdfAsync(pdfAfter, TestContext.Current.CancellationToken);
		Assert.Equal((dpiX, dpiY), (image.DpiX, image.DpiY));
		Assert.Equal(ScannedPdf.GetPageSizes(pdfBefore.ToArray()), ScannedPdf.GetPageSizes(pdfAfter.ToArray()));
	}

	[Fact]
	public async Task GivenAGreyPageWhenMadeThenItStaysGrey()
	{
		// Arrange
		byte[] scanned = FakePages.CreateJpeg(4, 64, 48, 300, 300, false);

		// Act
		byte[] made = await MakeAsync(scanned, 300, new PageAdjustments { Angle = 1, Crop = new PageCrop(1, 1, 1, 1) });

		// Assert
		int shade = FakePages.GetShade(4);
		Assert.All(TestJpeg.Decode(made).Pixels, pixel => Assert.All(new[] { 0, 8, 16 }, bits => Assert.InRange((pixel >> bits) & 255, shade - 3, shade + 3)));
	}

	[Theory]
	[InlineData(7073, 7070, true)]
	[InlineData(65500, 65500, false)]
	public async Task GivenAPageWithTooManyPixelsWhenMadeThenItIsRefusedBeforeItIsDecoded(int width, int height, bool isPrintable)
	{
		// Arrange — only a header, which decoding would find damaged
		byte[] scanned = FakePages.CreateJpeg(1, 8, 8, 300, 300, true);
		int frame = scanned.AsSpan().IndexOf([(byte)0xFF, (byte)0xC0]);
		(scanned[frame + 5], scanned[frame + 6], scanned[frame + 7], scanned[frame + 8]) = ((byte)(height >> 8), (byte)height, (byte)(width >> 8), (byte)width);

		// Act
		Exception? failure = await Record.ExceptionAsync(() => MakeAsync(scanned, 300, new PageAdjustments { Angle = 1 }));

		// Assert
		ScanException refused = Assert.IsType<ScanException>(failure);
		Assert.Equal(("The page can't be adjusted.", isPrintable), (refused.Message, refused.InnerException is null));
		Assert.True(refused.InnerException is null or PrintException);
	}

	[Theory]
	[InlineData(0)]
	[InlineData(3)]
	[InlineData(200)]
	public async Task GivenADamagedPageWhenMadeThenItFailsAsAScanDoes(int length)
	{
		// Arrange — no more than the start of a file
		byte[] scanned = TestJpeg.Create("rg/bw")[..length];

		// Act
		Exception? failure = await Record.ExceptionAsync(() => MakeAsync(scanned, 300, new PageAdjustments { Angle = 1 }));

		// Assert
		Assert.IsType<ScanException>(failure);
	}

	[Fact]
	public async Task GivenACropOfAllOfItWhenMadeThenItIsRefused()
	{
		// Arrange
		byte[] scanned = TestJpeg.Create("rg/bw");

		// Act
		Exception? failure = await Record.ExceptionAsync(() => MakeAsync(scanned, 300, new PageAdjustments { Crop = new PageCrop(3, 0, 3, 0) }));

		// Assert
		Assert.IsType<ScanException>(failure);
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public async Task GivenALargePageWhenItIsStoppedThenItEndsSoWithoutAJpeg(bool isBeforeItStarts)
	{
		// Arrange
		byte[] scanned = FakePages.CreateJpeg(1, 4960, 7016, 600, 600, true);
		using CancellationTokenSource stop = new CancellationTokenSource();

		if (isBeforeItStarts)
		{
			await stop.CancelAsync();
		}

		// Act
		Task<byte[]> making = new PageMaker().MakeAsync(scanned, 600, new PageAdjustments { Angle = 1 }, stop.Token);

		// Decoding this many takes far longer than seeing that it has begun
		while (!isBeforeItStarts && making.Status < TaskStatus.Running)
		{
			await Task.Yield();
		}

		await stop.CancelAsync();
		Exception? failure = await Record.ExceptionAsync(() => making);

		// Assert
		Assert.IsAssignableFrom<OperationCanceledException>(failure);
	}

	/// <summary>Whether a pixel is nearly black.</summary>
	private static bool IsBlack(int pixel)
	{
		return (pixel & 0xFFFFFF) == (pixel & 0x202020);
	}

	/// <summary>Makes a page again.</summary>
	private static Task<byte[]> MakeAsync(byte[] scanned, int? resolution, PageAdjustments adjustments)
	{
		return new PageMaker().MakeAsync(scanned, resolution, adjustments, TestContext.Current.CancellationToken);
	}

	/// <summary>Gives how long some pixels are at <see cref="Dpi"/>.</summary>
	private static double ToMillimetres(int pixels)
	{
		return pixels * 25.4 / Dpi;
	}
}
