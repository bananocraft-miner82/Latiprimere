using Latiprimere.Ipp.Tests.Documents;
using Xunit;

namespace Latiprimere.Documents.Commands.Tests;

public sealed class MonochromeImageTests
{
	[Fact]
	public void GivenPackedRowsWithBitsPastTheWidthWhenMadeThenThoseBitsAreCleared()
	{
		// Act
		MonochromeImage image = MonochromeImage.FromPackedRows([0xFF, 0xFF, 0x00, 0x0F], 10, 2);

		// Assert
		Assert.Equal(2, image.BytesPerRow);
		Assert.Equal([0xFF, 0xC0], image.GetRow(0).ToArray());
		Assert.Equal([0x00, 0x00], image.GetRow(1).ToArray());
		Assert.True(image.IsBlack(9, 0));
		Assert.False(image.IsBlack(0, 1));
	}

	[Fact]
	public void GivenTooFewBytesWhenMadeFromPackedRowsThenTheyAreRefused()
	{
		// Act
		ArgumentException exception = Assert.Throws<ArgumentException>(() => MonochromeImage.FromPackedRows([0xFF], 9, 1));

		// Assert
		Assert.Equal("rows", exception.ParamName);
	}

	[Fact]
	public void GivenGreyPixelsWhenThresholdedThenThoseDarkerThanTheThresholdAreBlack()
	{
		// Arrange
		byte[] pixels = [0, 99, 100, 255];

		// Act
		MonochromeImage image = MonochromeImage.FromGray(pixels, 4, 1, new MonochromeImageOptions { Threshold = 100 });

		// Assert
		Assert.True(image.IsBlack(0, 0));
		Assert.True(image.IsBlack(1, 0));
		Assert.False(image.IsBlack(2, 0));
		Assert.False(image.IsBlack(3, 0));
	}

	[Theory]
	[InlineData(0, 64)]
	[InlineData(128, 32)]
	[InlineData(255, 0)]
	public void GivenFlatGreyWhenDitheredThenTheShareOfBlackDotsFollowsTheGrey(byte grey, int expectedBlack)
	{
		// Arrange — one tile of the 8 × 8 matrix
		byte[] pixels = Enumerable.Repeat(grey, 64).ToArray();

		// Act
		MonochromeImage image = MonochromeImage.FromGray(pixels, 8, 8, new MonochromeImageOptions { Conversion = MonochromeConversion.Dither });

		// Assert
		int black = 0;

		for (int y = 0; y < 8; y++)
		{
			for (int x = 0; x < 8; x++)
			{
				black += image.IsBlack(x, y) ? 1 : 0;
			}
		}

		Assert.Equal(expectedBlack, black);
	}

	[Fact]
	public void GivenAWidthWhenScaledThenTheHeightKeepsTheShapeAndAreasAreAveraged()
	{
		// Arrange — 4 × 2: the left half black, the right half white
		byte[] pixels = [0, 0, 255, 255, 0, 0, 255, 255];

		// Act
		MonochromeImage image = MonochromeImage.FromGray(pixels, 4, 2, new MonochromeImageOptions { WidthDots = 2 });

		// Assert
		Assert.Equal(2, image.Width);
		Assert.Equal(1, image.Height);
		Assert.True(image.IsBlack(0, 0));
		Assert.False(image.IsBlack(1, 0));
	}

	[Fact]
	public void GivenAHeightWhenScaledUpThenTheWidthKeepsTheShape()
	{
		// Arrange
		byte[] pixels = [0, 255];

		// Act
		MonochromeImage image = MonochromeImage.FromGray(pixels, 2, 1, new MonochromeImageOptions { HeightDots = 3 });

		// Assert
		Assert.Equal(6, image.Width);
		Assert.Equal(3, image.Height);
		Assert.True(image.IsBlack(2, 2));
		Assert.False(image.IsBlack(3, 2));
	}

	[Fact]
	public void GivenTooManyPixelsWhenMadeThenTheyAreRefused()
	{
		// Act
		ArgumentOutOfRangeException exception = Assert.Throws<ArgumentOutOfRangeException>(() => MonochromeImage.FromGray([0], 1, 1, new MonochromeImageOptions { WidthDots = 10_000, HeightDots = 10_000 }));

		// Assert
		Assert.Equal("options", exception.ParamName);
	}

	[Fact]
	public void GivenAColourPngWhenReadThenItsDarkQuadrantsAreBlack()
	{
		// Arrange — red, green, blue and white quadrants; red and blue are darker than half grey, green lighter
		byte[] png = PngTestEncoder.Encode(64, 48, 2, 8, ImageTestData.Quadrant);

		// Act
		MonochromeImage image = MonochromeImage.FromPng(new MemoryStream(png));

		// Assert
		Assert.Equal(64, image.Width);
		Assert.Equal(48, image.Height);
		Assert.True(image.IsBlack(5, 5));
		Assert.False(image.IsBlack(40, 5));
		Assert.True(image.IsBlack(5, 40));
		Assert.False(image.IsBlack(40, 40));
	}

	[Fact]
	public void GivenAnInterlacedGreyPngWithAlphaWhenReadThenTransparencyIsWhite()
	{
		// Arrange — black, its left half opaque and its right half clear
		byte[] png = PngTestEncoder.Encode(16, 9, 4, 8, (x, y) => [0, x < 8 ? 255 : 0], interlaced: true);

		// Act
		MonochromeImage image = MonochromeImage.FromPng(new MemoryStream(png));

		// Assert
		Assert.True(image.IsBlack(0, 8));
		Assert.False(image.IsBlack(15, 8));
	}

	[Theory]
	[InlineData(3, 4, 2, 3, 1)]
	[InlineData(6, 2, 4, 1, 0)]
	[InlineData(8, 2, 4, 0, 3)]
	public void GivenAPngWithAnExifOrientationWhenReadThenItIsTurnedUpright(int orientation, int width, int height, int blackX, int blackY)
	{
		// Arrange — 4 × 2 stored, with only the top left pixel black
		byte[] png = PngTestEncoder.Encode(4, 2, 0, 8, (x, y) => [x == 0 && y == 0 ? 0 : 255], chunks: [("eXIf", ImageTestData.Exif(orientation))]);

		// Act
		MonochromeImage image = MonochromeImage.FromPng(new MemoryStream(png));

		// Assert
		Assert.Equal(width, image.Width);
		Assert.Equal(height, image.Height);

		for (int y = 0; y < height; y++)
		{
			for (int x = 0; x < width; x++)
			{
				Assert.Equal(x == blackX && y == blackY, image.IsBlack(x, y));
			}
		}
	}

	[Fact]
	public void GivenAFileThatIsNotAPngWhenReadThenTheMessageSaysSo()
	{
		// Act — the message comes from the shared image messages, embedded under this package's name
		PrintException exception = Assert.Throws<PrintException>(() => MonochromeImage.FromPng(new MemoryStream("not a PNG at all"u8.ToArray())));

		// Assert
		Assert.Contains("PNG", exception.Message, StringComparison.Ordinal);
		Assert.DoesNotContain("ImageNotPng", exception.Message, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenAStreamOverTheLimitWhenReadThenItIsRefusedBeforeDecoding()
	{
		// Arrange
		using Stream content = new ZeroStream(MonochromeImage.MaxPngBytes + 1L);

		// Act
		ArgumentException exception = Assert.Throws<ArgumentException>(() => MonochromeImage.FromPng(content));

		// Assert
		Assert.Equal("content", exception.ParamName);
	}

	/// <summary>
	/// A stream of zeros of a length, read once, without holding them.
	/// </summary>
	private sealed class ZeroStream(long length) : Stream
	{
		private long position;

		public override bool CanRead
		{
			get
			{
				return true;
			}
		}

		public override bool CanSeek
		{
			get
			{
				return false;
			}
		}

		public override bool CanWrite
		{
			get
			{
				return false;
			}
		}

		public override long Length
		{
			get
			{
				return length;
			}
		}

		public override long Position
		{
			get
			{
				return this.position;
			}

			set
			{
				throw new NotSupportedException();
			}
		}

		public override int Read(byte[] buffer, int offset, int count)
		{
			int read = (int)Math.Min(count, length - this.position);
			Array.Clear(buffer, offset, read);
			this.position += read;

			return read;
		}

		public override void Flush()
		{
		}

		public override long Seek(long offset, SeekOrigin origin)
		{
			throw new NotSupportedException();
		}

		public override void SetLength(long value)
		{
			throw new NotSupportedException();
		}

		public override void Write(byte[] buffer, int offset, int count)
		{
			throw new NotSupportedException();
		}
	}
}
