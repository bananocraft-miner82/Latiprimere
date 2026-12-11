using Latiprimere.Ipp.Documents;
using Xunit;

namespace Latiprimere.Ipp.Tests.Documents;

/// <summary>
/// What Latiprimere.Ipp's PDFs hold, pinned as it was before <c>Latiprimere.Documents</c> extended the shared writer,
/// so its new abilities can't change a page that printing makes (ADR 0078, D10). Each case is compared through
/// <see cref="PdfCanonicalForm"/>, so a zlib that compresses differently, on another runtime, doesn't count as a
/// change; anything else in the file does.
/// </summary>
public sealed class PdfWriterOutputTests
{
	/// <summary>
	/// Each case, and the hash of its canonical form when the writer was shared (2026-12-10). A difference here means
	/// a document Latiprimere prints today now comes out differently: find why before changing the hash.
	/// </summary>
	public static TheoryData<string, string> Cases
	{
		get
		{
			return new TheoryData<string, string>
			{
				{ "every drawing operation", "35a668471dd634bb6a72264b0ef5bd752ed1b8cd1aa2b6f93aa0a69774139937" },
				{ "header comments and rotation", "664236498e59db09250d61de47732024403e119dafdb0cbbe3a83dab8cc7ee2c" },
				{ "text laid out", "e1177af07f2ada2933a146ee0b863551d547e53e4e6751a72f8bb481caed97c5" },
				{ "a PNG placed on paper", "f1ebb27c21f6385470df8d70c62cc1a75744fbe5863e00d7b1d9f9ffb65059da" },
				{ "a JPEG placed on paper", "c982191bd72d488dce3aee95f4c640474a2440a8cad5210fbfd015611145ee76" },
			};
		}
	}

	[Theory]
	[MemberData(nameof(PdfWriterOutputTests.Cases))]
	public void GivenADocumentLatiprimereIppWritesWhenWrittenThenItIsUnchanged(string name, string expectedHash)
	{
		// Arrange (provided by MemberData above)

		// Act
		byte[] pdf = PdfWriterOutputTests.Write(name);

		// Assert — the whole hash in the message, so a deliberate change can be pinned again
		string hash = PdfCanonicalForm.Hash(pdf);
		Assert.True(hash == expectedHash, $"The canonical form's hash is {hash}");
	}

	/// <summary>
	/// Writes one case's PDF.
	/// </summary>
	/// <param name="name">The case.</param>
	/// <returns>The PDF.</returns>
	private static byte[] Write(string name)
	{
		switch (name)
		{
			case "every drawing operation":
				return PdfWriterOutputTests.WriteWithWriter([], 0, writer =>
				{
					writer.DrawImage(PdfWriterOutputTests.GreyImage(), 10, 20, 200, 100);
					writer.DrawImage(PdfWriterOutputTests.ColourImage(), new PdfMatrix(0, 50, -80, 0, 300, 40));
					writer.DrawText("Fish & chips (£4.50) \\ café", 30, 250, 11);
					writer.FillRectangle(20, 300, 40, 30, 0.5, 0.5, 0.5);
					writer.FillRectangle(80, 300, 40, 30, 1, 0.25, 0);
					writer.StrokeRectangle(140, 300, 40, 30, 1.5);
					writer.DrawLine(10, 400, 300, 420.12345, 0.75);
				});

			case "header comments and rotation":
				return PdfWriterOutputTests.WriteWithWriter(["PCLm 1.0"], 90, writer =>
				{
					writer.DrawImage(PdfWriterOutputTests.ColourImage(), 0, 0, 400, 300);
					writer.EndPage();
					writer.BeginPage(400, 300);
					writer.DrawText("Second page", 72, 72, 10);
				});

			case "text laid out":
				return TextDocumentConverter.ToPdf(PrintContent.FromText("First line\twith a tab\nSecond line, long enough to wrap " + new string('x', 120) + "\fA third page"), MediaSize.A4, PrintOptions.Default).Pdf.ToArray();

			case "a PNG placed on paper":
				byte[] png = PngTestEncoder.Encode(64, 48, 2, 8, ImageTestData.Quadrant);
				return ImageDocumentConverter.ToPdf(PrintContent.FromPng(new MemoryStream(png)), MediaSize.A4, PrintOptions.Default).Pdf.ToArray();

			case "a JPEG placed on paper":
				return ImageDocumentConverter.ToPdf(PrintContent.FromJpeg(new MemoryStream(ImageTestData.QuadrantsJpeg())), MediaSize.Letter, PrintOptions.Default).Pdf.ToArray();

			default:
				throw new ArgumentOutOfRangeException(nameof(name), name, null);
		}
	}

	/// <summary>
	/// Writes a one- or two-page document with the writer itself.
	/// </summary>
	/// <param name="headerComments">The comments after the version line.</param>
	/// <param name="rotation">The pages' rotation.</param>
	/// <param name="draw">Draws on the first page, and may end it and start another.</param>
	/// <returns>The PDF.</returns>
	private static byte[] WriteWithWriter(IReadOnlyList<string> headerComments, int rotation, Action<PdfDocumentWriter> draw)
	{
		using MemoryStream output = new MemoryStream();

		using (PdfDocumentWriter writer = new PdfDocumentWriter(output, headerComments))
		{
			writer.PageRotation = rotation;
			writer.BeginPage(595, 842);
			draw(writer);
			writer.EndPage();
			writer.Complete();
		}

		return output.ToArray();
	}

	/// <summary>
	/// Makes a grey image compressed with Flate.
	/// </summary>
	/// <returns>The image.</returns>
	private static PdfImage GreyImage()
	{
		return new PdfImage
		{
			Width      = 16,
			Height     = 8,
			ColorSpace = PdfColorSpace.Gray,
			Encoding   = PdfStreamEncoding.Flate,
			WriteData  = stream =>
			{
				for (int i = 0; i < 16 * 8; i++)
				{
					stream.WriteByte((byte)(i * 2));
				}
			}
		};
	}

	/// <summary>
	/// Makes a colour image, run-length encoded.
	/// </summary>
	/// <returns>The image.</returns>
	private static PdfImage ColourImage()
	{
		return new PdfImage
		{
			Width      = 8,
			Height     = 8,
			ColorSpace = PdfColorSpace.Rgb,
			Encoding   = PdfStreamEncoding.RunLength,
			WriteData  = stream =>
			{
				for (int y = 0; y < 8; y++)
				{
					for (int x = 0; x < 8; x++)
					{
						stream.Write(ImageTestData.Quadrant(x * 4, y * 3).Select(value => (byte)value).ToArray());
					}
				}
			}
		};
	}
}
