using System.Buffers.Binary;

namespace Latiprimere.Demo.ViewModels.Printing;

/// <summary>
/// Reads an image's size in pixels from its PNG or JPEG header, without decoding it, to place it in the preview.
/// </summary>
internal static class ImageHeader
{
	private const int PngWidthOffset = 16;  // The width in the PNG's first chunk, IHDR
	private const int PngHeightOffset = 20; // The height after it
	private const byte Marker = 0xFF;       // Starts every JPEG marker
	private const byte StartOfImage = 0xD8; // A JPEG's first marker

	private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

	/// <summary>
	/// Reads the size.
	/// </summary>
	/// <param name="bytes">The image file.</param>
	/// <returns>The width and height in pixels, or null when the file isn't a PNG or JPEG the demo can read.</returns>
	public static (int Width, int Height)? TryRead(ReadOnlySpan<byte> bytes)
	{
		if (bytes.Length >= ImageHeader.PngHeightOffset + 4 && bytes[..ImageHeader.PngSignature.Length].SequenceEqual(ImageHeader.PngSignature))
		{
			return (
				BinaryPrimitives.ReadInt32BigEndian(bytes[ImageHeader.PngWidthOffset..]),
				BinaryPrimitives.ReadInt32BigEndian(bytes[ImageHeader.PngHeightOffset..]));
		}

		return bytes.Length > 2 && bytes[0] == ImageHeader.Marker && bytes[1] == ImageHeader.StartOfImage
			? ImageHeader.TryReadJpeg(bytes)
			: null;
	}

	/// <summary>
	/// Finds a JPEG's frame header, which gives its size, walking its segments.
	/// </summary>
	/// <param name="bytes">The JPEG.</param>
	/// <returns>The width and height, or null when there is no frame header.</returns>
	private static (int Width, int Height)? TryReadJpeg(ReadOnlySpan<byte> bytes)
	{
		int position = 2;

		while (position + 9 < bytes.Length)
		{
			if (bytes[position] != ImageHeader.Marker)
			{
				return null;
			}

			byte marker = bytes[position + 1];
			int length = BinaryPrimitives.ReadUInt16BigEndian(bytes[(position + 2)..]);

			// SOF0 to SOF15 give the frame's size, but for C4 (Huffman tables), C8 (reserved) and CC (arithmetic coding)
			if (marker is >= 0xC0 and <= 0xCF and not 0xC4 and not 0xC8 and not 0xCC)
			{
				return (
					BinaryPrimitives.ReadUInt16BigEndian(bytes[(position + 7)..]),
					BinaryPrimitives.ReadUInt16BigEndian(bytes[(position + 5)..]));
			}

			position += 2 + length;
		}

		return null;
	}
}
