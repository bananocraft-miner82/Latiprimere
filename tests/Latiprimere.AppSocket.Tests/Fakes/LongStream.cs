namespace Latiprimere.AppSocket.Tests.Fakes;

/// <summary>
/// A read-only stream of many zero bytes, without holding them, for a job too large for the network's buffers.
/// </summary>
internal sealed class LongStream : Stream
{
	private long remaining; // Bytes still to give

	/// <summary>
	/// Initialises a new instance of the <see cref="LongStream"/> class.
	/// </summary>
	/// <param name="length">How many bytes it gives.</param>
	public LongStream(long length)
	{
		this.remaining = length;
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
			return false;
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
			throw new NotSupportedException();
		}
	}

	/// <inheritdoc/>
	public override long Position
	{
		get
		{
			throw new NotSupportedException();
		}
		set
		{
			throw new NotSupportedException();
		}
	}

	/// <inheritdoc/>
	public override int Read(byte[] buffer, int offset, int count)
	{
		int length = (int)Math.Min(count, this.remaining);
		Array.Clear(buffer, offset, length);
		this.remaining -= length;

		return length;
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
