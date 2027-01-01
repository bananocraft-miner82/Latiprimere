using Latiprimere.CloudPrinting.Proxy.Resources;

namespace Latiprimere.CloudPrinting.Proxy.Connections;

/// <summary>
/// Reads a document as it comes from the cloud end: refuses one over the limit, gives up on a connection that stalls,
/// and tells the connection's failures from the disk's.
/// </summary>
internal sealed class DocumentStream : Stream
{
	private readonly Stream inner;        // The document, from the connection
	private readonly long limit;          // The most bytes to take
	private readonly TimeSpan patience;   // How long a read may take
	private long taken;                   // The bytes read

	/// <summary>
	/// Initialises a new instance of the <see cref="DocumentStream"/> class.
	/// </summary>
	/// <param name="inner">The document, from the connection.</param>
	/// <param name="limit">The most bytes to take.</param>
	/// <param name="patience">How long a read may take.</param>
	internal DocumentStream(Stream inner, long limit, TimeSpan patience)
	{
		this.inner = inner;
		this.limit = limit;
		this.patience = patience;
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

	/// <summary>
	/// Gets the bytes read.
	/// </summary>
	internal long Taken
	{
		get
		{
			return this.taken;
		}
	}

	/// <inheritdoc/>
	/// <exception cref="CloudException">The connection failed or stalled.</exception>
	/// <exception cref="DocumentRefusedException">The document is over the limit.</exception>
	public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
	{
		using CancellationTokenSource stalled = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
		stalled.CancelAfter(this.patience);
		int read;

		try
		{
			read = await this.inner.ReadAsync(buffer, stalled.Token).ConfigureAwait(false);
		}
		catch (Exception exception) when (!cancellationToken.IsCancellationRequested && exception is IOException or HttpRequestException or OperationCanceledException)
		{
			throw new CloudException(CloudFailure.Unreachable, ExceptionMessages.ConnectionLost, exception);
		}

		this.taken += read;

		return this.taken > this.limit ? throw new DocumentRefusedException(ExceptionMessages.FormatDocumentTooLarge(this.limit)) : read;
	}

	/// <inheritdoc/>
	public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
	{
		return this.ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
	}

	/// <inheritdoc/>
	public override int Read(byte[] buffer, int offset, int count)
	{
		throw new NotSupportedException();
	}

	/// <inheritdoc/>
	public override void Flush()
	{
		// Nothing is written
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
