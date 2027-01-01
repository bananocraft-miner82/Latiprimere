namespace Latiprimere;

/// <summary>
/// Reads another stream for a while, and hands it back when disposed instead of disposing it.
/// </summary>
internal sealed class BorrowedStream : Stream
{
	private readonly Stream inner;                        // The stream lent, not owned
	private readonly CancellationToken cancellationToken; // Stops reading it
	private Action? handBack;                             // What to do once it has been read; null after that is done

	/// <summary>
	/// Initialises a new instance of the <see cref="BorrowedStream"/> class.
	/// </summary>
	/// <param name="inner">The stream lent. It isn't disposed with this one.</param>
	/// <param name="handBack">What to do, once, when this stream is disposed, such as letting the next reader have it.</param>
	/// <param name="cancellationToken">Stops reading it: a read under way ends, and the next one throws
	/// <see cref="OperationCanceledException"/>. For a reader that takes no token of its own.</param>
	/// <exception cref="ArgumentNullException"><paramref name="inner"/> or <paramref name="handBack"/> is
	/// <see langword="null"/>.</exception>
	public BorrowedStream(Stream inner, Action handBack, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(inner);
		ArgumentNullException.ThrowIfNull(handBack);

		this.inner = inner;
		this.handBack = handBack;
		this.cancellationToken = cancellationToken;
	}

	/// <inheritdoc/>
	public override bool CanRead
	{
		get
		{
			return this.handBack is not null && this.inner.CanRead;
		}
	}

	/// <inheritdoc/>
	public override bool CanSeek
	{
		get
		{
			return this.handBack is not null && this.inner.CanSeek;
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
			return this.Lent.Length;
		}
	}

	/// <inheritdoc/>
	public override long Position
	{
		get
		{
			return this.Lent.Position;
		}

		set
		{
			this.Lent.Position = value;
		}
	}

	/// <summary>Gets the stream lent, while it still is.</summary>
	/// <exception cref="ObjectDisposedException">It was handed back, so it is someone else's to read.</exception>
	private Stream Lent
	{
		get
		{
			ObjectDisposedException.ThrowIf(this.handBack is null, this);

			return this.inner;
		}
	}

	/// <inheritdoc/>
	public override int Read(byte[] buffer, int offset, int count)
	{
		this.cancellationToken.ThrowIfCancellationRequested();

		return this.Lent.Read(buffer, offset, count);
	}

	/// <inheritdoc/>
	public override int Read(Span<byte> buffer)
	{
		this.cancellationToken.ThrowIfCancellationRequested();

		return this.Lent.Read(buffer);
	}

	/// <inheritdoc/>
	public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
	{
		this.cancellationToken.ThrowIfCancellationRequested();

		return this.Lent.ReadAsync(buffer, offset, count, cancellationToken);
	}

	/// <inheritdoc/>
	public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
	{
		this.cancellationToken.ThrowIfCancellationRequested();

		return this.Lent.ReadAsync(buffer, cancellationToken);
	}

	/// <inheritdoc/>
	public override long Seek(long offset, SeekOrigin origin)
	{
		return this.Lent.Seek(offset, origin);
	}

	/// <inheritdoc/>
	public override void Flush()
	{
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
			Interlocked.Exchange(ref this.handBack, null)?.Invoke();
		}

		base.Dispose(disposing);
	}
}
