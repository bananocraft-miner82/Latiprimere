namespace Latiprimere.Scanning.Tests.Fakes;

/// <summary>
/// A stream whose writes fail once it is told to, as when a disk is full.
/// </summary>
internal sealed class FailingStream : MemoryStream
{
	/// <summary>Gets or sets a value indicating whether writes fail.</summary>
	public bool IsFailing { get; set; }

	/// <inheritdoc/>
	public override void Write(byte[] buffer, int offset, int count)
	{
		// Every write comes here: copying from one memory stream to another is never asynchronous
		if (this.IsFailing)
		{
			throw new IOException("The disk is full.");
		}

		base.Write(buffer, offset, count);
	}
}
