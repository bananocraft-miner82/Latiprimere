namespace Latiprimere.CloudPrinting.Server.Storage;

/// <summary>
/// A stream that is read once, forwards, and made a block at a time.
/// </summary>
internal abstract class BlockReadStream : Stream
{
	private readonly byte[] block;   // The block being read
	private int position;            // How much of it has been
	private int length;              // How much there is
	private bool isAtEnd;            // Whether there are no more blocks

	/// <summary>
	/// Initialises a new instance of the <see cref="BlockReadStream"/> class.
	/// </summary>
	/// <param name="blockSize">The most a block holds.</param>
	protected BlockReadStream(int blockSize)
	{
		this.block = new byte[blockSize];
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
	public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
	{
		while (this.position == this.length && !this.isAtEnd && !buffer.IsEmpty)
		{
			(this.length, this.isAtEnd) = await this.MakeBlockAsync(this.block, cancellationToken).ConfigureAwait(false);
			this.position = 0;
		}

		int count = Math.Min(buffer.Length, this.length - this.position);
		this.block.AsMemory(this.position, count).CopyTo(buffer);
		this.position += count;

		return count;
	}

	/// <inheritdoc/>
	public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
	{
		return this.ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
	}

	/// <inheritdoc/>
	public override int Read(byte[] buffer, int offset, int count)
	{
		return this.ReadAsync(buffer.AsMemory(offset, count), CancellationToken.None).AsTask().GetAwaiter().GetResult();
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

	/// <summary>
	/// Makes the next block.
	/// </summary>
	/// <param name="output">Where to put it.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>How much there is, which can be nothing, and whether it is the last.</returns>
	protected abstract ValueTask<(int Length, bool IsLast)> MakeBlockAsync(byte[] output, CancellationToken cancellationToken);
}
