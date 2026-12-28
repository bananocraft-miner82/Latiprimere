namespace Latiprimere.Scanning.Tests.Fakes;

/// <summary>
/// A stream that only writes forwards and asynchronously, as an ASP.NET Core response does.
/// </summary>
internal sealed class AsyncOnlyStream : Stream
{
	private readonly MemoryStream inner = new MemoryStream(); // What was written

	/// <inheritdoc/>
	public override bool CanRead
	{
		get
		{
			return false;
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
			return true;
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

	/// <summary>Gets a value indicating whether it was flushed after the last write.</summary>
	public bool IsFlushed { get; private set; }

	/// <summary>
	/// Gets what was written.
	/// </summary>
	/// <returns>The bytes.</returns>
	public byte[] ToArray()
	{
		return this.inner.ToArray();
	}

	/// <inheritdoc/>
	public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
	{
		this.IsFlushed = false;

		return this.inner.WriteAsync(buffer, cancellationToken);
	}

	/// <inheritdoc/>
	public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
	{
		return this.WriteAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
	}

	/// <inheritdoc/>
	public override Task FlushAsync(CancellationToken cancellationToken)
	{
		this.IsFlushed = true;

		return Task.CompletedTask;
	}

	/// <inheritdoc/>
	public override void Flush()
	{
		throw new NotSupportedException();
	}

	/// <inheritdoc/>
	public override int Read(byte[] buffer, int offset, int count)
	{
		throw new NotSupportedException();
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
