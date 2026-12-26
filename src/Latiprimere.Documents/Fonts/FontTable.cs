using System.Buffers.Binary;

namespace Latiprimere.Documents.Fonts;

/// <summary>
/// One table of a font file, or a part of one, read big-endian as the format is (ADR 0089, D12). Every read is
/// checked against the part's own bounds, in arithmetic that can't overflow, and throws
/// <see cref="FontFormatException"/> naming the table when it would reach outside, so a damaged or hostile font can't
/// read past what it gave.
/// </summary>
internal readonly struct FontTable
{
	private readonly byte[] data;  // The whole font file
	private readonly int offset;   // Where this part starts in it

	/// <summary>
	/// Initialises a new instance of the <see cref="FontTable"/> struct, over part of a file.
	/// </summary>
	/// <param name="tag">The table's tag, such as <c>cmap</c>, or <see langword="null"/> for the file itself.</param>
	/// <param name="data">The whole font file.</param>
	/// <param name="offset">Where the part starts.</param>
	/// <param name="length">How long it is.</param>
	/// <exception cref="FontFormatException">The part reaches outside the file.</exception>
	public FontTable(string? tag, byte[] data, int offset, long length)
	{
		ArgumentNullException.ThrowIfNull(data);

		if (offset < 0 || length < 0 || offset > data.Length - length)
		{
			throw FontFormatException.Damaged(tag);
		}

		this.Tag = tag;
		this.data = data;
		this.offset = offset;
		this.Length = (int)length;
	}

	/// <summary>Gets the table's tag, or <see langword="null"/> for the file itself.</summary>
	public string? Tag { get; }

	/// <summary>Gets the part's length, in bytes.</summary>
	public int Length { get; }

	/// <summary>Gets the part's bytes.</summary>
	public ReadOnlySpan<byte> Span
	{
		get
		{
			return this.data.AsSpan(this.offset, this.Length);
		}
	}

	/// <summary>Gets where the part starts in the file.</summary>
	public int FileOffset
	{
		get
		{
			return this.offset;
		}
	}

	/// <summary>
	/// Checks that a range lies within the part.
	/// </summary>
	/// <param name="at">Where it starts.</param>
	/// <param name="length">How long it is; a count times a size can't overflow, as it's a <see langword="long"/>.</param>
	/// <exception cref="FontFormatException">It doesn't.</exception>
	public void Require(long at, long length)
	{
		if (at < 0 || length < 0 || at > this.Length - length)
		{
			throw FontFormatException.Damaged(this.Tag);
		}
	}

	/// <summary>
	/// Reads a byte.
	/// </summary>
	/// <param name="at">Where it is in the part.</param>
	/// <returns>The byte.</returns>
	public byte UInt8(long at)
	{
		this.Require(at, 1);

		return this.data[this.offset + (int)at];
	}

	/// <summary>
	/// Reads an unsigned 16-bit number.
	/// </summary>
	/// <param name="at">Where it is in the part.</param>
	/// <returns>The number.</returns>
	public ushort UInt16(long at)
	{
		this.Require(at, 2);

		return BinaryPrimitives.ReadUInt16BigEndian(this.data.AsSpan(this.offset + (int)at, 2));
	}

	/// <summary>
	/// Reads a signed 16-bit number.
	/// </summary>
	/// <param name="at">Where it is in the part.</param>
	/// <returns>The number.</returns>
	public short Int16(long at)
	{
		this.Require(at, 2);

		return BinaryPrimitives.ReadInt16BigEndian(this.data.AsSpan(this.offset + (int)at, 2));
	}

	/// <summary>
	/// Reads an unsigned 32-bit number.
	/// </summary>
	/// <param name="at">Where it is in the part.</param>
	/// <returns>The number.</returns>
	public uint UInt32(long at)
	{
		this.Require(at, 4);

		return BinaryPrimitives.ReadUInt32BigEndian(this.data.AsSpan(this.offset + (int)at, 4));
	}

	/// <summary>
	/// Reads a signed 16.16 fixed-point number, such as an italic angle.
	/// </summary>
	/// <param name="at">Where it is in the part.</param>
	/// <returns>The number.</returns>
	public double Fixed(long at)
	{
		return (int)this.UInt32(at) / 65536.0;
	}

	/// <summary>
	/// Reads a four-letter tag.
	/// </summary>
	/// <param name="at">Where it is in the part.</param>
	/// <returns>The tag, its bytes as Latin-1 characters.</returns>
	public string Tag4(long at)
	{
		this.Require(at, 4);

		return string.Create(4, (this.data, this.offset + (int)at), static (characters, state) =>
		{
			for (int index = 0; index < 4; index++)
			{
				characters[index] = (char)state.data[state.Item2 + index];
			}
		});
	}

	/// <summary>
	/// Gets part of the part.
	/// </summary>
	/// <param name="at">Where it starts.</param>
	/// <param name="length">How long it is.</param>
	/// <returns>The part, with this one's tag.</returns>
	public FontTable Slice(long at, long length)
	{
		this.Require(at, length);

		return new FontTable(this.Tag, this.data, this.offset + (int)at, length);
	}

	/// <summary>
	/// Gets the part from a place to its end.
	/// </summary>
	/// <param name="at">Where it starts.</param>
	/// <returns>The part, with this one's tag.</returns>
	public FontTable Slice(long at)
	{
		return this.Slice(at, this.Length - at);
	}
}
