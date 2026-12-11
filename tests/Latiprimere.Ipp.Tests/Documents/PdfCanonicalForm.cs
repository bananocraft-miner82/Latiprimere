using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Xunit;

namespace Latiprimere.Ipp.Tests.Documents;

/// <summary>
/// A PDF from Latiprimere's writer in a form that doesn't depend on how zlib compressed it: each object in order, its
/// Flate streams inflated, and every length and offset that compression changes left out. Two PDFs with the same
/// canonical form have the same objects, the same dictionaries and the same data, byte for byte (ADR 0078, D10).
/// Only for PDFs that writer made, whose layout it knows.
/// </summary>
internal static partial class PdfCanonicalForm
{
	/// <summary>
	/// Works out a PDF's canonical form, and hashes it.
	/// </summary>
	/// <param name="pdf">The PDF.</param>
	/// <returns>The SHA-256 of its canonical form, in lower-case hexadecimal.</returns>
	public static string Hash(byte[] pdf)
	{
		return Convert.ToHexStringLower(SHA256.HashData(Encoding.Latin1.GetBytes(PdfCanonicalForm.Of(pdf))));
	}

	/// <summary>
	/// Works out a PDF's canonical form.
	/// </summary>
	/// <param name="pdf">The PDF.</param>
	/// <returns>The header, then a line for each object, then the trailer's dictionary.</returns>
	public static string Of(byte[] pdf)
	{
		string file = Encoding.Latin1.GetString(pdf);
		StringBuilder canonical = new StringBuilder();
		HashSet<string> lengthObjects = [];

		int position = file.IndexOf("\n1 0 obj\n", StringComparison.Ordinal) + 1;
		Assert.True(position > 0);
		canonical.Append(file.AsSpan(0, position));

		while (true)
		{
			Match header = PdfCanonicalForm.ObjectHeaderPattern().Match(file, position);

			if (!header.Success || header.Index != position)
			{
				break;
			}

			string number = header.Groups["number"].Value;
			int bodyStart = header.Index + header.Length;
			int streamAt = file.IndexOf(">>\nstream\n", bodyStart, StringComparison.Ordinal);
			int endAt = file.IndexOf("\nendobj\n", bodyStart, StringComparison.Ordinal);
			Assert.True(endAt > 0);

			if (streamAt >= 0 && streamAt < endAt)
			{
				string dictionary = file[bodyStart..(streamAt + 2)];
				Match length = PdfCanonicalForm.LengthPattern().Match(dictionary);
				Assert.True(length.Success);

				int dataLength;

				if (length.Groups["indirect"].Success)
				{
					string lengthNumber = length.Groups["value"].Value;
					lengthObjects.Add(lengthNumber);
					Match value = Regex.Match(file, "\n" + lengthNumber + " 0 obj\n(?<value>[0-9]+)\nendobj\n");
					Assert.True(value.Success);
					dataLength = int.Parse(value.Groups["value"].Value, CultureInfo.InvariantCulture);
				}
				else
				{
					dataLength = int.Parse(length.Groups["value"].Value, CultureInfo.InvariantCulture);
				}

				int dataStart = streamAt + ">>\nstream\n".Length;
				byte[] data = pdf.AsSpan(dataStart, dataLength).ToArray();

				if (dictionary.Contains("/Filter /FlateDecode", StringComparison.Ordinal))
				{
					using ZLibStream inflater = new ZLibStream(new MemoryStream(data), CompressionMode.Decompress);
					using MemoryStream inflated = new MemoryStream();
					inflater.CopyTo(inflated);
					data = inflated.ToArray();
				}

				canonical.Append(number).Append(" stream ")
						 .Append(PdfCanonicalForm.LengthPattern().Replace(dictionary, "/Length *"))
						 .Append(' ').Append(Convert.ToHexStringLower(SHA256.HashData(data))).Append('\n');

				position = dataStart + dataLength + "\nendstream\nendobj\n".Length;
				Assert.Equal("\nendstream\nendobj\n", file.Substring(dataStart + dataLength, "\nendstream\nendobj\n".Length));
			}
			else
			{
				string body = file[bodyStart..endAt];
				canonical.Append(number).Append(" obj ").Append(lengthObjects.Contains(number) ? "*" : body).Append('\n');
				position = endAt + "\nendobj\n".Length;
			}
		}

		// The cross-reference table holds only offsets; the trailer's dictionary doesn't
		int trailerAt = file.IndexOf("trailer\n", position, StringComparison.Ordinal);
		int startXrefAt = file.IndexOf("\nstartxref\n", position, StringComparison.Ordinal);
		Assert.True(file.AsSpan(position).StartsWith("xref\n", StringComparison.Ordinal));
		Assert.True(trailerAt > 0 && startXrefAt > trailerAt);
		canonical.Append(file.AsSpan(trailerAt, startXrefAt - trailerAt));

		return canonical.ToString();
	}

	/// <summary>An object's header, such as <c>12 0 obj</c>.</summary>
	[GeneratedRegex(@"(?<number>[0-9]+) 0 obj\n")]
	private static partial Regex ObjectHeaderPattern();

	/// <summary>A stream's length, direct or indirect.</summary>
	[GeneratedRegex(@"/Length (?<value>[0-9]+)(?<indirect> 0 R)?")]
	private static partial Regex LengthPattern();
}
