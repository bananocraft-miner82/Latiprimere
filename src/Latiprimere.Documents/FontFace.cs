using System.Security.Cryptography;
using Latiprimere.Documents.Fonts;
using Latiprimere.Documents.Resources;

namespace Latiprimere.Documents;

/// <summary>
/// One face of a TrueType or OpenType font, such as Noto Sans Bold, read from a file, a stream or bytes, which a
/// <see cref="FontFamily"/> made by <see cref="FontFamily.Create"/> sets text in and embeds in the PDFs it makes
/// (ADR 0089, D8).
/// </summary>
/// <remarks>
/// <para>
/// TrueType fonts (<c>.ttf</c>), OpenType fonts with CFF outlines (<c>.otf</c>), and collections of either
/// (<c>.ttc</c>, <c>.otc</c>), a face chosen by its number, are read. WOFF and WOFF2 web fonts, variable CFF2 fonts,
/// PostScript Type 1 fonts, fonts with only bitmaps, and symbol fonts with no Unicode character map, such as Wingdings,
/// are refused. A variable TrueType font is set in its default instance.
/// </para>
/// <para>
/// A face is read and checked when it's made, and refused if its licence doesn't allow it to be embedded: its
/// embedding permissions, in its <c>OS/2</c> table, are honoured (D2). A face whose licence allows embedding but not
/// subsetting is embedded whole. Which fonts a document may use is otherwise for whoever licenses them to say.
/// </para>
/// <para>
/// A face keeps its file's bytes, so a document can be written later and more than once, and is safe to share between
/// threads. Two faces are equal when they're the same face of files with the same contents.
/// </para>
/// </remarks>
public sealed class FontFace : IEquatable<FontFace>
{
	private const int BufferLength = 81920; // How much of a stream is read at a time

	private readonly byte[] hash; // The file's SHA-256, with the face's number, for equality

	/// <summary>
	/// Initialises a new instance of the <see cref="FontFace"/> class.
	/// </summary>
	/// <param name="font">The face, read.</param>
	/// <param name="hash">Its file's SHA-256.</param>
	/// <param name="index">Its number in its file.</param>
	private FontFace(OpenTypeFont font, byte[] hash, int index)
	{
		this.Font = font;
		this.Index = index;
		this.hash = hash;
	}

	/// <summary>
	/// Gets the face's full name, from its font's name table, such as <c>Noto Sans Bold</c>.
	/// </summary>
	public string Name
	{
		get
		{
			return this.Font.Name;
		}
	}

	/// <summary>
	/// Gets the face's number in its file: 0 for a single font, or its place in a collection.
	/// </summary>
	public int Index { get; }

	/// <summary>
	/// Gets the face, read.
	/// </summary>
	internal OpenTypeFont Font { get; }

	/// <summary>
	/// Compares two faces for equality.
	/// </summary>
	/// <param name="left">One face.</param>
	/// <param name="right">The other.</param>
	/// <returns>Whether they are the same face of files with the same contents.</returns>
	public static bool operator ==(FontFace? left, FontFace? right)
	{
		return left is null ? right is null : left.Equals(right);
	}

	/// <summary>
	/// Compares two faces for inequality.
	/// </summary>
	/// <param name="left">One face.</param>
	/// <param name="right">The other.</param>
	/// <returns>Whether they differ.</returns>
	public static bool operator !=(FontFace? left, FontFace? right)
	{
		return !(left == right);
	}

	/// <summary>
	/// Reads a face from a font file.
	/// </summary>
	/// <param name="path">The file's path.</param>
	/// <param name="index">The face: 0 for a single font, or its place in a collection.</param>
	/// <returns>The face.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="path"/> is <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException">The file isn't a font that can be read, is damaged, is larger than 64 MB,
	/// or its licence doesn't allow it to be embedded; the message names the font and why.</exception>
	/// <exception cref="ArgumentOutOfRangeException">The file has no face <paramref name="index"/>.</exception>
	/// <exception cref="IOException">The file can't be read.</exception>
	/// <exception cref="UnauthorizedAccessException">The file may not be read.</exception>
	public static FontFace FromFile(string path, int index = 0)
	{
		ArgumentException.ThrowIfNullOrEmpty(path);

		using FileStream stream = File.OpenRead(path);

		return FontFace.Read(stream, index, Path.GetFileName(path));
	}

	/// <summary>
	/// Reads a face from a stream holding a font file, from its current position to its end. The stream isn't
	/// disposed.
	/// </summary>
	/// <param name="stream">The stream.</param>
	/// <param name="index">The face: 0 for a single font, or its place in a collection.</param>
	/// <returns>The face.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="stream"/> is <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException">The file isn't a font that can be read, is damaged, is larger than 64 MB,
	/// or its licence doesn't allow it to be embedded; the message names the font and why.</exception>
	/// <exception cref="ArgumentOutOfRangeException">The file has no face <paramref name="index"/>.</exception>
	public static FontFace FromStream(Stream stream, int index = 0)
	{
		ArgumentNullException.ThrowIfNull(stream);

		return FontFace.Read(stream, index, ExceptionMessages.FontFromStream);
	}

	/// <summary>
	/// Reads a face from a stream holding a font file, from its current position to its end, without blocking, as
	/// from a network or a blob store. The stream isn't disposed.
	/// </summary>
	/// <param name="stream">The stream.</param>
	/// <param name="index">The face: 0 for a single font, or its place in a collection.</param>
	/// <param name="cancellationToken">Stops reading the stream.</param>
	/// <returns>The face.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="stream"/> is <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException">The file isn't a font that can be read, is damaged, is larger than 64 MB,
	/// or its licence doesn't allow it to be embedded; the message names the font and why.</exception>
	/// <exception cref="ArgumentOutOfRangeException">The file has no face <paramref name="index"/>.</exception>
	/// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled.</exception>
	public static async Task<FontFace> FromStreamAsync(Stream stream, int index = 0, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(stream);

		using MemoryStream copy = new MemoryStream();
		byte[] buffer = new byte[FontFace.BufferLength];
		int read;

		while ((read = await stream.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
		{
			FontFace.Append(copy, buffer, read, ExceptionMessages.FontFromStream, nameof(stream));
		}

		return FontFace.Create(copy.ToArray(), index, ExceptionMessages.FontFromStream);
	}

	/// <summary>Gets the whole file the face is in, for a template to carry.</summary>
	internal byte[] Data
	{
		get
		{
			return this.Font.Directory.Data;
		}
	}

	/// <summary>Gets the extension of the face's file in a template: <c>.ttc</c> for a collection, <c>.otf</c> for CFF
	/// outlines, and <c>.ttf</c> for TrueType's.</summary>
	internal string Extension
	{
		get
		{
			return this.Font.FaceCount > 1 ? ".ttc" : this.Font.Outlines == Fonts.FontOutlines.Cff ? ".otf" : ".ttf";
		}
	}

	/// <summary>
	/// Reads a face from a font file's bytes, which are copied.
	/// </summary>
	/// <param name="bytes">The file's bytes.</param>
	/// <param name="index">The face: 0 for a single font, or its place in a collection.</param>
	/// <returns>The face.</returns>
	/// <exception cref="ArgumentException">The bytes aren't a font that can be read, are damaged, are more than 64 MB,
	/// or the font's licence doesn't allow it to be embedded; the message names the font and why.</exception>
	/// <exception cref="ArgumentOutOfRangeException">The file has no face <paramref name="index"/>.</exception>
	public static FontFace FromBytes(ReadOnlySpan<byte> bytes, int index = 0)
	{
		return FontFace.Create(bytes.ToArray(), index, ExceptionMessages.FontFromBytes);
	}

	/// <inheritdoc/>
	public bool Equals(FontFace? other)
	{
		return other is not null && this.Index == other.Index && this.hash.AsSpan().SequenceEqual(other.hash);
	}

	/// <inheritdoc/>
	public override bool Equals(object? obj)
	{
		return this.Equals(obj as FontFace);
	}

	/// <inheritdoc/>
	public override int GetHashCode()
	{
		return HashCode.Combine(BitConverter.ToInt32(this.hash), this.Index);
	}

	/// <summary>
	/// Gets the face's full name.
	/// </summary>
	/// <returns>Its name.</returns>
	public override string ToString()
	{
		return this.Name;
	}

	/// <summary>
	/// Reads a face from a stream, at most 64 MB of it.
	/// </summary>
	/// <param name="stream">The stream.</param>
	/// <param name="index">The face.</param>
	/// <param name="source">What the font is called in messages until its name is read.</param>
	/// <returns>The face.</returns>
	private static FontFace Read(Stream stream, int index, string source)
	{
		using MemoryStream copy = new MemoryStream();
		byte[] buffer = new byte[FontFace.BufferLength];
		int read;

		while ((read = stream.Read(buffer)) > 0)
		{
			FontFace.Append(copy, buffer, read, source, nameof(stream));
		}

		return FontFace.Create(copy.ToArray(), index, source);
	}

	/// <summary>
	/// Adds what was read from a stream to its copy, refusing a font larger than 64 MB before holding more.
	/// </summary>
	/// <param name="copy">The copy.</param>
	/// <param name="buffer">What was read.</param>
	/// <param name="read">How many bytes of it.</param>
	/// <param name="source">What the font is called in messages.</param>
	/// <param name="parameter">The name of the caller's stream parameter, for the exception.</param>
	/// <exception cref="ArgumentException">The font is larger than 64 MB.</exception>
	private static void Append(MemoryStream copy, byte[] buffer, int read, string source, string parameter)
	{
		if (copy.Length + read > FontLimits.MaxFileLength)
		{
			throw new ArgumentException(ExceptionMessages.FormatFontTooLarge(source, copy.Length + read, FontLimits.MaxFileLength), parameter);
		}

		copy.Write(buffer, 0, read);
	}

	/// <summary>
	/// Reads a face from a file's bytes, refusing one whose licence doesn't allow it to be embedded.
	/// </summary>
	/// <param name="data">The file's bytes, kept.</param>
	/// <param name="index">The face.</param>
	/// <param name="source">What the font is called in messages until its name is read.</param>
	/// <param name="hash">The bytes' SHA-256, where it's known already, as for a template's asset or a collection's
	/// other faces, so a file isn't hashed again for each face; <see langword="null"/> to work it out.</param>
	/// <returns>The face.</returns>
	internal static FontFace Create(byte[] data, int index, string source, byte[]? hash = null)
	{
		OpenTypeFont font = OpenTypeFont.Read(data, index, source);

		if (font.GetEmbeddingRefusal() is string refusal)
		{
			throw new ArgumentException(refusal, nameof(data));
		}

		return new FontFace(font, hash ?? SHA256.HashData(data), index);
	}
}
