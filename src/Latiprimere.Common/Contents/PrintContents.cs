using System.Text;

namespace Latiprimere;

/// <summary>
/// Makes a document to print from its format and its bytes, as code that kept or received a document has them.
/// </summary>
internal static class PrintContents
{
	/// <summary>UTF-8 without a byte order mark, for text whose encoding isn't given.</summary>
	private static readonly Encoding Utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

	/// <summary>
	/// Makes a document of a format.
	/// </summary>
	/// <param name="format">The format.</param>
	/// <param name="stream">The document, read from its position to its end. The caller still owns it.</param>
	/// <param name="textEncoding">Text's encoding, or <see langword="null"/> for UTF-8; not used for other formats.</param>
	/// <param name="password">A PDF's password, or <see langword="null"/>; not used for other formats.</param>
	/// <returns>The document to print.</returns>
	/// <exception cref="ArgumentOutOfRangeException">The format isn't one this version knows.</exception>
	internal static PrintContent Create(DocumentFormat format, Stream stream, Encoding? textEncoding = null, string? password = null)
	{
		return format switch
		{
			DocumentFormat.Pdf  => password is null ? PrintContent.FromPdf(stream) : PrintContent.FromPdf(stream, password),
			DocumentFormat.Raw  => PrintContent.FromRaw(stream),
			DocumentFormat.Jpeg => PrintContent.FromJpeg(stream),
			DocumentFormat.Png  => PrintContent.FromPng(stream),
			DocumentFormat.Text => PrintContent.FromText(stream, textEncoding ?? PrintContents.Utf8),
			_                   => throw new ArgumentOutOfRangeException(nameof(format), format, message: null)
		};
	}
}
