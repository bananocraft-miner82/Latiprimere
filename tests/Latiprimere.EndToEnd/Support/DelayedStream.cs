namespace Latiprimere.EndToEnd.Support;

/// <summary>
/// A read-only stream of bytes that waits before its first read, as a document read from a slow source does: for a
/// printer that gives up on a job left waiting for its next document (ADR 0087).
/// </summary>
public sealed class DelayedStream : Stream
{
	private readonly MemoryStream content; // The bytes
	private readonly TimeSpan delay;       // The wait before the first read
	private bool hasWaited;                // Whether the wait is over

	/// <summary>
	/// Initialises a new instance of the <see cref="DelayedStream"/> class.
	/// </summary>
	/// <param name="content">The bytes.</param>
	/// <param name="delay">How long the first read waits.</param>
	public DelayedStream(byte[] content, TimeSpan delay)
	{
		ArgumentNullException.ThrowIfNull(content);

		this.content = new MemoryStream(content, writable: false);
		this.delay = delay;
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
		if (!this.hasWaited)
		{
			Thread.Sleep(this.delay);
			this.hasWaited = true;
		}

		return this.content.Read(buffer, offset, count);
	}

	/// <inheritdoc/>
	public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
	{
		if (!this.hasWaited)
		{
			await Task.Delay(this.delay, cancellationToken).ConfigureAwait(false);
			this.hasWaited = true;
		}

		return await this.content.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
	}

	/// <inheritdoc/>
	public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
	{
		return this.ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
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

	/// <inheritdoc/>
	protected override void Dispose(bool disposing)
	{
		if (disposing)
		{
			this.content.Dispose();
		}

		base.Dispose(disposing);
	}
}
