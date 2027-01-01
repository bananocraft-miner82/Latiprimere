using System.Globalization;
using System.Text;

namespace Latiprimere.Testing.Fixtures;

/// <summary>
/// Makes small PDFs from their objects, for tests of what a real file rarely has.
/// </summary>
public static class PdfFile
{
	/// <summary>
	/// Puts objects together as a PDF.
	/// </summary>
	/// <param name="objects">The objects, numbered from 1. The first is the catalog.</param>
	/// <returns>The PDF.</returns>
	public static byte[] Create(params IReadOnlyList<string> objects)
	{
		StringBuilder pdf = new StringBuilder("%PDF-1.7\n");
		List<int> offsets = PdfFile.AppendObjects(pdf, objects, 1);
		int xref = pdf.Length;
		pdf.Append(CultureInfo.InvariantCulture, $"xref\n0 {objects.Count + 1}\n0000000000 65535 f \n");

		foreach (int offset in offsets)
		{
			pdf.Append(CultureInfo.InvariantCulture, $"{offset:D10} 00000 n \n");
		}

		pdf.Append(CultureInfo.InvariantCulture, $"trailer\n<</Size {objects.Count + 1}/Root 1 0 R>>\nstartxref\n{xref}\n%%EOF\n");

		return Encoding.Latin1.GetBytes(pdf.ToString());
	}

	/// <summary>
	/// Puts objects together as a PDF whose dictionaries are compressed into one stream, as most programs write them.
	/// </summary>
	/// <param name="dictionaries">The objects that go in that stream, numbered from 1. The first is the catalog.</param>
	/// <param name="streams">The objects that are streams, numbered on from them.</param>
	/// <returns>The PDF.</returns>
	public static byte[] CreateCompressed(IReadOnlyList<string> dictionaries, IReadOnlyList<string> streams)
	{
		StringBuilder numbers = new StringBuilder();
		StringBuilder bodies = new StringBuilder();

		for (int index = 0; index < dictionaries.Count; index++)
		{
			numbers.Append(CultureInfo.InvariantCulture, $"{index + 1} {bodies.Length} ");
			bodies.Append(dictionaries[index]).Append('\n');
		}

		using MemoryStream compressed = new MemoryStream();

		using (System.IO.Compression.ZLibStream zlib = new System.IO.Compression.ZLibStream(compressed, System.IO.Compression.CompressionLevel.Optimal, leaveOpen: true))
		{
			zlib.Write(Encoding.Latin1.GetBytes($"{numbers}{bodies}"));
		}

		int holder = dictionaries.Count + streams.Count + 1;

		string held = PdfFile.Stream
		(
			Encoding.Latin1.GetString(compressed.ToArray()),
			string.Create(CultureInfo.InvariantCulture, $"/Type/ObjStm/N {dictionaries.Count}/First {numbers.Length}/Filter/FlateDecode")
		);

		StringBuilder pdf = new StringBuilder("%PDF-1.7\n");
		List<int> offsets = PdfFile.AppendObjects(pdf, [.. streams, held], dictionaries.Count + 1);
		int xref = pdf.Length;

		// Each entry: what kind, then where: in the stream (2), or in the file (1)
		StringBuilder entries = new StringBuilder("00 00000000 0000\n");

		for (int index = 0; index < dictionaries.Count; index++)
		{
			entries.Append(CultureInfo.InvariantCulture, $"02 {holder:X8} {index:X4}\n");
		}

		foreach (int offset in offsets.Append(xref))
		{
			entries.Append(CultureInfo.InvariantCulture, $"01 {offset:X8} 0000\n");
		}

		string table = PdfFile.Stream
		(
			entries.Append('>').ToString(),
			string.Create(CultureInfo.InvariantCulture, $"/Type/XRef/Size {holder + 2}/W[1 4 2]/Root 1 0 R/Filter/ASCIIHexDecode")
		);

		pdf.Append(CultureInfo.InvariantCulture, $"{holder + 1} 0 obj\n{table}\nendobj\nstartxref\n{xref}\n%%EOF\n");

		return Encoding.Latin1.GetBytes(pdf.ToString());
	}

	/// <summary>
	/// Makes a stream object.
	/// </summary>
	/// <param name="data">What it holds.</param>
	/// <param name="entries">Its dictionary's entries, but its length.</param>
	/// <returns>The object.</returns>
	public static string Stream(string data, string entries = "")
	{
		ArgumentNullException.ThrowIfNull(data);

		return string.Create(CultureInfo.InvariantCulture, $"<<{entries}/Length {data.Length}>>stream\n{data}\nendstream");
	}

	/// <summary>
	/// Reads a PDF as text, with its compressed streams unpacked after it, to look for what its pages say.
	/// </summary>
	/// <param name="pdf">The PDF.</param>
	/// <returns>The text, a character for each byte.</returns>
	public static string ReadText(byte[] pdf)
	{
		ArgumentNullException.ThrowIfNull(pdf);

		string text = Encoding.Latin1.GetString(pdf);
		StringBuilder all = new StringBuilder(text);

		foreach (System.Text.RegularExpressions.Match start in System.Text.RegularExpressions.Regex.Matches(text, "(?<!end)stream\r?\n"))
		{
			int position = start.Index + start.Length;
			using MemoryStream compressed = new MemoryStream(pdf, position, pdf.Length - position);
			using System.IO.Compression.ZLibStream zlib = new System.IO.Compression.ZLibStream(compressed, System.IO.Compression.CompressionMode.Decompress);
			using MemoryStream unpacked = new MemoryStream();

			try
			{
				zlib.CopyTo(unpacked);
			}
			catch (InvalidDataException)
			{
				// Not compressed: it is in the text already
			}

			all.Append('\n').Append(Encoding.Latin1.GetString(unpacked.ToArray()));
		}

		return all.ToString();
	}

	/// <summary>
	/// Appends objects.
	/// </summary>
	/// <param name="pdf">The PDF so far.</param>
	/// <param name="objects">The objects.</param>
	/// <param name="first">The first one's number.</param>
	/// <returns>Where each starts.</returns>
	private static List<int> AppendObjects(StringBuilder pdf, IReadOnlyList<string> objects, int first)
	{
		List<int> offsets = [];

		for (int index = 0; index < objects.Count; index++)
		{
			offsets.Add(pdf.Length);
			pdf.Append(CultureInfo.InvariantCulture, $"{first + index} 0 obj\n{objects[index]}\nendobj\n");
		}

		return offsets;
	}
}
