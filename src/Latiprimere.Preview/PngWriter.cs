using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using Latiprimere.Ipp.Documents;
using Latiprimere.Rendering;

namespace Latiprimere.Preview;

/// <summary>
/// Writes pixels as a PNG, with no image library: 8-bit grey or 8-bit RGB, each row filtered the way that compresses
/// best by PNG's usual rule, compressed with zlib (ADR 0074, D6).
/// </summary>
internal static class PngWriter
{
	private const byte GreyColourType = 0;     // PNG's colour type for grey
	private const byte RgbColourType = 2;      // PNG's colour type for red, green and blue
	private const byte BitDepth = 8;           // Bits a sample
	private const int ChunkOverhead = 12;      // A chunk's length, type and CRC
	private const int FilterCount = 5;         // None, Sub, Up, Average and Paeth
	private const int BytesPerColour = 4;      // B, G, R and unused, in Bgra32

	private static readonly byte[] Signature = [0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A];

	/// <summary>
	/// Writes an image as a PNG.
	/// </summary>
	/// <param name="output">Where the PNG goes.</param>
	/// <param name="pixels">The rows, top to bottom.</param>
	/// <param name="width">The width in pixels.</param>
	/// <param name="height">The height in pixels.</param>
	/// <param name="stride">The bytes from one row to the next.</param>
	/// <param name="pixelFormat">How the pixels are laid out: grey, or B, G, R and unused.</param>
	internal static void Write(Stream output, ReadOnlySpan<byte> pixels, int width, int height, int stride, RasterPixelFormat pixelFormat)
	{
		bool isGrey = pixelFormat == RasterPixelFormat.Gray8;
		int bytesPerPixel = isGrey ? 1 : 3;
		int rowBytes = width * bytesPerPixel;

		output.Write(PngWriter.Signature);

		Span<byte> header = stackalloc byte[13];
		BinaryPrimitives.WriteInt32BigEndian(header, width);
		BinaryPrimitives.WriteInt32BigEndian(header[4..], height);
		header[8] = PngWriter.BitDepth;
		header[9] = isGrey ? PngWriter.GreyColourType : PngWriter.RgbColourType;
		header[10] = 0; // Deflate
		header[11] = 0; // Adaptive filtering
		header[12] = 0; // Not interlaced
		PngWriter.WriteChunk(output, "IHDR", header);

		using (MemoryStream compressed = new MemoryStream())
		{
			using (ZLibStream zlib = new ZLibStream(compressed, CompressionLevel.Optimal, leaveOpen: true))
			{
				byte[] previous = new byte[rowBytes];
				byte[] current = new byte[rowBytes];
				byte[] filtered = new byte[(rowBytes + 1) * PngWriter.FilterCount];

				for (int row = 0; row < height; row++)
				{
					ReadOnlySpan<byte> source = pixels.Slice(row * stride, width * (isGrey ? 1 : PngWriter.BytesPerColour));

					if (isGrey)
					{
						source.CopyTo(current);
					}
					else
					{
						PngWriter.ToRgb(source, current);
					}

					zlib.Write(PngWriter.Filter(current, previous, bytesPerPixel, filtered));
					(previous, current) = (current, previous);
				}
			}

			PngWriter.WriteChunk(output, "IDAT", compressed.GetBuffer().AsSpan(0, (int)compressed.Length));
		}

		PngWriter.WriteChunk(output, "IEND", []);
	}

	/// <summary>
	/// Filters a row each of PNG's five ways and keeps the one whose bytes, read as signed, add up to least: the
	/// heuristic the PNG specification suggests.
	/// </summary>
	/// <param name="row">The row.</param>
	/// <param name="above">The row above, zeros for the first.</param>
	/// <param name="bytesPerPixel">Bytes a pixel.</param>
	/// <param name="scratch">Room for the five filtered rows, each with its filter byte.</param>
	/// <returns>The chosen row, starting with its filter byte.</returns>
	internal static ReadOnlySpan<byte> Filter(ReadOnlySpan<byte> row, ReadOnlySpan<byte> above, int bytesPerPixel, Span<byte> scratch)
	{
		int length = row.Length + 1;
		int best = 0;
		long bestSum = long.MaxValue;

		for (int filter = 0; filter < PngWriter.FilterCount; filter++)
		{
			Span<byte> output = scratch.Slice(filter * length, length);
			output[0] = (byte)filter;
			long sum = 0;

			for (int x = 0; x < row.Length; x++)
			{
				int left = x >= bytesPerPixel ? row[x - bytesPerPixel] : 0;
				int up = above[x];
				int upLeft = x >= bytesPerPixel ? above[x - bytesPerPixel] : 0;

				int predicted = filter switch
				{
					1 => left,
					2 => up,
					3 => (left + up) >> 1,
					4 => PngWriter.Paeth(left, up, upLeft),
					_ => 0,
				};

				byte value = (byte)(row[x] - predicted);
				output[x + 1] = value;
				sum += Math.Abs((int)(sbyte)value);
			}

			if (sum < bestSum)
			{
				bestSum = sum;
				best = filter;
			}
		}

		return scratch.Slice(best * length, length);
	}

	/// <summary>
	/// PNG's Paeth predictor: whichever of left, up and upper left is nearest to left + up − upper left.
	/// </summary>
	/// <param name="left">The byte to the left.</param>
	/// <param name="up">The byte above.</param>
	/// <param name="upLeft">The byte above and to the left.</param>
	/// <returns>The prediction.</returns>
	private static int Paeth(int left, int up, int upLeft)
	{
		int estimate = left + up - upLeft;
		int toLeft = Math.Abs(estimate - left);
		int toUp = Math.Abs(estimate - up);
		int toUpLeft = Math.Abs(estimate - upLeft);

		if (toLeft <= toUp && toLeft <= toUpLeft)
		{
			return left;
		}

		return toUp <= toUpLeft ? up : upLeft;
	}

	/// <summary>
	/// Turns a row of B, G, R and unused into R, G and B.
	/// </summary>
	/// <param name="bgra">Four bytes a pixel.</param>
	/// <param name="rgb">Three bytes a pixel.</param>
	private static void ToRgb(ReadOnlySpan<byte> bgra, Span<byte> rgb)
	{
		for (int x = 0, at = 0; x + PngWriter.BytesPerColour <= bgra.Length; x += PngWriter.BytesPerColour, at += 3)
		{
			rgb[at] = bgra[x + 2];
			rgb[at + 1] = bgra[x + 1];
			rgb[at + 2] = bgra[x];
		}
	}

	/// <summary>
	/// Writes a chunk: its length, type, data and CRC.
	/// </summary>
	/// <param name="output">Where it goes.</param>
	/// <param name="type">The chunk's four-letter type.</param>
	/// <param name="data">Its data.</param>
	private static void WriteChunk(Stream output, string type, ReadOnlySpan<byte> data)
	{
		byte[] chunk = new byte[data.Length + PngWriter.ChunkOverhead];
		BinaryPrimitives.WriteInt32BigEndian(chunk, data.Length);
		Encoding.ASCII.GetBytes(type, chunk.AsSpan(4, 4));
		data.CopyTo(chunk.AsSpan(8));
		uint crc = PngCrc.Compute(chunk.AsSpan(4, data.Length + 4));
		BinaryPrimitives.WriteUInt32BigEndian(chunk.AsSpan(data.Length + 8), crc);
		output.Write(chunk);
	}
}
