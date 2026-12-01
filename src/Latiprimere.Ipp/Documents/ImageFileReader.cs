using Latiprimere.Ipp.Resources;

namespace Latiprimere.Ipp.Documents;

/// <summary>
/// Reads a JPEG or PNG file into memory for <see cref="ImageDocumentConverter"/>, refusing one too large to print
/// before reading it all: a file over <see cref="MaxFileBytes"/>, or one whose header declares more pixels than
/// can be printed.
/// </summary>
internal static class ImageFileReader
{
	/// <summary>
	/// The largest image file read: 512 MiB, the most a PDF may be by default. A printable JPEG or PNG is far smaller,
	/// so a larger one is an error, or input meant to exhaust memory.
	/// </summary>
	internal const long MaxFileBytes = 512L * ImageFileReader.BytesPerMebibyte;

	/// <summary>
	/// How much of the file is read first, for the header: a PNG's size is in its first 33 bytes, and a JPEG's frame
	/// header usually comes within its first segments.
	/// </summary>
	internal const int HeaderBytes = 64 * 1024;

	private const long BytesPerMebibyte = 1024 * 1024;
	private const int CopyBufferBytes = 81_920;

	/// <summary>
	/// Reads an image file from the stream's position to its end, checking its declared size from its header before
	/// reading the rest.
	/// </summary>
	/// <param name="stream">The stream.</param>
	/// <param name="format">Whether it is a JPEG or a PNG.</param>
	/// <returns>The file's bytes.</returns>
	/// <exception cref="PrintException">The file is over <see cref="MaxFileBytes"/>, or its header declares more
	/// pixels than can be printed.</exception>
	public static byte[] ReadAll(Stream stream, DocumentFormat format)
	{
		return ImageFileReader.ReadAll(stream, format, ImageFileReader.MaxFileBytes);
	}

	/// <summary>
	/// Reads an image file from the stream's position to its end, as <see cref="ReadAll(Stream, DocumentFormat)"/>
	/// does, with a limit of its own, so tests needn't read hundreds of megabytes.
	/// </summary>
	/// <param name="stream">The stream.</param>
	/// <param name="format">Whether it is a JPEG or a PNG.</param>
	/// <param name="maxFileBytes">The largest file read.</param>
	/// <returns>The file's bytes.</returns>
	/// <exception cref="PrintException">The file is over <paramref name="maxFileBytes"/>, or its header declares more
	/// pixels than can be printed.</exception>
	internal static byte[] ReadAll(Stream stream, DocumentFormat format, long maxFileBytes)
	{
		ArgumentNullException.ThrowIfNull(stream);

		// A stream that knows its length is refused before anything is read
		long? length = stream.CanSeek ? Math.Max(0, stream.Length - stream.Position) : null;

		if (length > maxFileBytes)
		{
			throw ImageFileReader.CreateTooLargeException(length.Value, maxFileBytes);
		}

		// The start first, with the header: an image too large to print is refused before the rest is read
		byte[] start = new byte[(int)Math.Min(length ?? ImageFileReader.HeaderBytes, ImageFileReader.HeaderBytes)];
		int startLength = stream.ReadAtLeast(start, start.Length, throwOnEndOfStream: false);
		ImageFileReader.CheckDeclaredSize(start.AsSpan(0, startLength), format);

		return length is long knownLength
			? ImageFileReader.ReadRest(stream, start.AsSpan(0, startLength), knownLength)
			: ImageFileReader.CopyRest(stream, start.AsSpan(0, startLength), maxFileBytes);
	}

	/// <summary>
	/// Checks the size an image's header declares, from the start of its file, where the header is found there.
	/// </summary>
	/// <param name="start">The start of the file.</param>
	/// <param name="format">Whether it is a JPEG or a PNG.</param>
	/// <exception cref="PrintException">The header declares more pixels than can be printed.</exception>
	private static void CheckDeclaredSize(ReadOnlySpan<byte> start, DocumentFormat format)
	{
		if (format == DocumentFormat.Jpeg)
		{
			JpegReader.CheckDeclaredSize(start);
		}
		else
		{
			PngReader.CheckDeclaredSize(start);
		}
	}

	/// <summary>
	/// Reads the rest of a stream whose length is known into one array of that size.
	/// </summary>
	/// <param name="stream">The stream, after its start.</param>
	/// <param name="start">The start, already read.</param>
	/// <param name="length">The whole file's length.</param>
	/// <returns>The file's bytes.</returns>
	private static byte[] ReadRest(Stream stream, ReadOnlySpan<byte> start, long length)
	{
		byte[] data = new byte[length];
		start.CopyTo(data);
		stream.ReadExactly(data, start.Length, data.Length - start.Length);

		return data;
	}

	/// <summary>
	/// Copies the rest of a stream that can't say how long it is, refusing it once it passes the limit.
	/// </summary>
	/// <param name="stream">The stream, after its start.</param>
	/// <param name="start">The start, already read.</param>
	/// <param name="maxFileBytes">The largest file read.</param>
	/// <returns>The file's bytes.</returns>
	/// <exception cref="PrintException">The stream is longer than <paramref name="maxFileBytes"/>.</exception>
	private static byte[] CopyRest(Stream stream, ReadOnlySpan<byte> start, long maxFileBytes)
	{
		using MemoryStream copy = new MemoryStream();
		copy.Write(start);

		byte[] buffer = new byte[ImageFileReader.CopyBufferBytes];
		int read = stream.Read(buffer);

		while (read > 0)
		{
			if (copy.Length + read > maxFileBytes)
			{
				throw ImageFileReader.CreateTooLargeException(copy.Length + read, maxFileBytes);
			}

			copy.Write(buffer, 0, read);
			read = stream.Read(buffer);
		}

		return copy.ToArray();
	}

	/// <summary>
	/// Creates the exception for a file over the limit.
	/// </summary>
	/// <param name="bytes">How many bytes it is known to have, at least.</param>
	/// <param name="maxFileBytes">The largest file read.</param>
	/// <returns>The exception.</returns>
	private static PrintException CreateTooLargeException(long bytes, long maxFileBytes)
	{
		return new PrintException(ExceptionMessages.FormatImageFileTooLarge(bytes, maxFileBytes / ImageFileReader.BytesPerMebibyte));
	}
}
