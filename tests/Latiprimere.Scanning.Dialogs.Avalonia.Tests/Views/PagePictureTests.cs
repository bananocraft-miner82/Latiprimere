using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Latiprimere.Scanning.Dialogs.Avalonia.Pages;
using Latiprimere.Scanning.Dialogs.Avalonia.Tests.Fixtures;
using Latiprimere.Scanning.Dialogs.Avalonia.Views;
using Xunit;

namespace Latiprimere.Scanning.Dialogs.Avalonia.Tests.Views;

/// <summary>
/// How a page is decoded and shown, with a decoder the tests control.
/// </summary>
/// <param name="headless">Runs each test on Avalonia's UI thread.</param>
public sealed class PagePictureTests(HeadlessSessionFixture headless)
{
	[Fact]
	public async Task GivenAPageThatCannotBeDecodedWhenShownThenItSaysSoUntilThereIsAnother()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			PagePicture picture = new PagePicture { Decoder = (_, _) => throw new ArgumentException("Damaged"), Page = MakePage(1) };
			Window window = new Window { Content = picture };

			// Act
			window.Show();
			await WaitAsync(() => picture.IsUnreadable);
			picture.Decoder = (_, width) => new RenderTargetBitmap(new PixelSize(width, width));
			picture.Page = MakePage(2);
			await WaitAsync(() => picture.PictureSize is not null);

			// Assert
			Assert.False(picture.IsUnreadable);
			window.Close();
		});
	}

	[Fact]
	public async Task GivenAPageBeingDecodedWhenOthersAreChosenThenOnlyTheLastIsDecodedNext()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			using ManualResetEventSlim release = new ManualResetEventSlim();
			List<long> decoded = new List<long>();
			PageItem[] pages = [MakePage(1), MakePage(2), MakePage(3)];

			PagePicture picture = new PagePicture
			{
				Decoder = (jpeg, width) =>
				{
					decoded.Add(jpeg.Length);
					release.Wait(TimeSpan.FromSeconds(20));

					return new RenderTargetBitmap(new PixelSize(width, width));
				},
				Page = pages[0]
			};

			Window window = new Window { Content = picture };
			window.Show();
			await WaitAsync(() => decoded.Count == 1);

			// Act
			picture.Page = pages[1];
			picture.Page = pages[2];
			release.Set();
			await WaitAsync(() => picture.PictureSize is not null);

			// Assert
			Assert.Equal([pages[0].Jpeg.Length, pages[2].Jpeg.Length], decoded);
			window.Close();
			Assert.Null(picture.PictureSize);
		});
	}

	[Fact]
	public async Task GivenAPageBeingDecodedWhenTheWindowClosesThenThePictureIsNotKept()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			using ManualResetEventSlim release = new ManualResetEventSlim();
			TaskCompletionSource started = new TaskCompletionSource();
			RenderTargetBitmap made = new RenderTargetBitmap(new PixelSize(1, 1));

			PagePicture picture = new PagePicture
			{
				Decoder = (_, _) =>
				{
					started.SetResult();
					release.Wait(TimeSpan.FromSeconds(20));

					return made;
				},
				Page = MakePage(1)
			};

			Window window = new Window { Content = picture };
			window.Show();
			await started.Task;

			// Act
			window.Close();
			release.Set();
			await Task.Delay(50, TestContext.Current.CancellationToken);

			// Assert
			Assert.Null(picture.PictureSize);
		});
	}

	/// <remarks>Where the first row and column of what is stored belong, as EXIF defines it (CIPA DC-008, 4.6.4).</remarks>
	[Theory]
	[InlineData(10_000, 5_001, true, false)]
	[InlineData(10_000, 5_000, true, true)]
	[InlineData(17_000, 17_000, false, true)]
	public async Task GivenALargePageWhenShownThenOnlyOneThatTakesTooMuchMemoryIsNotDecoded(int width, int height, bool hasSeveralScans, bool isShown)
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			int decoded = 0;

			PagePicture picture = new PagePicture
			{
				Decoder = (_, shown) =>
				{
					decoded++;

					return new RenderTargetBitmap(new PixelSize(shown, shown));
				},
				Page = new PageItem([1], 600, width, height, hasSeveralScans: hasSeveralScans)
			};

			Window window = new Window { Content = picture };

			// Act
			window.Show();
			await WaitAsync(() => picture.IsUnreadable || picture.PictureSize is not null);

			// Assert
			Assert.Equal((isShown ? 1 : 0, !isShown), (decoded, picture.IsUnreadable));
			window.Close();
		});
	}

	[Theory]
	[InlineData(true, 1)]
	[InlineData(false, 3)]
	public async Task GivenPagesInSeveralScansWhenShownTogetherThenTheyAreDecodedOneByOne(bool hasSeveralScans, int expected)
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			using ManualResetEventSlim release = new ManualResetEventSlim();
			int current = 0;
			int most = 0;
			StackPanel panel = new StackPanel();

			for (int number = 1; number <= 3; number++)
			{
				panel.Children.Add(new PagePicture
				{
					Width   = 96,
					Height  = 124,
					Page    = new PageItem(new byte[number], 300, 800, 1000, hasSeveralScans: hasSeveralScans),
					Decoder = (_, shown) =>
					{
						int now = Interlocked.Increment(ref current);
						InterlockedMax(ref most, now);
						release.Wait(TimeSpan.FromSeconds(20));
						Interlocked.Decrement(ref current);

						return new RenderTargetBitmap(new PixelSize(shown, shown));
					}
				});
			}

			Window window = new Window { Content = panel };

			// Act
			window.Show();
			await WaitAsync(() => Volatile.Read(ref most) == expected);
			await Task.Delay(100, TestContext.Current.CancellationToken);
			release.Set();
			await WaitAsync(() => panel.Children.All(child => child is PagePicture { PictureSize: not null }));

			// Assert
			Assert.Equal(expected, most);
			window.Close();
		});
	}

	[Theory]
	[InlineData(0, false, 640)]
	[InlineData(50, false, 1280)]
	[InlineData(90, false, 1920)]
	[InlineData(90, true, 640)]
	public async Task GivenACroppedPageWhenShownThenWhatIsLeftIsDecodedFinerButNotWithoutLimit(double percent, bool isWhole, int expected)
	{
		await headless.RunAsync(async () =>
		{
			// Arrange — a page of 254 by 254 mm, 600 pixels wide on the screen when it is whole
			int decoded = 0;
			PageItem page = new PageItem([1], 600, 6000, 6000);
			Assert.True(page.TryAdjust(new PageAdjustments { Crop = new PageCrop(2.54 * percent, 0, 0, 2.54 * percent) }));

			PagePicture picture = new PagePicture
			{
				Width   = 600,
				Height  = 600,
				IsWhole = isWhole,
				Page    = page,
				Decoder = (_, width) =>
				{
					decoded = width;

					return new RenderTargetBitmap(new PixelSize(8, 8));
				}
			};

			Window window = new Window { Content = picture, Width = 700, Height = 700 };

			// Act
			window.Show();
			await WaitAsync(() => picture.PictureSize is not null);

			// Assert — in steps of 128
			Assert.Equal(expected, decoded);
			window.Close();
		});
	}

	[Theory]
	[InlineData(1, "top", "left")]
	[InlineData(2, "top", "right")]
	[InlineData(3, "bottom", "right")]
	[InlineData(4, "bottom", "left")]
	[InlineData(5, "left", "top")]
	[InlineData(6, "right", "top")]
	[InlineData(7, "right", "bottom")]
	[InlineData(8, "left", "bottom")]
	public void GivenAWayAPageIsStoredWhenOrientedThenItsFirstRowAndColumnAreWhereTheyBelong(int orientation, string row, string column)
	{
		// Act
		Matrix orient = PagePicture.Orient(orientation);

		// Assert
		Assert.Equal((row, column), (NameSide(new Point(0, -1) * orient), NameSide(new Point(-1, 0) * orient)));
	}

	/// <summary>Names the side a point is on.</summary>
	private static string NameSide(Point point)
	{
		return point.X < 0 ? "left" : point.X > 0 ? "right" : point.Y < 0 ? "top" : "bottom";
	}

	/// <summary>Makes a page, as many bytes long as its number.</summary>
	private static PageItem MakePage(int number)
	{
		return new PageItem(new byte[number], 300, 800, 1000);
	}

	/// <summary>Waits for something that happens later. The fixture limits how long.</summary>
	private static async Task WaitAsync(Func<bool> condition)
	{
		while (!condition())
		{
			await Task.Delay(5, TestContext.Current.CancellationToken);
		}
	}

	/// <summary>Keeps the larger of two numbers, from any thread.</summary>
	private static void InterlockedMax(ref int most, int now)
	{
		int before;

		while ((before = Volatile.Read(ref most)) < now)
		{
			Interlocked.CompareExchange(ref most, now, before);
		}
	}
}
