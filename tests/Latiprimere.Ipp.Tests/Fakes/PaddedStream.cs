namespace Latiprimere.Ipp.Tests.Fakes;

/// <summary>
/// A readable stream of any length that holds only its start: the bytes it is given, then zeros to its length. It
/// counts what is read from it, so a test can see a reader stop early, without the stream taking the memory.
/// </summary>
internal sealed class PaddedStream : Stream
{
	private readonly byte[] start;    // The bytes it starts with
	private readonly long length;     // Its whole length
	private readonly bool isSeekable; // Whether it says how long it is
	private long position;            // How far it has been read

	/// <summary>
	/// Initialises a new instance of the <see cref="PaddedStream"/> class.
	/// </summary>
	/// <param name="start">The bytes it starts with.</param>
	/// <param name="length">Its whole length, at least that of <paramref name="start"/>.</param>
	/// <param name="isSeekable">Whether it says how long it is, as a file does, or not, as a network stream doesn't.</param>
	public PaddedStream(byte[] start, long length, bool isSeekable)
	{
		this.start = start;
		this.length = length;
		this.isSeekable = isSeekable;
	}

	/// <summary>Gets how many bytes have been read from it.</summary>
	public long BytesRead
	{
		get
		{
			return this.position;
		}
	}

	/// <inheritdoc/>
	public override bool CanRead
	{
		get
		{
			return true;
		}
	}

	/// <inheritdoc/>
	public override bool CanSeek
	{
		get
		{
			return this.isSeekable;
		}
	}

	/// <inheritdoc/>
	public override bool CanWrite
	{
		get
		{
			return false;
		}
	}

	/// <inheritdoc/>
	public override long Length
	{
		get
		{
			return this.isSeekable ? this.length : throw new NotSupportedException();
		}
	}

	/// <inheritdoc/>
	public override long Position
	{
		get
		{
			return this.isSeekable ? this.position : throw new NotSupportedException();
		}

		set
		{
			throw new NotSupportedException();
		}
	}

	/// <inheritdoc/>
	public override int Read(byte[] buffer, int offset, int count)
	{
		int read = (int)Math.Min(count, this.length - this.position);
		Span<byte> target = buffer.AsSpan(offset, read);
		target.Clear();

		// The part of the start that falls in this read, if any
		if (this.position < this.start.Length)
		{
			int fromStart = (int)Math.Min(read, this.start.Length - this.position);
			this.start.AsSpan((int)this.position, fromStart).CopyTo(target);
		}

		this.position += read;

		return read;
	}

	/// <inheritdoc/>
	public override void Flush()
	{
	}

	/// <inheritdoc/>
	public override long Seek(long offset, SeekOrigin origin)
	{
		throw new NotSupportedException();
	}

	/// <inheritdoc/>
	public override void SetLength(long value)
	{
		throw new NotSupportedException();
	}

	/// <inheritdoc/>
	public override void Write(byte[] buffer, int offset, int count)
	{
		throw new NotSupportedException();
	}
}
