using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using Xunit;

namespace Latiprimere.Documents.Commands.Tests;

/// <summary>
/// Reads the graphics of a ZPL label as a printer would, written apart from the builder from Zebra's programming guide:
/// each <c>^GF</c>, in hexadecimal or Z64, at the position its <c>^FO</c> gives.
/// </summary>
internal static partial class ZplGraphics
{
	/// <summary>
	/// Reads a label's graphics.
	/// </summary>
	/// <param name="zpl">The label's commands.</param>
	/// <returns>Each graphic's position, bytes in a row and rows.</returns>
	public static List<(int X, int Y, int BytesPerRow, byte[] Rows)> Read(byte[] zpl)
	{
		List<(int X, int Y, int BytesPerRow, byte[] Rows)> graphics = [];

		foreach (Match field in ZplGraphics.GraphicField().Matches(Encoding.ASCII.GetString(zpl)))
		{
			int[] numbers = [.. Enumerable.Range(1, 5).Select(group => int.Parse(field.Groups[group].Value, CultureInfo.InvariantCulture))];
			string data = field.Groups[6].Value;
			byte[] rows = data.StartsWith(":Z64:", StringComparison.Ordinal) ? ZplGraphics.Inflate(data.Split(':')[2]) : Convert.FromHexString(data);

			// The bytes sent and the bytes of the graphic, 1 to 99,999
			Assert.InRange(numbers[2], 1, 99_999);
			Assert.Equal(numbers[2], numbers[3]);
			Assert.Equal(numbers[3], rows.Length);
			Assert.Equal(0, rows.Length % numbers[4]);

			graphics.Add((numbers[0], numbers[1], numbers[4], rows));
		}

		return graphics;
	}

	/// <summary>
	/// Prints a label's graphics on white.
	/// </summary>
	/// <param name="zpl">The label's commands.</param>
	/// <param name="width">The label's width in dots.</param>
	/// <param name="length">The label's length in dots.</param>
	/// <returns>The label's dots.</returns>
	public static MonochromeImage Print(byte[] zpl, int width, int length)
	{
		int bytesPerRow = (width + 7) / 8;
		byte[] label = new byte[bytesPerRow * length];

		foreach ((int x, int y, int graphicBytesPerRow, byte[] rows) in ZplGraphics.Read(zpl))
		{
			for (int index = 0; index < rows.Length * 8; index++)
			{
				int dotX = x + (index % (graphicBytesPerRow * 8));
				int dotY = y + (index / (graphicBytesPerRow * 8));

				if ((rows[index / 8] & (0x80 >> (index % 8))) != 0 && dotX < width && dotY < length)
				{
					label[(dotY * bytesPerRow) + (dotX / 8)] |= (byte)(0x80 >> (dotX % 8));
				}
			}
		}

		return MonochromeImage.FromPackedRows(label, width, length);
	}

	/// <summary>
	/// Decompresses Base64 zlib data.
	/// </summary>
	private static byte[] Inflate(string base64)
	{
		using ZLibStream inflater = new ZLibStream(new MemoryStream(Convert.FromBase64String(base64)), CompressionMode.Decompress);
		using MemoryStream output = new MemoryStream();
		inflater.CopyTo(output);

		return output.ToArray();
	}

	/// <summary>
	/// Matches a graphic's field.
	/// </summary>
	[GeneratedRegex(@"\^FO(\d+),(\d+)\^GFA,(\d+),(\d+),(\d+),([^^]*)\^FS")]
	private static partial Regex GraphicField();
}
