using System.Buffers.Binary;
using System.Globalization;
using System.Text;

namespace Latiprimere.FakeEsclScanner;

/// <summary>
/// Makes the pages a fake scanner gives: real JPEGs and PDFs of the size, resolution and colours asked for, each page
/// one even shade of its own, so pages can be told apart and put in order.
/// </summary>
/// <remarks>
/// The JPEGs are written here, in the baseline format of ITU-T T.81, so the fake needs no image library. As every 8 by
/// 8 block has the same shade, each takes 2 bits: an A4 page at 300 dpi is about 34 KB in grey.
/// </remarks>
public static class FakePages
{
	/// <summary>How many shades there are before they start again.</summary>
	public const int ShadeCount = 16;

	private const int DarkestCoefficient = 16; // The first of the 16 values a 5-bit coefficient has above 0
	private const int CoefficientBits = 5;     // How many bits each is written in

	/// <summary>
	/// Gets the grey a page is, once decoded, give or take one for the decoder's rounding.
	/// </summary>
	/// <param name="number">The page's number, from 1.</param>
	/// <returns>The grey, from 0 for black to 255 for white.</returns>
	public static int GetShade(int number)
	{
		// The coefficient is multiplied by the quantisation table's 16 and divided by 8, then moved up by 128
		return 128 + (FakePages.GetCoefficient(number) * 2);
	}

	/// <summary>
	/// Makes a JPEG.
	/// </summary>
	/// <param name="number">The page's number, from 1, which decides its shade.</param>
	/// <param name="width">The width in pixels.</param>
	/// <param name="height">The height in pixels.</param>
	/// <param name="xResolution">The dots per inch across, written in the file.</param>
	/// <param name="yResolution">The dots per inch down, written in the file.</param>
	/// <param name="isColor">Whether it has three colour components rather than one.</param>
	/// <returns>The file.</returns>
	public static byte[] CreateJpeg(int number, int width, int height, int xResolution, int yResolution, bool isColor)
	{
		int components = isColor ? 3 : 1;
		using MemoryStream file = new MemoryStream();
		file.Write([0xFF, 0xD8]);

		// JFIF: version 1.1, in dots per inch, no thumbnail
		FakePages.WriteSegment(file, 0xE0, [.. "JFIF\0"u8, 1, 1, 1, .. FakePages.ToBytes(xResolution), .. FakePages.ToBytes(yResolution), 0, 0]);
		FakePages.WriteSegment(file, 0xDB, [0, .. Enumerable.Repeat((byte)16, 64)]);

		// Baseline, 8 bits, each component at full size with the one quantisation table
		List<byte> frame = [8, .. FakePages.ToBytes(height), .. FakePages.ToBytes(width), (byte)components];
		List<byte> scan = [(byte)components];

		for (byte component = 1; component <= components; component++)
		{
			frame.AddRange([component, 0x11, 0]);
			scan.AddRange([component, 0]);
		}

		FakePages.WriteSegment(file, 0xC0, frame.ToArray());

		// Two codes for the first coefficient, 0 for "as the last block" and 10 for a 5-bit difference; one for the
		// others, 0 for "all zero"
		FakePages.WriteSegment(file, 0xC4, [0x00, 1, 1, .. new byte[14], 0, FakePages.CoefficientBits]);
		FakePages.WriteSegment(file, 0xC4, [0x10, 1, .. new byte[15], 0]);
		FakePages.WriteSegment(file, 0xDA, [.. scan, 0, 63, 0]);

		// The first block sets the grey: code 10, the coefficient, then 0. Every other bit is 0: the other blocks are as
		// the last, and the colour components have no colour
		long blocks = (long)((width + 7) / 8) * ((height + 7) / 8);
		long bits = (blocks * 2 * components) + 1 + FakePages.CoefficientBits;
		byte[] data = new byte[(bits + 7) / 8];
		data[0] = (byte)(0x80 | (FakePages.GetCoefficient(number) << 1));

		// The last byte is filled up with ones; none can be 0xFF, which would need a zero after it
		data[^1] |= (byte)((1 << (int)((data.Length * 8L) - bits)) - 1);
		file.Write(data);
		file.Write([0xFF, 0xD9]);

		return file.ToArray();
	}

	/// <summary>
	/// Makes a PDF with a page for each JPEG, filling it.
	/// </summary>
	/// <param name="jpegs">The pages.</param>
	/// <param name="width">Each one's width in pixels.</param>
	/// <param name="height">Each one's height in pixels.</param>
	/// <param name="settings">How the scan was asked for, which gives the pages' size.</param>
	/// <returns>The file.</returns>
	internal static byte[] CreatePdf(IReadOnlyList<byte[]> jpegs, int width, int height, FakeScanSettings settings)
	{
		using MemoryStream file = new MemoryStream();
		List<long> offsets = new List<long>();
		string box = string.Create(CultureInfo.InvariantCulture, $"{settings.Width * 72.0 / FakeScanSettings.UnitsPerInch:0.##} {settings.Height * 72.0 / FakeScanSettings.UnitsPerInch:0.##}");
		string colorSpace = settings.ColorMode == "RGB24" ? "DeviceRGB" : "DeviceGray";
		string kids = string.Join(' ', Enumerable.Range(0, jpegs.Count).Select(index => $"{(index * 3) + 3} 0 R"));

		FakePages.WriteText(file, "%PDF-1.4\n");
		FakePages.WriteObject(file, offsets, "<< /Type /Catalog /Pages 2 0 R >>", null);
		FakePages.WriteObject(file, offsets, $"<< /Type /Pages /Kids [{kids}] /Count {jpegs.Count} >>", null);

		foreach (byte[] jpeg in jpegs)
		{
			int page = offsets.Count + 1;
			byte[] drawing = Encoding.ASCII.GetBytes($"{box.Replace(" ", " 0 0 ", StringComparison.Ordinal)} 0 0 cm /Page Do");
			FakePages.WriteObject(file, offsets, $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {box}] /Contents {page + 1} 0 R /Resources << /XObject << /Page {page + 2} 0 R >> >> >>", null);
			FakePages.WriteObject(file, offsets, $"<< /Length {drawing.Length} >>", drawing);
			FakePages.WriteObject(file, offsets, $"<< /Type /XObject /Subtype /Image /Width {width} /Height {height} /ColorSpace /{colorSpace} /BitsPerComponent 8 /Filter /DCTDecode /Length {jpeg.Length} >>", jpeg);
		}

		long start = file.Position;
		FakePages.WriteText(file, $"xref\n0 {offsets.Count + 1}\n0000000000 65535 f \n");

		foreach (long offset in offsets)
		{
			FakePages.WriteText(file, string.Create(CultureInfo.InvariantCulture, $"{offset:D10} 00000 n \n"));
		}

		FakePages.WriteText(file, $"trailer\n<< /Size {offsets.Count + 1} /Root 1 0 R >>\nstartxref\n{start}\n%%EOF\n");

		return file.ToArray();
	}

	/// <summary>
	/// Gets the coefficient that gives a page its shade.
	/// </summary>
	/// <param name="number">The page's number, from 1.</param>
	/// <returns>The coefficient, from 16 to 31.</returns>
	private static int GetCoefficient(int number)
	{
		return FakePages.DarkestCoefficient + ((number - 1) % FakePages.ShadeCount);
	}

	/// <summary>
	/// Writes a JPEG segment.
	/// </summary>
	/// <param name="file">The file.</param>
	/// <param name="marker">The segment's marker, after 0xFF.</param>
	/// <param name="content">What it holds.</param>
	private static void WriteSegment(MemoryStream file, byte marker, byte[] content)
	{
		file.Write([0xFF, marker, .. FakePages.ToBytes(content.Length + 2)]);
		file.Write(content);
	}

	/// <summary>
	/// Writes a number as JPEG has it.
	/// </summary>
	/// <param name="value">The number.</param>
	/// <returns>Its two bytes, the high one first.</returns>
	private static byte[] ToBytes(int value)
	{
		byte[] bytes = new byte[2];
		BinaryPrimitives.WriteUInt16BigEndian(bytes, checked((ushort)value));

		return bytes;
	}

	/// <summary>
	/// Writes a PDF object, numbered in order from 1.
	/// </summary>
	/// <param name="file">The file.</param>
	/// <param name="offsets">Where each object starts, which this one's is added to.</param>
	/// <param name="dictionary">Its dictionary.</param>
	/// <param name="stream">Its stream, or <see langword="null"/>.</param>
	private static void WriteObject(MemoryStream file, List<long> offsets, string dictionary, byte[]? stream)
	{
		offsets.Add(file.Position);
		FakePages.WriteText(file, $"{offsets.Count} 0 obj\n{dictionary}\n");

		if (stream is not null)
		{
			FakePages.WriteText(file, "stream\n");
			file.Write(stream);
			FakePages.WriteText(file, "\nendstream\n");
		}

		FakePages.WriteText(file, "endobj\n");
	}

	/// <summary>
	/// Writes text.
	/// </summary>
	/// <param name="file">The file.</param>
	/// <param name="text">The text, in ASCII.</param>
	private static void WriteText(MemoryStream file, string text)
	{
		file.Write(Encoding.ASCII.GetBytes(text));
	}
}
