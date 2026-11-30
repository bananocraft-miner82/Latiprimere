namespace Latiprimere.Rendering.Pdfium;

/// <summary>
/// Keeps count of the memory one rasteriser's open PDFs hold, refusing more than a limit
/// (<see cref="PdfiumOptions.MaxOpenDocumentBytes"/>, ADR 0060).
/// </summary>
/// <remarks>
/// Memory is reserved before it is allocated, and released once it has been freed, so the count never falls short of
/// what is held. Reserving never waits: a reservation past the limit is refused at once.
/// </remarks>
internal sealed class PdfiumMemoryBudget
{
	private long held = 0; // Bytes reserved and not yet released

	/// <summary>
	/// Initialises a new instance of the <see cref="PdfiumMemoryBudget"/> class.
	/// </summary>
	/// <param name="limit">The most bytes held at once.</param>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="limit"/> is zero or negative.</exception>
	internal PdfiumMemoryBudget(long limit)
	{
		ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1L);

		this.Limit = limit;
	}

	/// <summary>
	/// Gets the most bytes held at once.
	/// </summary>
	internal long Limit { get; }

	/// <summary>
	/// Gets the bytes reserved and not yet released.
	/// </summary>
	internal long Held
	{
		get
		{
			return Interlocked.Read(ref this.held);
		}
	}

	/// <summary>
	/// Reserves bytes, if that keeps what is held within the limit.
	/// </summary>
	/// <param name="bytes">The bytes to reserve.</param>
	/// <returns>Whether they were reserved; if not, nothing was.</returns>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="bytes"/> is negative.</exception>
	internal bool TryReserve(long bytes)
	{
		ArgumentOutOfRangeException.ThrowIfNegative(bytes);

		long current = Interlocked.Read(ref this.held);

		while (true)
		{
			// Compared this way round, so a large request can't overflow
			if (bytes > this.Limit - current)
			{
				return false;
			}

			long seen = Interlocked.CompareExchange(ref this.held, current + bytes, current);

			if (seen == current)
			{
				return true;
			}

			// Another thread reserved or released in between: try again from what it left
			current = seen;
		}
	}

	/// <summary>
	/// Releases bytes reserved earlier.
	/// </summary>
	/// <param name="bytes">The bytes to release, no more than were reserved.</param>
	internal void Release(long bytes)
	{
		Interlocked.Add(ref this.held, -bytes);
	}
}
