using System.Globalization;
using Xunit;

namespace Latiprimere.Common.Tests.Pixels;

/// <summary>
/// <see cref="AdjustedPage"/>: a page upright, straightened, cropped and brightened, from the pixels as scanned.
/// </summary>
public sealed class AdjustedPageTests
{
	/// <summary>One pixel a millimetre, so a crop is easy to follow.</summary>
	private const double PixelPerMillimetre = 25.4;

	private const uint Black = 0xFF000000;
	private const uint White = 0xFFFFFFFF;

	[Theory]
	[InlineData(1, "123/456")]
	[InlineData(2, "321/654")]
	[InlineData(3, "654/321")]
	[InlineData(4, "456/123")]
	[InlineData(5, "14/25/36")]
	[InlineData(6, "41/52/63")]
	[InlineData(7, "63/52/41")]
	[InlineData(8, "36/25/14")]
	[InlineData(9, "123/456")]
	public void GivenAPageStoredAnotherWayWhenMadeThenItIsUprightToThePixel(int orientation, string expected)
	{
		// Arrange
		uint[] stored = [1, 2, 3, 4, 5, 6];
		AdjustedPage page = Create(3, 2, orientation, PageAdjustments.None);

		// Act
		uint[] made = Fill(page, stored, 3);

		// Assert — opaque too, which these weren't
		Assert.Equal(expected, Describe(page, made));
		Assert.All(made, pixel => Assert.Equal(255u, pixel >> 24));
	}

	[Theory]
	[InlineData(1, 1, 0, 2, 1, "2/6")]
	[InlineData(1, 0, 2, 0, 0, "9ABC")]
	[InlineData(6, 1, 0, 0, 2, "51/62")]
	[InlineData(3, 0, 0, 3, 0, "C/8/4")]
	public void GivenACropWhenMadeThenExactlyThatIsCutOffEachSideAsThePageIsSeen(int orientation, double left, double top, double right, double bottom, string expected)
	{
		// Arrange — 6 turns it a quarter clockwise, so 951/A62/B73/C84
		uint[] stored = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12];
		AdjustedPage page = Create(4, 3, orientation, new PageAdjustments { Crop = new PageCrop(left, top, right, bottom) });

		// Act
		uint[] made = Fill(page, stored, 4);

		// Assert
		Assert.Equal(expected, Describe(page, made));
	}

	[Theory]
	[InlineData(25.4, 25.4, 0, 0)]
	[InlineData(0, 0, 25.4, 25.4)]
	public void GivenAPageWithAnotherResolutionEachWayWhenOnItsSideThenEachSideIsCutByItsOwn(double left, double top, double right, double bottom)
	{
		// Arrange — stored 100 across at 100 dpi and 100 down at 50 dpi, then turned
		PageAdjustments adjustments = new PageAdjustments { Crop = new PageCrop(left, top, right, bottom) };

		// Act
		AdjustedPage page = AdjustedPage.Create(200, 100, 6, 100, 50, adjustments)!; // Something is left of it

		// Assert
		Assert.Equal((50, 100, 50.0, 100.0), (page.Width, page.Height, page.DpiX, page.DpiY));
	}

	[Theory]
	[InlineData(5, 0, 5, 0)]
	[InlineData(0, 4, 0, 6)]
	[InlineData(1e300, 0, 0, 0)]
	[InlineData(1e300, 0, 1e300, 0)]
	public void GivenACropOfAllOfItWhenWorkedOutThenThereIsNoPage(double left, double top, double right, double bottom)
	{
		// Arrange
		PageAdjustments adjustments = new PageAdjustments { Crop = new PageCrop(left, top, right, bottom) };

		// Act
		AdjustedPage? page = AdjustedPage.Create(10, 10, 1, PixelPerMillimetre, PixelPerMillimetre, adjustments);

		// Assert
		Assert.Null(page);
	}

	[Theory]
	[InlineData(1, 1.0, 10)]
	[InlineData(1, 1.0, -10)]
	[InlineData(1, 0.5, 10)]
	[InlineData(1, 2.0, -10)]
	[InlineData(6, 0.5, 10)]
	[InlineData(5, 2.0, 10)]
	[InlineData(8, 1.0, -3)]
	public void GivenADotAboveTheMiddleWhenStraightenedThenItGoesClockwiseAroundItOnPaper(int orientation, double shape, double angle)
	{
		// Arrange — upright, 201 across and down, with a dot 80 pixels up, or as many as are that high on paper
		const int size = 201;
		const int up = 80;
		(double dpiX, double dpiY) = ImageOrientation.IsSideways(orientation) ? (100.0, 100 * shape) : (100 * shape, 100.0);
		uint[] stored = Enumerable.Repeat(White, size * size).ToArray();
		AdjustedPage upright = AdjustedPage.Create(size, size, orientation, dpiX, dpiY, PageAdjustments.None)!; // Nothing is cut off

		// Where the dot is stored: the pixel that comes out there when nothing is straightened
		uint[] places = Enumerable.Range(0, size * size).Select(place => (uint)place).ToArray();
		int at = (int)(Fill(upright, places, size)[(((size / 2) - up) * size) + (size / 2)] & 0xFFFFFF);

		foreach (int near in new[] { at, at - 1, at + 1, at - size, at + size })
		{
			stored[near] = Black;
		}

		AdjustedPage page = AdjustedPage.Create(size, size, orientation, dpiX, dpiY, new PageAdjustments { Angle = angle })!;

		// Act
		uint[] made = Fill(page, stored, size);

		// Assert
		int darkest = Array.IndexOf(made, made.Min());
		(double sine, double cosine) = Math.SinCos(angle * Math.PI / 180);
		double expectedX = (size / 2) + (up * sine * shape);
		double expectedY = (size / 2) - (up * cosine);
		Assert.InRange(darkest % size, expectedX - 1, expectedX + 1);
		Assert.InRange(darkest / size, expectedY - 1, expectedY + 1);
	}

	[Fact]
	public void GivenAnEvenPageWhenStraightenedThenItStaysEvenAndItsFreeCornersAreWhite()
	{
		// Arrange
		const uint grey = 0xFF808080;
		uint[] stored = Enumerable.Repeat(grey, 100 * 100).ToArray();
		AdjustedPage page = Create(100, 100, 1, new PageAdjustments { Angle = 10 });

		// Act
		uint[] made = Fill(page, stored, 100);

		// Assert
		Assert.Equal((White, White, White, White), (made[0], made[99], made[9900], made[9999]));
		Assert.All(Enumerable.Range(20, 60), y => Assert.All(Enumerable.Range(20, 60), x => Assert.Equal(grey, made[(y * 100) + x])));
	}

	[Fact]
	public void GivenSoftWavesWhenStraightenedThenEachPixelIsWhatThePageHasThere()
	{
		// Arrange — a colour each way, turned by an angle that puts pixels everywhere between two others
		const int size = 120;
		(double sine, double cosine) = Math.SinCos(7.3 * Math.PI / 180);
		uint[] stored = new uint[size * size];

		for (int place = 0; place < stored.Length; place++)
		{
			stored[place] = Black | ((uint)wave(place % size) << 16) | ((uint)wave(place / size) << 8) | 40;
		}

		// Act
		uint[] made = Fill(Create(size, size, 1, new PageAdjustments { Angle = 7.3 }), stored, size);

		// Assert
		for (int y = 25; y < size - 25; y++)
		{
			for (int x = 25; x < size - 25; x++)
			{
				uint pixel = made[(y * size) + x];
				(double fromX, double fromY) = (x - 59.5, y - 59.5);
				Assert.Equal(wave(59.5 + (cosine * fromX) + (sine * fromY)), (pixel >> 16) & 255, 1.6);
				Assert.Equal(wave(59.5 - (sine * fromX) + (cosine * fromY)), (pixel >> 8) & 255, 1.6);
				Assert.Equal(40u, pixel & 255);
			}
		}

		double wave(double place)
		{
			return 128 + (100 * Math.Sin(place / 5));
		}
	}

	[Fact]
	public void GivenACrookedEdgeWhenStraightenedThenItIsStillSharp()
	{
		// Arrange — a line one pixel wide, which comes to lie halfway between two pixels in some rows
		const int size = 101;
		uint[] stored = Enumerable.Range(0, size * size).Select(place => place % size == size / 2 ? Black : White).ToArray();
		AdjustedPage page = Create(size, size, 1, new PageAdjustments { Angle = 1 });

		// Act
		uint[] made = Fill(page, stored, size);

		// Assert — blending the nearest two each way would leave half of it there, a grey of 128
		int faintest = Enumerable.Range(0, size).Max(y => Enumerable.Range(40, 20).Min(x => (int)(made[(y * size) + x] & 255)));
		Assert.InRange(faintest, 100, 118);
	}

	[Fact]
	public void GivenColoursAndTonesWhenMadeThenEachColourIsChangedAndItStaysOpaque()
	{
		// Arrange
		AdjustedPage page = Create(2, 1, 1, new PageAdjustments { Brightness = 40 });

		// Act
		uint[] made = Fill(page, [0x00_00_64_C8, 0xFF_FF_01_02], 2);

		// Assert — each is moved up by a fifth of all shades
		Assert.Equal([0xFF_33_97_FB, 0xFF_FF_34_35], made);
	}

	[Theory]
	[InlineData(0)]
	[InlineData(3)]
	public void GivenRowsStoredWithRoomBetweenThemWhenMadeThenThatIsNeverUsed(double angle)
	{
		// Arrange
		const uint grey = 0xFFC0C0C0;
		uint[] stored = Enumerable.Range(0, 20 * 24).Select(place => place % 24 < 20 ? grey : Black).ToArray();
		AdjustedPage page = Create(20, 20, 1, new PageAdjustments { Angle = angle });

		// Act
		uint[] made = Fill(page, stored[..^4], 24);

		// Assert — beside white, it goes a little darker than grey
		Assert.All(made, pixel => Assert.InRange(pixel & 255, 0xA8u, 0xFFu));
	}

	[Theory]
	[InlineData(-1, 6, 3, 3)]
	[InlineData(2, 6, 3, 3)]
	[InlineData(0, 5, 3, 3)]
	[InlineData(0, 6, 2, 3)]
	[InlineData(0, 6, 3, 2)]
	public void GivenTooFewPixelsOrNoSuchRowWhenMadeThenItIsRefused(int y, int stored, int stride, int row)
	{
		// Arrange
		AdjustedPage page = Create(3, 2, 1, PageAdjustments.None);

		// Act
		Exception? failure = Record.Exception(() => page.FillRow(y, new uint[stored], stride, new uint[row]));

		// Assert
		Assert.IsType<ArgumentOutOfRangeException>(failure);
	}

	/// <summary>Works out a page of one pixel a millimetre, of which something is left.</summary>
	private static AdjustedPage Create(int width, int height, int orientation, PageAdjustments adjustments)
	{
		AdjustedPage? page = AdjustedPage.Create(width, height, orientation, PixelPerMillimetre, PixelPerMillimetre, adjustments);
		Assert.NotNull(page);

		return page;
	}

	/// <summary>Makes every row.</summary>
	private static uint[] Fill(AdjustedPage page, uint[] stored, int stride)
	{
		uint[] made = new uint[page.Width * page.Height];

		for (int y = 0; y < page.Height; y++)
		{
			page.FillRow(y, stored, stride, made.AsSpan(y * page.Width, page.Width));
		}

		return made;
	}

	/// <summary>Writes a small page's pixels, row by row, in hexadecimal.</summary>
	private static string Describe(AdjustedPage page, uint[] made)
	{
		return string.Join('/', made.Chunk(page.Width).Select(row => string.Concat(row.Select(pixel => (pixel & 0xFFFFFF).ToString("X", CultureInfo.InvariantCulture)))));
	}
}
