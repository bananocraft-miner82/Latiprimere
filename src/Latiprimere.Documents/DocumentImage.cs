using Latiprimere.Documents.Resources;
using Latiprimere.Ipp.Documents;

namespace Latiprimere.Documents;

/// <summary>
/// A JPEG or PNG image to place in documents (ADR 0078, D7). It is read once, and written into each PDF once however
/// many times it is drawn, so a logo in every page's header costs one copy.
/// </summary>
/// <remarks>
/// JPEGs are passed into the PDF without being decoded. PNGs are decoded, and laid over white where they are
/// transparent. An image's EXIF orientation is followed, so it is shown the way up its camera saw it. An image can be
/// used by any number of documents, from several threads.
/// </remarks>
public sealed class DocumentImage
{
	/// <summary>The most bytes an image may have: 512 MiB, as Latiprimere.Ipp allows for printing one.</summary>
	internal const int MaxMebibytes = 512;

	/// <summary>
	/// The bytes of a file's start checked before the rest is read: a PNG's signature, and its header's length, type,
	/// width and height.
	/// </summary>
	private const int StartLength = 24;

	/// <summary>
	/// Initialises a new instance of the <see cref="DocumentImage"/> class.
	/// </summary>
	/// <param name="source">The image, as the PDF writer takes it.</param>
	/// <param name="data">The file's bytes, which a template saves.</param>
	private DocumentImage(PageImage source, byte[] data)
	{
		this.Source = source;
		this.Data = data;
	}

	/// <summary>
	/// Gets the image's width in pixels, as it is shown, its orientation followed.
	/// </summary>
	public int PixelWidth
	{
		get
		{
			return this.IsTurned ? this.Source.Height : this.Source.Width;
		}
	}

	/// <summary>
	/// Gets the image's height in pixels, as it is shown, its orientation followed.
	/// </summary>
	public int PixelHeight
	{
		get
		{
			return this.IsTurned ? this.Source.Width : this.Source.Height;
		}
	}

	/// <summary>
	/// Gets the image, as the PDF writer takes it.
	/// </summary>
	internal PageImage Source { get; }

	/// <summary>
	/// Gets the file's bytes, as read, which a template saves (ADR 0079, T2). Not to be changed.
	/// </summary>
	internal byte[] Data { get; }

	/// <summary>
	/// Gets a value indicating whether the file is a PNG, rather than a JPEG.
	/// </summary>
	internal bool IsPng
	{
		get
		{
			return this.Data[0] == 0x89;
		}
	}

	/// <summary>
	/// Gets a value indicating whether the image is stored turned a quarter, or across a diagonal, from how it is shown.
	/// </summary>
	private bool IsTurned
	{
		get
		{
			return this.Source.Orientation is >= 5 and <= 8;
		}
	}

	/// <summary>
	/// Reads an image from its bytes, which are copied.
	/// </summary>
	/// <param name="data">The JPEG or PNG file's bytes.</param>
	/// <returns>The image.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="data"/> is <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException">The bytes aren't a JPEG or a PNG that can be printed: damaged, too large,
	/// or a JPEG coding PDF can't carry. The message says which.</exception>
	public static DocumentImage FromBytes(byte[] data)
	{
		ArgumentNullException.ThrowIfNull(data);

		if (data.LongLength > (long)DocumentImage.MaxMebibytes * 1024 * 1024)
		{
			throw new ArgumentException(ExceptionMessages.FormatImageDataTooLarge(DocumentImage.MaxMebibytes), nameof(data));
		}

		return DocumentImage.Read([.. data], nameof(data));
	}

	/// <summary>
	/// Reads an image from a stream, to its end.
	/// </summary>
	/// <param name="stream">The JPEG or PNG file. It isn't disposed.</param>
	/// <returns>The image.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="stream"/> is <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException">The stream isn't a JPEG or a PNG that can be printed: damaged, too large,
	/// or a JPEG coding PDF can't carry. The message says which.</exception>
	public static DocumentImage FromStream(Stream stream)
	{
		ArgumentNullException.ThrowIfNull(stream);

		using MemoryStream copy = new MemoryStream();
		byte[] buffer = new byte[81920];
		int read;
		bool startChecked = false;

		while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
		{
			if (copy.Length + read > (long)DocumentImage.MaxMebibytes * 1024 * 1024)
			{
				throw new ArgumentException(ExceptionMessages.FormatImageDataTooLarge(DocumentImage.MaxMebibytes), nameof(stream));
			}

			copy.Write(buffer, 0, read);

			// Something that isn't an image, or a PNG too large to print, is refused from its start, not after
			// hundreds of megabytes have been read
			if (!startChecked && copy.Length >= DocumentImage.StartLength)
			{
				DocumentImage.CheckStart(copy.GetBuffer().AsSpan(0, (int)copy.Length), nameof(stream));
				startChecked = true;
			}
		}

		return DocumentImage.Read(copy.ToArray(), nameof(stream));
	}

	/// <summary>
	/// Reads an image from bytes of its caller's own, decoded for it, so they needn't be copied again.
	/// </summary>
	/// <param name="data">The bytes, which no one else holds.</param>
	/// <param name="parameter">The argument they came from, for the message.</param>
	/// <returns>The image.</returns>
	/// <exception cref="ArgumentException">They aren't a JPEG or a PNG that can be printed.</exception>
	internal static DocumentImage FromOwnBytes(byte[] data, string parameter)
	{
		if (data.LongLength > (long)DocumentImage.MaxMebibytes * 1024 * 1024)
		{
			throw new ArgumentException(ExceptionMessages.FormatImageDataTooLarge(DocumentImage.MaxMebibytes), parameter);
		}

		return DocumentImage.Read(data, parameter);
	}

	/// <summary>
	/// Checks the start of an image's file: a PNG's or a JPEG's signature, and a PNG's declared size.
	/// </summary>
	/// <param name="start">At least <see cref="StartLength"/> bytes.</param>
	/// <param name="parameter">The argument they came from, for the message.</param>
	/// <exception cref="ArgumentException">They aren't the start of an image that can be printed.</exception>
	private static void CheckStart(ReadOnlySpan<byte> start, string parameter)
	{
		if (start[0] == 0xFF && start[1] == 0xD8)
		{
			return;
		}

		if (start[0] != 0x89 || start[1] != (byte)'P' || start[2] != (byte)'N' || start[3] != (byte)'G')
		{
			throw new ArgumentException(ExceptionMessages.ImageFormatUnknown, parameter);
		}

		try
		{
			PngReader.CheckDeclaredSize(start);
		}
		catch (PrintException exception)
		{
			throw new ArgumentException(exception.Message, parameter, exception);
		}
	}

	/// <summary>
	/// Reads an image from a file.
	/// </summary>
	/// <param name="path">The JPEG or PNG file's path.</param>
	/// <returns>The image.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="path"/> is <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException">The file isn't a JPEG or a PNG that can be printed: damaged, too large, or a
	/// JPEG coding PDF can't carry. The message says which.</exception>
	/// <exception cref="IOException">The file can't be read.</exception>
	/// <remarks>
	/// The path is opened as given, with the application's own access to files. For an image a user or a request
	/// names or sends, don't build the path from what they give: check it is in a folder of yours, or read their
	/// upload with <see cref="FromStream(Stream)"/>.
	/// </remarks>
	public static DocumentImage FromFile(string path)
	{
		ArgumentNullException.ThrowIfNull(path);

		using FileStream file = File.OpenRead(path);

		return DocumentImage.FromStream(file);
	}

	/// <summary>
	/// Reads an image, and checks a PNG's data decompresses, so damage is found now rather than when a document is
	/// written.
	/// </summary>
	/// <param name="data">The bytes, the image's own.</param>
	/// <param name="parameter">The argument they came from, for the message.</param>
	/// <returns>The image.</returns>
	private static DocumentImage Read(byte[] data, string parameter)
	{
		try
		{
			if (data.Length >= 8 && data[0] == 0x89 && data[1] == (byte)'P' && data[2] == (byte)'N' && data[3] == (byte)'G')
			{
				PageImage png = PngDecoder.Read(data);
				png.Image.WriteData(Stream.Null);

				return new DocumentImage(png, data);
			}

			if (data.Length >= 2 && data[0] == 0xFF && data[1] == 0xD8)
			{
				return new DocumentImage(JpegReader.Read(data), data);
			}
		}
		catch (PrintException exception)
		{
			throw new ArgumentException(exception.Message, parameter, exception);
		}

		throw new ArgumentException(ExceptionMessages.ImageFormatUnknown, parameter);
	}
}
