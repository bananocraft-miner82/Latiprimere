namespace Latiprimere;

/// <summary>
/// Streams read one after another as one, each from where it was when joined, for raw documents sent as one upload or
/// one spooler job (ADR 0087). It can seek, as a retry or each copy of a raw job does, when every part can. It only
/// reads, and leaves its parts open for their owner.
/// </summary>
internal sealed class ConcatenatedStream : Stream
{
	private readonly Stream[] parts;  // The streams, in order
	private readonly long[]? starts;  // Where each part started, or null if one can't seek
	private readonly long[]? lengths; // How much of each part is read, or null if one can't seek
	private int current;              // The part being read
	private long position;            // Where reading is in the whole

	/// <summary>
	/// Initialises a new instance of the <see cref="ConcatenatedStream"/> class.
	/// </summary>
	/// <param name="parts">The streams, in order, each read from where it is now.</param>
	internal ConcatenatedStream(IReadOnlyList<Stream> parts)
	{
		ArgumentNullException.ThrowIfNull(parts);

		this.parts = [.. parts];

		if (this.parts.All(part => part.CanSeek))
		{
			this.starts = this.parts.Select(part => part.Position).ToArray();
			this.lengths = this.parts.Select(part => Math.Max(0, part.Length - part.Position)).ToArray();
		}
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
			return this.starts is not null;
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
			return this.lengths?.Sum() ?? throw new NotSupportedException();
		}
	}

	/// <inheritdoc/>
	public override long Position
	{
		get
		{
			return this.position;
		}

		set
		{
			this.Seek(value, SeekOrigin.Begin);
		}
	}

	/// <inheritdoc/>
	public override int Read(byte[] buffer, int offset, int count)
	{
		ArgumentNullException.ThrowIfNull(buffer);

		return this.Read(buffer.AsSpan(offset, count));
	}

	/// <inheritdoc/>
	public override int Read(Span<byte> buffer)
	{
		while (this.current < this.parts.Length && buffer.Length > 0)
		{
			int read = this.parts[this.current].Read(buffer);

			if (read > 0)
			{
				this.position += read;

				return read;
			}

			this.current++;
		}

		return 0;
	}

	/// <inheritdoc/>
	public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(buffer);

		return this.ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
	}

	/// <inheritdoc/>
	public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
	{
		while (this.current < this.parts.Length && buffer.Length > 0)
		{
			int read = await this.parts[this.current].ReadAsync(buffer, cancellationToken).ConfigureAwait(false);

			if (read > 0)
			{
				this.position += read;

				return read;
			}

			this.current++;
		}

		return 0;
	}

	/// <inheritdoc/>
	public override long Seek(long offset, SeekOrigin origin)
	{
		if (this.starts is null || this.lengths is null)
		{
			throw new NotSupportedException();
		}

		long target = origin switch
		{
			SeekOrigin.Begin   => offset,
			SeekOrigin.Current => this.position + offset,
			SeekOrigin.End     => this.Length + offset,
			_                  => throw new ArgumentOutOfRangeException(nameof(origin))
		};

		ArgumentOutOfRangeException.ThrowIfNegative(target, nameof(offset));

		// Each part before the target is left at its end, the one holding it at the target, and those after at their start
		long remaining = target;
		this.current = this.parts.Length;

		for (int index = 0; index < this.parts.Length; index++)
		{
			long within = Math.Clamp(remaining, 0, this.lengths[index]);
			this.parts[index].Position = this.starts[index] + within;

			if (this.current == this.parts.Length && remaining < this.lengths[index])
			{
				this.current = index;
			}

			remaining -= within;
		}

		this.position = target;

		return target;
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
}
