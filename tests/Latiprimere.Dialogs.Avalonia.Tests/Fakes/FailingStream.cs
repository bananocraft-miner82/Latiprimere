namespace Latiprimere.Dialogs.Avalonia.Tests.Fakes;

/// <summary>
/// A document that can't seek, of which one read fails, and the next goes on after what was lost.
/// </summary>
/// <param name="bytes">The document, read a byte at a time.</param>
/// <param name="failsAfter">How many reads work first.</param>
internal sealed class FailingStream(byte[] bytes, int failsAfter) : MemoryStream(bytes)
{
	private int reads; // How many reads there were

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
		int count = base.Read(buffer.Span[..1]);

		return this.reads++ == failsAfter ? throw new IOException("The connection was lost.") : ValueTask.FromResult(count);
	}
}
