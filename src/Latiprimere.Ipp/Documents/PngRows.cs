using System.IO.Compression;
using Latiprimere.Ipp.Resources;

namespace Latiprimere.Ipp.Documents;

/// <summary>
/// Decodes a PNG's rows into 8-bit grey or colour pixels, with transparency laid over white (PNG specification,
/// third edition, 7 to 9): every colour type and bit depth, the five row filters, and Adam7 interlacing.
/// </summary>
/// <remarks>
/// Shared, as source, with <c>Latiprimere.Documents.Commands</c>, which turns PNGs into printer images (ADR 0072), so
/// it uses nothing of this assembly's but the other PNG files and <see cref="ImageMessages"/>.
/// </remarks>
internal static class PngRows
{
	// Adam7's passes: the first column and row each covers, and the steps between them
	private static readonly (int X, int Y, int StepX, int StepY)[] Passes =
	[
		(0, 0, 8, 8),
		(4, 0, 8, 8),
		(0, 4, 4, 8),
		(2, 0, 4, 4),
		(0, 2, 2, 4),
		(1, 0, 2, 2),
		(0, 1, 1, 2),
	];

	/// <summary>
	/// Decodes every row, from the top, as 8-bit grey for colour types 0 and 4, otherwise 8-bit colour.
	/// </summary>
	/// <param name="png">The PNG.</param>
	/// <param name="output">Where the rows go.</param>
	/// <exception cref="PrintException">The image data ends early or can't be decompressed.</exception>
	public static void WriteRows(PngHeader png, Stream output)
	{
		ArgumentNullException.ThrowIfNull(output);

		PngRows.DecodeRows(png, (_, pixels) => output.Write(pixels));
	}

	/// <summary>
	/// Decodes every row, from the top, as 8-bit grey for colour types 0 and 4, otherwise 8-bit colour, giving each
	/// to <paramref name="row"/> in turn.
	/// </summary>
	/// <param name="png">The PNG.</param>
	/// <param name="row">Receives each row's number and its pixels, which are only valid during the call.</param>
	/// <exception cref="PrintException">The image data ends early or can't be decompressed.</exception>
	public static void DecodeRows(PngHeader png, PngRowAction row)
	{
		ArgumentNullException.ThrowIfNull(png);
		ArgumentNullException.ThrowIfNull(row);

		int outputChannels = png.IsGrey ? 1 : 3;

		try
		{
			using ZLibStream inflater = new ZLibStream(new PngImageDataStream(png), CompressionMode.Decompress);

			if (!png.Interlaced)
			{
				PngRows.DecodePass(png, inflater, png.Width, png.Height, row);

				return;
			}

			// Each pass covers every few pixels of the whole image, so it is put together before any row is written.
			// The header alone can ask for nearly a gigabyte, so the data is first checked to hold every row: a damaged
			// or hostile file of a few bytes then costs a few bytes, not the whole image
			PngRows.EnsureDataComplete(png);

			int width = png.Width * outputChannels;
			byte[] image = new byte[(long)width * png.Height];

			foreach ((int startX, int startY, int stepX, int stepY) in PngRows.Passes)
			{
				int passWidth = png.Width > startX ? (png.Width - startX + stepX - 1) / stepX : 0;
				int passHeight = png.Height > startY ? (png.Height - startY + stepY - 1) / stepY : 0;

				if (passWidth == 0 || passHeight == 0)
				{
					continue;
				}

				PngRows.DecodePass(png, inflater, passWidth, passHeight, (y, pixels) =>
				{
					int rowStart = (startY + (y * stepY)) * width;

					for (int x = 0; x < passWidth; x++)
					{
						int target = rowStart + ((startX + (x * stepX)) * outputChannels);
						pixels.Slice(x * outputChannels, outputChannels).CopyTo(image.AsSpan(target));
					}
				});
			}

			for (int y = 0; y < png.Height; y++)
			{
				row(y, image.AsSpan(y * width, width));
			}
		}
		catch (Exception exception) when (exception is InvalidDataException or EndOfStreamException)
		{
			throw new PrintException(ImageMessages.ImagePngDataDamaged, exception);
		}
	}

	/// <summary>
	/// Checks a PNG's image data decompresses to at least every row, of each of its seven passes if interlaced,
	/// reporting otherwise as damage.
	/// </summary>
	/// <param name="png">The PNG.</param>
	/// <exception cref="PrintException">The data ends early or can't be decompressed.</exception>
	internal static void EnsureDataCompleteOrThrow(PngHeader png)
	{
		try
		{
			PngRows.EnsureDataComplete(png);
		}
		catch (Exception exception) when (exception is InvalidDataException or EndOfStreamException)
		{
			throw new PrintException(ImageMessages.ImagePngDataDamaged, exception);
		}
	}

	/// <summary>
	/// Checks a PNG's image data decompresses to at least every row, of each of its seven passes if interlaced,
	/// reading it once through a small buffer.
	/// </summary>
	/// <param name="png">The PNG.</param>
	/// <exception cref="EndOfStreamException">The data ends early.</exception>
	/// <exception cref="InvalidDataException">The data can't be decompressed.</exception>
	internal static void EnsureDataComplete(PngHeader png)
	{
		ArgumentNullException.ThrowIfNull(png);

		long needed = png.Interlaced
			? PngRows.GetInterlacedDataLength(png)
			: png.Height * (1 + ((((long)png.Width * png.Channels * png.BitDepth) + 7) / 8));

		byte[] buffer = new byte[64 * 1024];
		long read = 0;

		using ZLibStream inflater = new ZLibStream(new PngImageDataStream(png), CompressionMode.Decompress);

		while (read < needed)
		{
			int count = inflater.Read(buffer, 0, (int)Math.Min(buffer.Length, needed - read));

			if (count == 0)
			{
				throw new EndOfStreamException();
			}

			read += count;
		}
	}

	/// <summary>
	/// Works out the bytes an interlaced PNG's image data holds once decompressed: each pass's rows, each with its
	/// filter type byte (PNG specification, 8.2).
	/// </summary>
	/// <param name="png">The PNG.</param>
	/// <returns>The bytes.</returns>
	internal static long GetInterlacedDataLength(PngHeader png)
	{
		ArgumentNullException.ThrowIfNull(png);

		long bitsPerPixel = png.Channels * png.BitDepth;
		long total = 0;

		foreach ((int startX, int startY, int stepX, int stepY) in PngRows.Passes)
		{
			long passWidth = png.Width > startX ? (png.Width - startX + stepX - 1) / stepX : 0;
			long passHeight = png.Height > startY ? (png.Height - startY + stepY - 1) / stepY : 0;

			if (passWidth > 0 && passHeight > 0)
			{
				total += passHeight * (1 + (((passWidth * bitsPerPixel) + 7) / 8));
			}
		}

		return total;
	}

	/// <summary>
	/// Decodes the rows of the whole image, or of one interlacing pass, unfiltering each against the one before.
	/// </summary>
	/// <param name="png">The PNG.</param>
	/// <param name="inflater">The decompressed image data, read from where this pass starts.</param>
	/// <param name="width">The pass's width in pixels.</param>
	/// <param name="height">The pass's height in pixels.</param>
	/// <param name="row">Receives each row's number in the pass and its 8-bit output pixels.</param>
	/// <exception cref="EndOfStreamException">The data ends early.</exception>
	/// <exception cref="InvalidDataException">The data can't be decompressed, or a row's filter type is unknown.</exception>
	private static void DecodePass(PngHeader png, Stream inflater, int width, int height, PngRowAction row)
	{
		int bitsPerPixel = png.Channels * png.BitDepth;
		int stride = (int)(((long)width * bitsPerPixel + 7) / 8);
		int bytesPerPixel = Math.Max(1, bitsPerPixel / 8);
		byte[] previous = new byte[stride];
		byte[] current = new byte[stride];
		byte[] filter = new byte[1];
		byte[] pixels = new byte[width * (png.IsGrey ? 1 : 3)];

		for (int y = 0; y < height; y++)
		{
			inflater.ReadExactly(filter);
			inflater.ReadExactly(current);
			PngRows.Unfilter(filter[0], current, previous, bytesPerPixel);
			PngRows.ConvertRow(png, current, width, pixels);
			row(y, pixels);

			(previous, current) = (current, previous);
		}
	}

	/// <summary>
	/// Undoes a row's filter in place (PNG specification, 7.3 and 9).
	/// </summary>
	/// <param name="type">The filter type: 0 none, 1 sub, 2 up, 3 average, 4 Paeth.</param>
	/// <param name="row">The row, filtered; unfiltered on return.</param>
	/// <param name="previous">The row before, unfiltered; all zeros for the first.</param>
	/// <param name="bytesPerPixel">The bytes in a pixel, at least 1.</param>
	/// <exception cref="InvalidDataException">The filter type is unknown.</exception>
	private static void Unfilter(byte type, Span<byte> row, ReadOnlySpan<byte> previous, int bytesPerPixel)
	{
		switch (type)
		{
			case 0:
				break;

			case 1:
				for (int index = bytesPerPixel; index < row.Length; index++)
				{
					row[index] += row[index - bytesPerPixel];
				}

				break;

			case 2:
				for (int index = 0; index < row.Length; index++)
				{
					row[index] += previous[index];
				}

				break;

			case 3:
				for (int index = 0; index < row.Length; index++)
				{
					int left = index >= bytesPerPixel ? row[index - bytesPerPixel] : 0;
					row[index] += (byte)((left + previous[index]) / 2);
				}

				break;

			case 4:
				for (int index = 0; index < row.Length; index++)
				{
					int left = index >= bytesPerPixel ? row[index - bytesPerPixel] : 0;
					int upperLeft = index >= bytesPerPixel ? previous[index - bytesPerPixel] : 0;
					row[index] += PngRows.Paeth(left, previous[index], upperLeft);
				}

				break;

			default:
				throw new InvalidDataException();
		}
	}

	/// <summary>
	/// Predicts a byte from its neighbours as the Paeth filter does: whichever of left, up and upper left is
	/// nearest their sum less the upper left.
	/// </summary>
	/// <param name="left">The byte to the left.</param>
	/// <param name="up">The byte above.</param>
	/// <param name="upperLeft">The byte above and to the left.</param>
	/// <returns>The prediction.</returns>
	private static byte Paeth(int left, int up, int upperLeft)
	{
		int estimate = left + up - upperLeft;
		int toLeft = Math.Abs(estimate - left);
		int toUp = Math.Abs(estimate - up);
		int toUpperLeft = Math.Abs(estimate - upperLeft);

		if (toLeft <= toUp && toLeft <= toUpperLeft)
		{
			return (byte)left;
		}

		return toUp <= toUpperLeft ? (byte)up : (byte)upperLeft;
	}

	/// <summary>
	/// Turns an unfiltered row into 8-bit grey or colour pixels, scaling samples to 8 bits, looking up palette
	/// entries, and laying transparency over white.
	/// </summary>
	/// <param name="png">The PNG.</param>
	/// <param name="row">The unfiltered row.</param>
	/// <param name="width">The pixels in it.</param>
	/// <param name="output">The 8-bit pixels: one byte each in grey, three in colour.</param>
	private static void ConvertRow(PngHeader png, ReadOnlySpan<byte> row, int width, Span<byte> output)
	{
		byte[]? transparency = png.Transparency;

		for (int x = 0; x < width; x++)
		{
			switch (png.ColorType)
			{
				case 0:
				{
					int grey = PngRows.Sample(row, png.BitDepth, x);
					bool clear = transparency is { Length: >= 2 } && grey == ((transparency[0] << 8) | transparency[1]);
					output[x] = clear ? (byte)255 : PngRows.To8Bits(grey, png.BitDepth);
					break;
				}

				case 2:
				{
					int red = PngRows.Sample(row, png.BitDepth, x * 3);
					int green = PngRows.Sample(row, png.BitDepth, (x * 3) + 1);
					int blue = PngRows.Sample(row, png.BitDepth, (x * 3) + 2);
					bool clear = transparency is { Length: >= 6 }
								 && red == ((transparency[0] << 8) | transparency[1])
								 && green == ((transparency[2] << 8) | transparency[3])
								 && blue == ((transparency[4] << 8) | transparency[5]);

					output[x * 3] = clear ? (byte)255 : PngRows.To8Bits(red, png.BitDepth);
					output[(x * 3) + 1] = clear ? (byte)255 : PngRows.To8Bits(green, png.BitDepth);
					output[(x * 3) + 2] = clear ? (byte)255 : PngRows.To8Bits(blue, png.BitDepth);
					break;
				}

				case 3:
				{
					int index = PngRows.Sample(row, png.BitDepth, x);
					byte[] palette = png.Palette!;

					// An index past the palette's end is an error the specification lets decoders treat as black
					bool inPalette = (index * 3) + 2 < palette.Length;
					int alpha = transparency is not null && index < transparency.Length ? transparency[index] : 255;

					output[x * 3] = PngRows.OverWhite(inPalette ? palette[index * 3] : 0, alpha);
					output[(x * 3) + 1] = PngRows.OverWhite(inPalette ? palette[(index * 3) + 1] : 0, alpha);
					output[(x * 3) + 2] = PngRows.OverWhite(inPalette ? palette[(index * 3) + 2] : 0, alpha);
					break;
				}

				case 4:
				{
					int grey = PngRows.To8Bits(PngRows.Sample(row, png.BitDepth, x * 2), png.BitDepth);
					int alpha = PngRows.To8Bits(PngRows.Sample(row, png.BitDepth, (x * 2) + 1), png.BitDepth);
					output[x] = PngRows.OverWhite(grey, alpha);
					break;
				}

				default:
				{
					int alpha = PngRows.To8Bits(PngRows.Sample(row, png.BitDepth, (x * 4) + 3), png.BitDepth);

					for (int channel = 0; channel < 3; channel++)
					{
						int value = PngRows.To8Bits(PngRows.Sample(row, png.BitDepth, (x * 4) + channel), png.BitDepth);
						output[(x * 3) + channel] = PngRows.OverWhite(value, alpha);
					}

					break;
				}
			}
		}
	}

	/// <summary>
	/// Reads a sample from an unfiltered row: packed from the high bits for depths below 8, two bytes, most
	/// significant first, for 16.
	/// </summary>
	/// <param name="row">The row.</param>
	/// <param name="bitDepth">The bits in each sample.</param>
	/// <param name="index">The sample's number in the row.</param>
	/// <returns>The sample's value.</returns>
	private static int Sample(ReadOnlySpan<byte> row, int bitDepth, int index)
	{
		switch (bitDepth)
		{
			case 8:
				return row[index];

			case 16:
				return (row[index * 2] << 8) | row[(index * 2) + 1];

			default:
				int bit = index * bitDepth;
				int shift = 8 - bitDepth - (bit % 8);

				return (row[bit / 8] >> shift) & ((1 << bitDepth) - 1);
		}
	}

	/// <summary>
	/// Scales a sample to 8 bits, so its lowest value is 0 and its highest 255.
	/// </summary>
	/// <param name="value">The sample.</param>
	/// <param name="bitDepth">Its bits.</param>
	/// <returns>The 8-bit value.</returns>
	private static byte To8Bits(int value, int bitDepth)
	{
		return bitDepth switch
		{
			8  => (byte)value,
			16 => (byte)(((value * 255) + 32767) / 65535),
			_  => (byte)(value * 255 / ((1 << bitDepth) - 1)),
		};
	}

	/// <summary>
	/// Lays a value over white paper.
	/// </summary>
	/// <param name="value">The 8-bit value.</param>
	/// <param name="alpha">Its opacity, 0 clear to 255 opaque.</param>
	/// <returns>What shows on white paper.</returns>
	private static byte OverWhite(int value, int alpha)
	{
		return (byte)(((value * alpha) + (255 * (255 - alpha)) + 127) / 255);
	}
}
