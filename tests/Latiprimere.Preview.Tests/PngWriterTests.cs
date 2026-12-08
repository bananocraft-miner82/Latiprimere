using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using Latiprimere.Ipp.Documents;
using Latiprimere.Preview.Tests.Fakes;
using Latiprimere.Rendering;
using Xunit;

namespace Latiprimere.Preview.Tests;

/// <summary>
/// The PNG a preview image writes, read back by a decoder written here (ADR 0074, D6).
/// </summary>
public sealed class PngWriterTests
{
	[Fact]
	public async Task GivenAColourPageWhenWrittenAsPngThenItReadsBackAsTheSamePixelsInRgb()
	{
		// Arrange
		PreviewImage image = await PngWriterTests.RenderAsync(ColorMode.Color, 120);

		// Act
		byte[] png = image.ToPng();

		// Assert
		(int width, int height, byte colourType, byte[][] rows) = PngWriterTests.Decode(png);
		Assert.Equal((120, 170, 2), (width, height, colourType));
		ReadOnlySpan<byte> pixels = image.Pixels.Span;

		for (int y = 0; y < height; y++)
		{
			for (int x = 0; x < width; x++)
			{
				int at = (y * image.Stride) + (x * 4);
				Assert.Equal((pixels[at + 2], pixels[at + 1], pixels[at]), (rows[y][x * 3], rows[y][(x * 3) + 1], rows[y][(x * 3) + 2]));
			}
		}
	}

	[Fact]
	public async Task GivenAGreyPageWhenWrittenAsPngThenItReadsBackAsTheSameGrey()
	{
		// Arrange
		PreviewImage image = await PngWriterTests.RenderAsync(ColorMode.Monochrome, 90);
		using MemoryStream output = new MemoryStream();
		output.WriteByte(0xAA);

		// Act
		image.WritePng(output);

		// Assert — written after what the stream held, which stays
		byte[] written = output.ToArray();
		Assert.Equal(0xAA, written[0]);
		(int width, int height, byte colourType, byte[][] rows) = PngWriterTests.Decode(written[1..]);
		Assert.Equal((90, 127, 0), (width, height, colourType));

		for (int y = 0; y < height; y++)
		{
			Assert.Equal(image.Pixels.Span.Slice(y * image.Stride, width).ToArray(), rows[y]);
		}
	}

	[Fact]
	public void GivenANullStreamWhenWrittenThenItIsRefused()
	{
		// Arrange
		PreviewImage image = new PreviewImage(1, 1, 1, RasterPixelFormat.Gray8, [0]);

		// Act
		Exception? exception = Record.Exception(() => image.WritePng(null!));

		// Assert
		Assert.IsType<ArgumentNullException>(exception);
	}

	/// <summary>
	/// Renders a quadrant page on A4 at a width.
	/// </summary>
	/// <param name="colorMode">The colour mode.</param>
	/// <param name="width">The width.</param>
	/// <returns>The image.</returns>
	private static async Task<PreviewImage> RenderAsync(ColorMode colorMode, int width)
	{
		PrintPreview preview = new PrintPreview(new QuadrantRasterizer(PreviewTestData.SmallPortrait));
		PrintOptions options = PreviewTestData.OnA4() with { ColorMode = colorMode };
		using PreviewDocument document = await preview.OpenAsync(PreviewTestData.AnyPdf(), options, null, TestContext.Current.CancellationToken);

		return document.RenderPage(0, width);
	}

	/// <summary>
	/// Decodes an 8-bit, non-interlaced PNG, checking its chunks' CRCs.
	/// </summary>
	/// <param name="png">The file.</param>
	/// <returns>Its size, colour type and unfiltered rows.</returns>
	private static (int Width, int Height, byte ColourType, byte[][] Rows) Decode(byte[] png)
	{
		Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }, png[..8]);
		int at = 8;
		int width = 0;
		int height = 0;
		byte colourType = 0;
		using MemoryStream data = new MemoryStream();

		while (true)
		{
			int length = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(at));
			string type = Encoding.ASCII.GetString(png, at + 4, 4);
			uint crc = BinaryPrimitives.ReadUInt32BigEndian(png.AsSpan(at + 8 + length));
			Assert.Equal(PngCrc.Compute(png.AsSpan(at + 4, length + 4)), crc);
			ReadOnlySpan<byte> body = png.AsSpan(at + 8, length);

			if (type == "IHDR")
			{
				width = BinaryPrimitives.ReadInt32BigEndian(body);
				height = BinaryPrimitives.ReadInt32BigEndian(body[4..]);
				Assert.Equal(8, body[8]);
				colourType = body[9];
			}
			else if (type == "IDAT")
			{
				data.Write(body);
			}

			at += length + 12;

			if (type == "IEND")
			{
				break;
			}
		}

		int bytesPerPixel = colourType == 2 ? 3 : 1;
		int rowBytes = width * bytesPerPixel;
		data.Position = 0;
		using ZLibStream zlib = new ZLibStream(data, CompressionMode.Decompress);
		byte[][] rows = new byte[height][];
		byte[] previous = new byte[rowBytes];

		for (int y = 0; y < height; y++)
		{
			byte[] row = new byte[rowBytes + 1];
			zlib.ReadExactly(row);
			byte[] current = new byte[rowBytes];

			for (int x = 0; x < rowBytes; x++)
			{
				int left = x >= bytesPerPixel ? current[x - bytesPerPixel] : 0;
				int up = previous[x];
				int upLeft = x >= bytesPerPixel ? previous[x - bytesPerPixel] : 0;
				int estimate = left + up - upLeft;
				int paeth = Math.Abs(estimate - left) <= Math.Abs(estimate - up) && Math.Abs(estimate - left) <= Math.Abs(estimate - upLeft)
					? left
					: Math.Abs(estimate - up) <= Math.Abs(estimate - upLeft) ? up : upLeft;

				int predicted = row[0] switch
				{
					0 => 0,
					1 => left,
					2 => up,
					3 => (left + up) >> 1,
					4 => paeth,
					_ => throw new InvalidDataException("Unknown filter " + row[0]),
				};

				current[x] = (byte)(row[x + 1] + predicted);
			}

			rows[y] = current;
			previous = current;
		}

		Assert.Equal(-1, zlib.ReadByte());

		return (width, height, colourType, rows);
	}
}
