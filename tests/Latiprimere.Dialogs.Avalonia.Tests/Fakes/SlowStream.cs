namespace Latiprimere.Dialogs.Avalonia.Tests.Fakes;

/// <summary>
/// A document on a slow drive: each read takes a moment and gives one byte.
/// </summary>
/// <param name="bytes">The document.</param>
/// <param name="canSeek">Whether it says it can seek.</param>
internal sealed class SlowStream(byte[] bytes, bool canSeek) : MemoryStream(bytes)
{
	/// <summary>How long a read takes.</summary>
	private static readonly TimeSpan ReadTime = TimeSpan.FromMilliseconds(10);

	private int reads;   // How many reads have begun
	private int reading; // How many are under way

	/// <summary>Gets how many reads have begun.</summary>
	public int Reads
	{
		get
		{
			return Volatile.Read(ref this.reads);
		}
	}

	/// <summary>Gets a value indicating whether it is being read now.</summary>
	public bool IsBeingRead
	{
		get
		{
			return Volatile.Read(ref this.reading) > 0;
		}
	}

	/// <inheritdoc/>
	public override bool CanSeek
	{
		get
		{
			return canSeek;
		}
	}

	/// <inheritdoc/>
	public override int Read(byte[] buffer, int offset, int count)
	{
		Interlocked.Increment(ref this.reads);
		Interlocked.Increment(ref this.reading);
		Thread.Sleep(SlowStream.ReadTime);
		int read = base.Read(buffer, offset, Math.Min(1, count));
		Interlocked.Decrement(ref this.reading);

		return read;
	}

	/// <inheritdoc/>
	public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
	{
		byte[] bytes = new byte[1];
		int read = this.Read(bytes, 0, 1);
		bytes.AsSpan(0, read).CopyTo(buffer.Span);

		return ValueTask.FromResult(read);
	}
}
