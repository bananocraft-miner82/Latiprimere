namespace Latiprimere.CloudPrinting.Server.Tests.Fakes;

/// <summary>
/// A document that can't be read past its first few bytes, as from a share that goes away.
/// </summary>
internal sealed class FailingStream : MemoryStream
{
	private bool isStarted;  // Whether the first bytes have been read

	/// <inheritdoc/>
	public override bool CanSeek
	{
		get
		{
			return false;
		}
	}

	/// <inheritdoc/>
	public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
	{
		return ValueTask.FromResult(this.Read(buffer.Span));
	}

	/// <inheritdoc/>
	public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
	{
		return Task.FromResult(this.Read(buffer.AsSpan(offset, count)));
	}

	/// <inheritdoc/>
	public override int Read(byte[] buffer, int offset, int count)
	{
		return this.Read(buffer.AsSpan(offset, count));
	}

	/// <inheritdoc/>
	public override int Read(Span<byte> buffer)
	{
		if (this.isStarted)
		{
			throw new IOException("the share went away");
		}

		this.isStarted = true;
		"%PDF-"u8.CopyTo(buffer);

		return 5;
	}

	/// <inheritdoc/>
	public override Task CopyToAsync(Stream destination, int bufferSize, CancellationToken cancellationToken)
	{
		throw new IOException("the share went away");
	}
}
