namespace Latiprimere.Ipp.Connections;

/// <summary>
/// Reads an answer's body, cancelling any read that takes longer than an <see cref="IppStallWatch"/>'s stall timeout.
/// </summary>
/// <remarks>
/// The body streams through as it is read, as it did without the guard, so the limits SharpIppNext applies while it
/// decodes an answer still stop an endless one.
/// </remarks>
internal sealed class StallGuardedReadStream : Stream
{
	private readonly Stream inner;        // The connection's answer stream, owned and disposed with this stream
	private readonly IppStallWatch watch; // Times each read; not owned

	/// <summary>
	/// Initialises a new instance of the <see cref="StallGuardedReadStream"/> class.
	/// </summary>
	/// <param name="inner">The answer's body. This stream owns it.</param>
	/// <param name="watch">The watch that times each read.</param>
	/// <exception cref="ArgumentNullException"><paramref name="inner"/> or <paramref name="watch"/> is
	/// <see langword="null"/>.</exception>
	public StallGuardedReadStream(Stream inner, IppStallWatch watch)
	{
		ArgumentNullException.ThrowIfNull(inner);
		ArgumentNullException.ThrowIfNull(watch);

		this.inner = inner;
		this.watch = watch;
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
	/// <exception cref="IppTransferStalledException">The read took longer than the stall timeout.</exception>
	public override int Read(byte[] buffer, int offset, int count)
	{
		return this.Read(buffer.AsSpan(offset, count));
	}

	/// <inheritdoc/>
	/// <exception cref="IppTransferStalledException">The read took longer than the stall timeout.</exception>
	public override int Read(Span<byte> buffer)
	{
		// A blocking read of a socket doesn't see a token, so it is made through the asynchronous one, which does,
		// into a rented buffer, as a span can't be held across the wait
		byte[] bytes = System.Buffers.ArrayPool<byte>.Shared.Rent(buffer.Length);

		try
		{
			int read = this.ReadAsync(bytes.AsMemory(0, buffer.Length), CancellationToken.None).AsTask().GetAwaiter().GetResult();
			bytes.AsSpan(0, read).CopyTo(buffer);

			return read;
		}
		finally
		{
			System.Buffers.ArrayPool<byte>.Shared.Return(bytes);
		}
	}

	/// <inheritdoc/>
	/// <exception cref="IppTransferStalledException">The read took longer than the stall timeout.</exception>
	public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
	{
		return this.ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
	}

	/// <inheritdoc/>
	/// <exception cref="IppTransferStalledException">The read took longer than the stall timeout.</exception>
	public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
	{
		this.watch.StartRead();

		try
		{
			using CancellationTokenSource read = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, this.watch.Token);

			return await this.inner.ReadAsync(buffer, read.Token).ConfigureAwait(false);
		}
		catch (Exception exception) when (this.watch.HasStalled && !cancellationToken.IsCancellationRequested)
		{
			// However the cancelled read failed, the cause was the stall; the reader's own cancellation passes through
			throw this.watch.CreateStalledException(exception);
		}
		finally
		{
			this.watch.EndRead();
		}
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
			this.inner.Dispose();
		}

		base.Dispose(disposing);
	}
}
