using Xunit;

namespace Latiprimere.Common.Tests.Pixels;

/// <summary>
/// <see cref="ShrunkPage"/>: a smaller picture of a page, with its shades changed first.
/// </summary>
public sealed class ShrunkPageTests
{
	[Fact]
	public void GivenThinGreyPrintWhenShrunkThenItsShadeIsChangedBeforeItIsBlendedWithTheWhite()
	{
		// Arrange — two pixels each way become one, of which one is grey
		PageAdjustments adjustments = new PageAdjustments { Brightness = -35, Contrast = 50 };
		byte[] curve = ToneCurve.Create(-35, 50)!; // It changes something
		uint[] page = [0xFFB0B0B0, 0xFFFFFFFF, 0xFFFFFFFF, 0xFFFFFFFF];

		// Act
		uint[] made = Fill(new ShrunkPage(2, 2, 1, 1, adjustments), page, 2);

		// Assert
		uint shade = (uint)Math.Round((curve[0xB0] + (3 * curve[0xFF])) / 4.0);
		Assert.Equal([0xFF000000 | (shade * 0x010101)], made);
		Assert.True(shade < 0xFF);
	}

	[Fact]
	public void GivenASizeThatDoesNotDivideWhenShrunkThenEveryPixelCountsOnceAndColoursStayApart()
	{
		// Arrange — 5 by 3 to 2 by 2, with a pixel more in each row that isn't the page's
		uint[] page =
		[
			0x00100000, 0x00200000, 0x00000300, 0x00000600, 0x00000900, 0xFFFFFFFF,
			0x00000010, 0x00000020, 0x00000001, 0x00000002, 0x00000003, 0xFFFFFFFF,
			0x00000030, 0x00000040, 0x00000004, 0x00000005, 0x00000006
		];

		// Act
		uint[] made = Fill(new ShrunkPage(5, 3, 2, 2, PageAdjustments.None), page, 6);

		// Assert — the first two and last three across; the first and last two down
		Assert.Equal([0xFF180000, 0xFF000600, 0xFF000028, 0xFF000004], made);
	}

	[Theory]
	[InlineData(4, 4, 5, 4)]
	[InlineData(4, 4, 4, 5)]
	[InlineData(4, 4, 0, 4)]
	[InlineData(4, 4, 4, 0)]
	public void GivenASizeThatIsLargerOrNothingWhenMadeThenItIsRefused(int pageWidth, int pageHeight, int width, int height)
	{
		// Assert
		Assert.Throws<ArgumentOutOfRangeException>(() => new ShrunkPage(pageWidth, pageHeight, width, height, PageAdjustments.None));
	}

	[Fact]
	public void GivenTooFewPixelsWhenMadeThenItIsRefused()
	{
		// Arrange
		ShrunkPage page = new ShrunkPage(4, 4, 2, 2, PageAdjustments.None);

		// Assert
		Assert.Throws<ArgumentOutOfRangeException>("y", () => page.FillRow(2, new uint[16], 4, new uint[2]));
		Assert.Throws<ArgumentOutOfRangeException>("stride", () => page.FillRow(0, new uint[16], 3, new uint[2]));
		Assert.Throws<ArgumentOutOfRangeException>("page", () => page.FillRow(0, new uint[15], 4, new uint[2]));
		Assert.Throws<ArgumentOutOfRangeException>("row", () => page.FillRow(0, new uint[16], 4, new uint[1]));
	}

	/// <summary>Makes all of a picture.</summary>
	private static uint[] Fill(ShrunkPage page, uint[] pixels, int stride)
	{
		uint[] made = new uint[page.Width * page.Height];

		for (int y = 0; y < page.Height; y++)
		{
			page.FillRow(y, pixels, stride, made.AsSpan(y * page.Width));
		}

		return made;
	}
}
