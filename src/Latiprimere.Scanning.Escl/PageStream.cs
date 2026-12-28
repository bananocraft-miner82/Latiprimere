namespace Latiprimere.Scanning.Escl;

/// <summary>
/// A page as it comes from the scanner, with the connection it comes over, which it closes when disposed. How reading it
/// fails is turned into a <see cref="ScanException"/>.
/// </summary>
internal sealed class PageStream : Stream
{
	private readonly Stream inner;                 // The answer's body
	private readonly HttpResponseMessage response; // The answer, disposed with this stream
	private readonly StallWatch watch;             // Times the reads, disposed with this stream
	private readonly Action<Exception, CancellationToken> throwFailure; // Throws what a read's failure means

	/// <summary>
	/// Initialises a new instance of the <see cref="PageStream"/> class.
	/// </summary>
	/// <param name="inner">The answer's body.</param>
	/// <param name="response">The answer.</param>
	/// <param name="watch">Times the reads.</param>
	/// <param name="throwFailure">Throws what a read's failure means, given the reader's token.</param>
	internal PageStream(Stream inner, HttpResponseMessage response, StallWatch watch, Action<Exception, CancellationToken> throwFailure)
	{
		this.inner = new StallGuardedReadStream(inner, watch);
		this.response = response;
		this.watch = watch;
		this.throwFailure = throwFailure;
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
		try
		{
			return await this.inner.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
		}
		catch (Exception exception) when (exception is not ObjectDisposedException)
		{
			this.throwFailure(exception, cancellationToken);

			throw;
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
			this.response.Dispose();
			this.watch.Dispose();
		}

		base.Dispose(disposing);
	}
}
