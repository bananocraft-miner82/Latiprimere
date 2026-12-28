namespace Latiprimere.Scanning.Escl;

/// <summary>
/// A document given to the application: what was read of it to recognise its format, then the rest, held to a size
/// (<see cref="ScanOptions.MaxDocumentBytes"/>).
/// </summary>
internal sealed class DocumentStream : Stream
{
	private readonly Stream inner;                                // The rest, disposed with this stream
	private readonly Func<Exception> createTooLarge;              // What to throw past the limit
	private readonly Func<ScanException, ScanException?> explain; // What to throw in place of a read's failure, if anything
	private readonly long limit;                                  // The most bytes to give
	private ReadOnlyMemory<byte> start;                           // What is left of what was read already
	private long given;                                           // Bytes given so far
	private volatile bool isDisposed;                             // Whether it is closed

	/// <summary>
	/// Initialises a new instance of the <see cref="DocumentStream"/> class.
	/// </summary>
	/// <param name="start">What was read already.</param>
	/// <param name="inner">The rest.</param>
	/// <param name="limit">The most bytes to give.</param>
	/// <param name="createTooLarge">Creates what to throw past the limit.</param>
	/// <param name="explain">Gives what to throw in place of a read's failure, or <see langword="null"/> to leave it.</param>
	internal DocumentStream(ReadOnlyMemory<byte> start, Stream inner, long limit, Func<Exception> createTooLarge, Func<ScanException, ScanException?> explain)
	{
		this.start = start;
		this.inner = inner;
		this.limit = limit;
		this.createTooLarge = createTooLarge;
		this.explain = explain;
	}

	/// <inheritdoc/>
	public override bool CanRead
	{
		get
		{
			return !this.isDisposed;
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
		return this.ReadAsync(buffer.AsMemory(offset, count), CancellationToken.None).AsTask().GetAwaiter().GetResult();
	}

	/// <inheritdoc/>
	public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
	{
		return this.ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
	}

	/// <inheritdoc/>
	public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
	{
		ObjectDisposedException.ThrowIf(this.isDisposed, this);

		int read;

		if (this.start.Length > 0)
		{
			read = Math.Min(buffer.Length, this.start.Length);
			this.start[..read].CopyTo(buffer);
			this.start = this.start[read..];
		}
		else
		{
			try
			{
				read = await this.inner.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
			}
			catch (ScanException exception) when (this.explain(exception) is ScanException explained)
			{
				throw explained;
			}
		}

		this.given += read;

		return this.given > this.limit ? throw this.createTooLarge() : read;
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
			this.isDisposed = true;
			this.inner.Dispose();
		}

		base.Dispose(disposing);
	}
}
