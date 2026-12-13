namespace Latiprimere.Documents.Tests.Layout;

/// <summary>
/// A stream of some bytes, then zeros without end, counting how many have been read: an upload that never stops.
/// </summary>
/// <param name="start">The bytes it starts with.</param>
internal sealed class EndlessStream(byte[] start) : Stream
{
	/// <summary>
	/// Gets how many bytes have been read.
	/// </summary>
	public long BytesRead { get; private set; }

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
			return this.BytesRead;
		}

		set
		{
			throw new NotSupportedException();
		}
	}

	/// <inheritdoc/>
	public override int Read(byte[] buffer, int offset, int count)
	{
		Span<byte> target = buffer.AsSpan(offset, count);
		target.Clear();

		if (this.BytesRead < start.Length)
		{
			int fromStart = (int)Math.Min(count, start.Length - this.BytesRead);
			start.AsSpan((int)this.BytesRead, fromStart).CopyTo(target);
		}

		this.BytesRead += count;

		return count;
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
