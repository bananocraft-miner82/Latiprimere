using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Latiprimere.FakeEsclScanner;
using Latiprimere.Scanning.Dialogs.Avalonia.Decoding.Tests.Fixtures;
using Latiprimere.Scanning.Dialogs.Avalonia.Pages;
using Latiprimere.Scanning.Dialogs.Avalonia.Views;
using Xunit;

namespace Latiprimere.Scanning.Dialogs.Avalonia.Decoding.Tests;

/// <summary>
/// <see cref="PagePicture"/> as it is really drawn, compared with the page that is made: what the user sees is what they get.
/// </summary>
/// <param name="skia">Runs each test on the UI thread.</param>
public sealed class PagePictureTests(SkiaFixture skia)
{
	/// <summary>The resolution the test page is said to have.</summary>
	private const int Dpi = 100;

	[Theory]
	[InlineData(1, 0)]
	[InlineData(1, 1)]
	[InlineData(3, 0)]
	[InlineData(5, 0)]
	[InlineData(6, 0)]
	[InlineData(6, 3)]
	[InlineData(7, 2)]
	[InlineData(8, 1)]
	public async Task GivenACropWhenShownThenItIsWhatIsMadeOfThePage(int orientation, int turns)
	{
		await skia.RunAsync(async () =>
		{
			// Arrange — a block off the left and two off the bottom, as the user sees it
			byte[] scanned = TestJpeg.Create("rgbwr/wk-gb/gbrkw/k-wrg/brgwk", orientation);
			PageItem page = new PageItem(scanned, Dpi, 160, 160, orientation);

			for (int turn = 0; turn < turns; turn++)
			{
				page.Turn(isClockwise: true);
			}

			double block = TestJpeg.Block * 25.4 / Dpi;
			Assert.True(page.TryAdjust(new PageAdjustments { Crop = new PageCrop(block, 0, 0, 2 * block) }));
			byte[] made = await new PageMaker().MakeAsync(scanned, Dpi, page.Adjustments, TestContext.Current.CancellationToken);

			// Act — shown at its own size: 4 blocks by 3
			string shown = await DrawAsync(page, 4 * TestJpeg.Block, 3 * TestJpeg.Block);

			// Assert — the app turns what is made as it is told to
			Assert.Equal(Turn(TestJpeg.Read(made), turns), shown);
		});
	}

	[Theory]
	[InlineData(1, 0, 10, 0, 0)]
	[InlineData(1, 0, -10, 0, 0)]
	[InlineData(1, 1, 10, 0, 0)]
	[InlineData(6, 0, 10, 0, 0)]
	[InlineData(6, 3, -10, 60, 0)]
	[InlineData(5, 2, 7, 0, 100)]
	[InlineData(8, 1, 0, -100, 0)]
	[InlineData(3, 0, 0, 0, -100)]
	public async Task GivenAnAdjustedPageWhenShownThenItIsWhatIsMadeOfIt(int orientation, int turns, double angle, int brightness, int contrast)
	{
		await skia.RunAsync(async () =>
		{
			// Arrange — so long that at its ends another block comes into place, and cropped a block at the left as the user sees it
			byte[] scanned = TestJpeg.Create("rgbwrkgbwrkg/wk-gbrwk-gbr/gbrkwgbrkwgb/k-wrgbk-wrgb", orientation);
			PageItem page = new PageItem(scanned, Dpi, 384, 128, orientation);

			for (int turn = 0; turn < turns; turn++)
			{
				page.Turn(isClockwise: true);
			}

			double block = TestJpeg.Block * 25.4 / Dpi;
			PageAdjustments wanted = new PageAdjustments { Angle = angle, Crop = new PageCrop(block, 0, 0, 0), Brightness = brightness, Contrast = contrast };
			Assert.True(page.TryAdjust(wanted));
			byte[] made = await new PageMaker().MakeAsync(scanned, Dpi, page.Adjustments, TestContext.Current.CancellationToken);
			string expected = Turn(TestJpeg.Read(made), turns);
			string[] rows = expected.Split('/');

			// Act
			string shown = await DrawAsync(page, rows[0].Length * TestJpeg.Block, rows.Length * TestJpeg.Block);

			// Assert — and not as it is without
			Assert.Equal(expected, shown);
			page.TryAdjust(new PageAdjustments { Crop = wanted.Crop });
			Assert.NotEqual(expected, await DrawAsync(page, rows[0].Length * TestJpeg.Block, rows.Length * TestJpeg.Block));
		});
	}

	[Fact]
	public async Task GivenAPreviewWhenItChangesThenThePageIsShownThatWayUntilItIsGone()
	{
		await skia.RunAsync(async () =>
		{
			// Arrange — grey, and made white before
			PageItem page = new PageItem(TestJpeg.Create("---/---/---"), Dpi, 96, 96);
			page.TryAdjust(new PageAdjustments { Brightness = 100 });
			PagePicture picture = new PagePicture { Page = page };
			Window window = new Window { Content = picture, Width = 96, Height = 96, WindowDecorations = WindowDecorations.None };
			window.Show();

			// Act
			List<string> shown = [await ReadAsync(window, picture)];

			foreach (PageAdjustments? preview in new[] { PageAdjustments.None, new PageAdjustments { Brightness = -100 }, null })
			{
				// Several in a row, of which the last counts
				picture.Preview = new PageAdjustments { Brightness = 90, Angle = 5 };
				picture.Preview = new PageAdjustments { Brightness = 1 };
				picture.Preview = preview;
				shown.Add(await ReadAsync(window, picture));
			}

			// Assert
			Assert.Equal(["www/www/www", "---/---/---", "kkk/kkk/kkk", "www/www/www"], shown);
			window.Close();
		});
	}

	[Theory]
	[InlineData(-35, 50, 0, 4)]
	[InlineData(-35, 50, 5, 7)] // Straightened after its shades are changed, not before
	[InlineData(40, 30, 0, 4)]
	public async Task GivenFaintThinLinesWhenTheirShadeIsChangedThenTheyAreAsDarkOnTheScreenAsOnThePage(int brightness, int contrast, double angle, int tolerance)
	{
		await skia.RunAsync(async () =>
		{
			// Arrange — a grey line of a pixel in every four, as thin print is, shown at a quarter of its size
			PageItem page = new PageItem(TestJpeg.CreateLines(1024, 4, 0xB0), Dpi, 1024, 1024);
			page.TryAdjust(new PageAdjustments { Brightness = brightness, Contrast = contrast, Angle = angle });
			byte[] made = await new PageMaker().MakeAsync(page.Jpeg, Dpi, page.Adjustments, TestContext.Current.CancellationToken);
			PagePicture picture = new PagePicture { Page = page };
			Window window = new Window { Content = picture, Width = 256, Height = 256, WindowDecorations = WindowDecorations.None };
			window.Show();

			// Act
			await ReadAsync(window, picture);
			using Bitmap shown = window.CaptureRenderedFrame() ?? throw new InvalidOperationException("Nothing was drawn.");
			using MemoryStream file = new MemoryStream(made);
			using Bitmap whole = new Bitmap(file);

			// Assert
			Assert.InRange(TestJpeg.FindShade(shown) - TestJpeg.FindShade(whole), -tolerance, tolerance);
			window.Close();
		});
	}

	[Fact]
	public async Task GivenThePageAtItsFinestWhenItsShadesAreTriedThenItIsDecodedOnceAndLetGoOfAfterwards()
	{
		await skia.RunAsync(async () =>
		{
			// Arrange
			PageItem page = new PageItem(TestJpeg.CreateLines(1024, 4, 0xB0), Dpi, 1024, 1024);
			PagePicture picture = new PagePicture { Page = page };
			Func<Stream, int, Bitmap> decoder = picture.Decoder;
			ConcurrentQueue<int> widths = new ConcurrentQueue<int>();

			picture.Decoder = (jpeg, width) =>
			{
				widths.Enqueue(width);

				return decoder(jpeg, width);
			};

			Window window = new Window { Content = picture, Width = 256, Height = 256, WindowDecorations = WindowDecorations.None };
			window.Show();
			await ReadAsync(window, picture);

			// Act — straightening doesn't need it
			foreach (PageAdjustments? preview in new[] { new PageAdjustments { Angle = 1 }, null, tone(10), tone(20), tone(30), null, tone(10) })
			{
				picture.Preview = preview;
				await ReadAsync(window, picture);
			}

			// Assert
			Assert.Equal([256, 1024, 1024], widths);
			window.Close();

			PageAdjustments tone(int contrast)
			{
				return new PageAdjustments { Contrast = contrast };
			}
		});
	}

	[Fact]
	public async Task GivenALargePageWhenItsShadesAreChangedThenItIsNotDecodedAtFullSize()
	{
		await skia.RunAsync(async () =>
		{
			// Arrange — A4 at 600 dpi, by what its header is said to be
			PageItem page = new PageItem(TestJpeg.CreateLines(64, 4, 0xB0), 600, 4960, 7016);
			page.TryAdjust(new PageAdjustments { Contrast = 10 });
			PagePicture picture = new PagePicture { Page = page };
			Func<Stream, int, Bitmap> decoder = picture.Decoder;
			ConcurrentQueue<int> widths = new ConcurrentQueue<int>();

			picture.Decoder = (jpeg, width) =>
			{
				widths.Enqueue(width);

				return decoder(jpeg, width);
			};

			// Act
			Window window = new Window { Content = picture, Width = 256, Height = 256, WindowDecorations = WindowDecorations.None };
			window.Show();
			await ReadAsync(window, picture);

			// Assert — about 9 million pixels
			Assert.Equal([256, 2522], widths);
			window.Close();
		});
	}

	[Fact]
	public async Task GivenSeveralPagesInSightWhenAllAreBrightenedThenOneAtATimeIsThereAtItsFinest()
	{
		await skia.RunAsync(async () =>
		{
			// Arrange — four, as in the list, of which one goes out of sight before its turn
			byte[] scanned = TestJpeg.CreateLines(1024, 4, 0xB0);
			PageItem[] pages = [.. Enumerable.Range(1, 4).Select(_ => new PageItem(scanned, Dpi, 1024, 1024))];
			PagePicture[] pictures = [.. pages.Select(page => new PagePicture { Page = page, Width = 128, Height = 128 })];
			StackPanel list = new StackPanel();
			list.Children.AddRange(pictures);
			int now = 0;
			int most = 0;
			int all = 0;

			foreach (PagePicture picture in pictures)
			{
				Func<Stream, int, Bitmap> decoder = picture.Decoder;

				picture.Decoder = (jpeg, width) =>
				{
					if (width < 1024)
					{
						return decoder(jpeg, width);
					}

					// Long enough for the others to begin too, if they could
					most = Math.Max(most, Interlocked.Increment(ref now));
					Interlocked.Increment(ref all);
					Thread.Sleep(50);
					Bitmap made = decoder(jpeg, width);
					Interlocked.Decrement(ref now);

					return made;
				};
			}

			Window window = new Window { Content = list, Width = 128, Height = 512, WindowDecorations = WindowDecorations.None };
			window.Show();
			await WaitAsync(pictures);

			// Act
			foreach (PageItem page in pages)
			{
				page.TryAdjust(new PageAdjustments { Contrast = 30 });
			}

			list.Children.Remove(pictures[3]);
			await WaitAsync(pictures[..3]);

			// Assert
			Assert.Equal((1, 3), (most, all));
			window.Close();
		});
	}

	[Fact]
	public async Task GivenAPageAtItsFinestWhenThereIsNoMemoryForItThenItsShadesAreChangedAllTheSame()
	{
		await skia.RunAsync(async () =>
		{
			// Arrange — grey, made white; at its finest it can't be read
			PageItem page = new PageItem(TestJpeg.Create(string.Join('/', Enumerable.Repeat("--------", 8))), Dpi, 256, 256);
			page.TryAdjust(new PageAdjustments { Brightness = 100 });
			PagePicture picture = new PagePicture { Page = page };
			Func<Stream, int, Bitmap> decoder = picture.Decoder;

			picture.Decoder = (jpeg, width) =>
			{
				Bitmap made = decoder(jpeg, width);

				if (width == 256)
				{
					made.Dispose();
				}

				return made;
			};

			Window window = new Window { Content = picture, Width = 96, Height = 96, WindowDecorations = WindowDecorations.None };

			// Act
			window.Show();
			await WaitAsync(picture);

			// Assert
			using WriteableBitmap shown = window.CaptureRenderedFrame() ?? throw new InvalidOperationException("Nothing was drawn.");
			Assert.True(TestJpeg.FindShade(shown) > 240);
			window.Close();
		});
	}

	[Theory]
	[InlineData(Dpi, 255)]
	[InlineData(-1, 128)]
	public async Task GivenAnAdjustedPageWhenItIsChosenThenItIsOnlyShownAsScannedIfItCannotBeAdjusted(double dpi, int expected)
	{
		await skia.RunAsync(async () =>
		{
			// Arrange — both are grey, and the second was made white, which fails at an impossible resolution
			byte[] grey = TestJpeg.Create(string.Join('/', Enumerable.Repeat("--------", 8)));
			PageItem second = new PageItem(grey, Dpi, 256, 256) { Dpi = (dpi, dpi) };
			second.TryAdjust(new PageAdjustments { Brightness = 100 });
			PagePicture picture = new PagePicture { Page = new PageItem(grey, Dpi, 256, 256) };
			Window window = new Window { Content = picture, Width = 96, Height = 96, Background = Brushes.White, WindowDecorations = WindowDecorations.None };
			window.Show();
			await WaitAsync(picture);
			double first = readShade();
			List<double> meanwhile = new List<double>();
			Func<Stream, int, Bitmap> decoder = picture.Decoder;
			using ManualResetEventSlim held = new ManualResetEventSlim();
			using ManualResetEventSlim release = new ManualResetEventSlim();

			// It is decoded at its full width to be adjusted, once there is a picture of it as scanned
			picture.Decoder = (jpeg, width) =>
			{
				if (width == second.PixelWidth)
				{
					held.Set();
					release.Wait();
				}

				return decoder(jpeg, width);
			};

			// Act — what is on the screen from then until it is as it should be, and at least once before it is adjusted
			picture.Page = second;

			while (!picture.IsSettled)
			{
				bool isHeld = held.IsSet;
				double shade = readShade();

				// Reading it lets waiting work finish, so it may be as it should be by now
				if (!picture.IsSettled)
				{
					meanwhile.Add(shade);
				}

				if (isHeld)
				{
					release.Set();
				}

				await Task.Yield();
			}

			// Assert — the window is white where no page is drawn
			Assert.InRange(first, 125, 131);
			Assert.NotEmpty(meanwhile);
			Assert.All(meanwhile, shade => Assert.InRange(shade, 250, 255));
			Assert.InRange(readShade(), expected - 3, expected + 3);
			window.Close();

			double readShade()
			{
				using WriteableBitmap shown = window.CaptureRenderedFrame() ?? throw new InvalidOperationException("Nothing was drawn.");

				return TestJpeg.FindShade(shown);
			}
		});
	}

	[Fact]
	public async Task GivenAGreyPageWhenAdjustedThenItIsShownSo()
	{
		await skia.RunAsync(async () =>
		{
			// Arrange
			byte[] grey = FakePages.CreateJpeg(1, 96, 96, Dpi, Dpi, true);
			PageItem page = new PageItem(grey, Dpi, 96, 96);
			page.TryAdjust(new PageAdjustments { Contrast = -100 });

			// Act
			string shown = await DrawAsync(page, 96, 96);

			// Assert
			Assert.Equal("---/---/---", shown);
		});
	}

	[Fact]
	public async Task GivenACropWhenTheWholePageIsShownThenItIsAllThere()
	{
		await skia.RunAsync(async () =>
		{
			// Arrange
			PageItem page = new PageItem(TestJpeg.Create("rgb/wk-/bgr"), Dpi, 96, 96);
			Assert.True(page.TryAdjust(new PageAdjustments { Crop = new PageCrop(9, 9, 0, 0) }));

			// Act
			string shown = await DrawAsync(page, 96, 96, isWhole: true);

			// Assert
			Assert.Equal("rgb/wk-/bgr", shown);
		});
	}

	[Fact]
	public async Task GivenACropWhenThereIsRoomAroundItThenWhatIsCutOffIsShownOnlyWhileThePageIsWhole()
	{
		await skia.RunAsync(async () =>
		{
			// Arrange — a block off the left and the right
			PageItem page = new PageItem(TestJpeg.Create("kkkk/kkkk/kkkk"), Dpi, 128, 96);
			double block = TestJpeg.Block * 25.4 / Dpi;
			Assert.True(page.TryAdjust(new PageAdjustments { Crop = new PageCrop(block, 0, block, 0) }));
			PagePicture picture = new PagePicture { Page = page };
			Window window = new Window { Content = picture, Width = 128, Height = 96, Background = Brushes.White, WindowDecorations = WindowDecorations.None };
			window.Show();

			// Act
			string cropped = await ReadAsync(window, picture);
			picture.IsWhole = true;
			string whole = await ReadAsync(window, picture);
			picture.IsWhole = false;
			string after = await ReadAsync(window, picture);
			page.TryAdjust(PageAdjustments.None);
			string uncropped = await ReadAsync(window, picture);

			// Assert
			Assert.Equal("wkkw/wkkw/wkkw", cropped);
			Assert.Equal("kkkk/kkkk/kkkk", whole);
			Assert.Equal(cropped, after);
			Assert.Equal(whole, uncropped);
			window.Close();
		});
	}

	[Fact]
	public async Task GivenTheFrameWhenDrawnThenWhatIsCutOffIsDarkerAndTheRestIsNot()
	{
		await skia.RunAsync(async () =>
		{
			// Arrange — all white, with a third off the left and the bottom
			PageItem page = new PageItem(TestJpeg.Create("www/www/www"), Dpi, 96, 96);
			double block = TestJpeg.Block * 25.4 / Dpi;
			PageAdjuster adjuster = new PageAdjuster(page, false);
			adjuster.SetCrop(new PageCrop(block, 0, 0, block));

			// Act
			string shown = await DrawAsync(page, 96, 96, isWhole: true, adjuster);

			// Assert
			Assert.Equal("-ww/-ww/---", shown);
		});
	}

	[Fact]
	public async Task GivenTheFrameWhenItHasLinesThenTheyAreOverThePage()
	{
		await skia.RunAsync(() =>
		{
			// Arrange
			PageItem page = new PageItem(TestJpeg.Create("www/www/www"), Dpi, 96, 96);
			PagePicture picture = new PagePicture { Page = page, IsWhole = true };
			CropFrame frame = new CropFrame { Adjuster = new PageAdjuster(page, false), Picture = picture };
			Panel panel = new Panel { Children = { picture, frame } };
			Window window = new Window { Content = panel, Width = 96, Height = 96, Background = Brushes.White, WindowDecorations = WindowDecorations.None };
			window.Show();

			// Act
			int without = countDark();
			frame.HasLines = true;
			int with = countDark();

			// Assert — seven each way
			Assert.True(with > without + (10 * 96), $"{without} dark pixels without lines, {with} with.");
			window.Close();

			return Task.CompletedTask;

			int countDark()
			{
				using WriteableBitmap shown = window.CaptureRenderedFrame() ?? throw new InvalidOperationException("Nothing was drawn.");
				using ILockedFramebuffer buffer = shown.Lock();
				byte[] pixels = new byte[buffer.RowBytes * buffer.Size.Height];
				Marshal.Copy(buffer.Address, pixels, 0, pixels.Length);

				return Enumerable.Range(0, pixels.Length / 4).Count(pixel => pixels[pixel * 4] < 200);
			}
		});
	}

	/// <summary>Draws a page in a window, and reads its blocks.</summary>
	private static async Task<string> DrawAsync(PageItem page, int width, int height, bool isWhole = false, PageAdjuster? adjuster = null)
	{
		PagePicture picture = new PagePicture { Page = page, IsWhole = isWhole };
		Panel panel = new Panel { Width = width, Height = height, Children = { picture, new CropFrame { Adjuster = adjuster, Picture = picture } } };
		Window window = new Window { Content = panel, Width = width, Height = height, Background = Brushes.Magenta, WindowDecorations = WindowDecorations.None };
		window.Show();
		string blocks = await ReadAsync(window, picture);
		window.Close();

		return blocks;
	}

	/// <summary>Reads the blocks a window shows, once the page is there.</summary>
	private static async Task<string> ReadAsync(Window window, PagePicture picture)
	{
		while (!picture.IsSettled)
		{
			await Task.Delay(5, TestContext.Current.CancellationToken);
		}

		using Bitmap frame = window.CaptureRenderedFrame() ?? throw new InvalidOperationException("Nothing was drawn.");
		using MemoryStream file = new MemoryStream();
		frame.Save(file, new JpegBitmapEncoderOptions { Quality = 95 });

		return TestJpeg.Read(file.ToArray());
	}

	/// <summary>Waits until every picture is there as it should be.</summary>
	private static async Task WaitAsync(params PagePicture[] pictures)
	{
		while (!pictures.All(picture => picture.IsSettled))
		{
			await Task.Delay(5, TestContext.Current.CancellationToken);
		}
	}

	/// <summary>Turns blocks by quarters clockwise.</summary>
	private static string Turn(string blocks, int turns)
	{
		for (int turn = 0; turn < turns; turn++)
		{
			string[] rows = blocks.Split('/');
			blocks = string.Join('/', Enumerable.Range(0, rows[0].Length).Select(x => string.Concat(rows.Reverse().Select(row => row[x]))));
		}

		return blocks;
	}
}
