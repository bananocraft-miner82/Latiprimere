namespace Latiprimere.Testing.Fakes;

/// <summary>
/// One connection to a <see cref="FakeSocketPrinter"/>: what it sent, and how it ended.
/// </summary>
public sealed class FakeSocketConnection
{
	private readonly Lock gate = new Lock();                         // Guards the fields below
	private readonly List<byte> received = new List<byte>();          // What the client sent
	private bool hasEnded;                                            // Whether the connection is over
	private bool wasReset;                                            // Whether it ended in a reset
	private bool sawEnd;                                              // Whether the client closed its side cleanly

	/// <summary>Gets what the client sent so far.</summary>
	public byte[] Data
	{
		get
		{
			lock (this.gate)
			{
				return this.received.ToArray();
			}
		}
	}

	/// <summary>Gets a value indicating whether the connection is over.</summary>
	public bool HasEnded
	{
		get
		{
			lock (this.gate)
			{
				return this.hasEnded;
			}
		}
	}

	/// <summary>Gets a value indicating whether it ended in a reset, from either side.</summary>
	public bool WasReset
	{
		get
		{
			lock (this.gate)
			{
				return this.wasReset;
			}
		}
	}

	/// <summary>Gets a value indicating whether the client shut down its sending side cleanly.</summary>
	public bool SawEnd
	{
		get
		{
			lock (this.gate)
			{
				return this.sawEnd;
			}
		}
	}

	/// <summary>
	/// Records bytes the client sent.
	/// </summary>
	/// <param name="data">The bytes.</param>
	internal void Append(ReadOnlySpan<byte> data)
	{
		lock (this.gate)
		{
			this.received.AddRange(data);
		}
	}

	/// <summary>
	/// Records that the connection is over.
	/// </summary>
	/// <param name="wasReset">Whether it ended in a reset.</param>
	/// <param name="sawEnd">Whether the client shut down its sending side cleanly.</param>
	internal void End(bool wasReset, bool sawEnd)
	{
		lock (this.gate)
		{
			this.hasEnded = true;
			this.wasReset = wasReset;
			this.sawEnd = sawEnd;
		}
	}
}
