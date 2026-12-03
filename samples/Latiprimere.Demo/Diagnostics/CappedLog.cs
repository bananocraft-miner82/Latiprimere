namespace Latiprimere.Demo.Diagnostics;

/// <summary>
/// The last entries of something collected from any thread, such as log entries or spans: at most a number of them,
/// the oldest dropped and counted, each numbered as it arrives so a page can read only what is new.
/// </summary>
/// <typeparam name="T">The kind of entry.</typeparam>
internal sealed class CappedLog<T>
{
	private readonly Lock gate = new Lock();                                    // Guards everything below
	private readonly Queue<(long Sequence, T Entry)> entries = new Queue<(long Sequence, T Entry)>(); // Oldest first
	private long lastSequence;                                                  // The number given the last entry added
	private long dropped;                                                       // Entries dropped since the last Clear

	/// <summary>
	/// Initialises a new instance of the <see cref="CappedLog{T}"/> class.
	/// </summary>
	/// <param name="capacity">How many entries it keeps.</param>
	public CappedLog(int capacity)
	{
		ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);

		this.Capacity = capacity;
	}

	/// <summary>Gets how many entries it keeps.</summary>
	public int Capacity { get; }

	/// <summary>
	/// Adds an entry, dropping the oldest if it is full.
	/// </summary>
	/// <param name="entry">The entry.</param>
	public void Add(T entry)
	{
		lock (this.gate)
		{
			this.entries.Enqueue((++this.lastSequence, entry));

			if (this.entries.Count > this.Capacity)
			{
				this.entries.Dequeue();
				this.dropped++;
			}
		}
	}

	/// <summary>
	/// Reads the entries added after the one numbered, and how many have been dropped.
	/// </summary>
	/// <param name="afterSequence">The number of the last entry already read, or 0 for every entry.</param>
	/// <returns>The entries, oldest first, the number of the last, and the count dropped.</returns>
	public CappedLogRead<T> ReadAfter(long afterSequence)
	{
		lock (this.gate)
		{
			List<T> read = [];

			foreach ((long sequence, T entry) in this.entries)
			{
				if (sequence > afterSequence)
				{
					read.Add(entry);
				}
			}

			return new CappedLogRead<T>(read, Math.Max(afterSequence, this.lastSequence), this.dropped);
		}
	}

	/// <summary>
	/// Forgets every entry, and the count dropped. Numbering carries on, so nothing read before is read again.
	/// </summary>
	public void Clear()
	{
		lock (this.gate)
		{
			this.entries.Clear();
			this.dropped = 0;
		}
	}
}
