using System.Buffers.Binary;

namespace Latiprimere;

/// <summary>
/// Writes in a JPEG how large it is on paper, as an encoder that is only given pixels can't.
/// </summary>
internal static class JpegDensity
{
	/// <summary>How long the start of a JPEG is, before its first segment.</summary>
	private const int StartLength = 2;

	/// <summary>How long JFIF's segment is without a small picture, with its marker.</summary>
	private const int SegmentLength = 18;

	/// <summary>Where the density is in it: its unit, and dots across and down.</summary>
	private const int DensityStart = 11;

	/// <summary>JFIF's unit for dots per inch.</summary>
	private const byte DotsPerInch = 1;

	/// <summary>
	/// Gives a JPEG its resolution.
	/// </summary>
	/// <param name="jpeg">The JPEG, which may be changed.</param>
	/// <param name="dpiX">Dots per inch across.</param>
	/// <param name="dpiY">Dots per inch down.</param>
	/// <returns>The JPEG, with JFIF's segment first.</returns>
	/// <exception cref="ArgumentException">It isn't a JPEG.</exception>
	public static byte[] Set(byte[] jpeg, double dpiX, double dpiY)
	{
		ArgumentNullException.ThrowIfNull(jpeg);

		if (jpeg is not [0xFF, 0xD8, ..])
		{
			throw new ArgumentException(null, nameof(jpeg));
		}

		Span<byte> segment = jpeg.AsSpan(JpegDensity.StartLength);

		if (segment.Length < JpegDensity.SegmentLength || segment is not [0xFF, 0xE0, ..] || !segment[4..].StartsWith("JFIF\0"u8))
		{
			// JFIF 1.2, with no small picture
			jpeg = [.. jpeg.AsSpan(0, JpegDensity.StartLength), 0xFF, 0xE0, 0, 16, .. "JFIF\0"u8, 1, 2, 0, 0, 0, 0, 0, 0, 0, .. segment];
			segment = jpeg.AsSpan(JpegDensity.StartLength);
		}

		segment[JpegDensity.DensityStart] = JpegDensity.DotsPerInch;
		BinaryPrimitives.WriteUInt16BigEndian(segment[(JpegDensity.DensityStart + 1)..], JpegDensity.ToDots(dpiX));
		BinaryPrimitives.WriteUInt16BigEndian(segment[(JpegDensity.DensityStart + 3)..], JpegDensity.ToDots(dpiY));

		return jpeg;
	}

	/// <summary>
	/// Rounds a resolution to one JFIF can hold.
	/// </summary>
	/// <param name="dpi">The resolution.</param>
	/// <returns>The dots.</returns>
	private static ushort ToDots(double dpi)
	{
		return (ushort)Math.Clamp(Math.Round(dpi), 1, ushort.MaxValue);
	}
}
