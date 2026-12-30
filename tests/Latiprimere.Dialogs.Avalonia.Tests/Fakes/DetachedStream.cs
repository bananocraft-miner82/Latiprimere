namespace Latiprimere.Dialogs.Avalonia.Tests.Fakes;

/// <summary>
/// A document on a drive that can be unplugged: it still says it can seek, and then can't.
/// </summary>
internal sealed class DetachedStream : MemoryStream
{
	/// <summary>
	/// Initialises a new instance of the <see cref="DetachedStream"/> class.
	/// </summary>
	/// <param name="bytes">The document.</param>
	public DetachedStream(byte[] bytes)
		: base(bytes)
	{
	}

	/// <summary>Gets or sets a value indicating whether the drive is unplugged.</summary>
	public bool IsDetached { get; set; }

	/// <inheritdoc/>
	public override long Position
	{
		get
		{
			return base.Position;
		}

		set
		{
			if (this.IsDetached)
			{
				throw new IOException("The drive is gone.");
			}

			base.Position = value;
		}
	}
}
