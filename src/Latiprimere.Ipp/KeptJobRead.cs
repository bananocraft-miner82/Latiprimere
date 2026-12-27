namespace Latiprimere.Ipp;

/// <summary>
/// The read of a job's status whose counts the job keeps once the print system forgets it, if the read was final
/// (ADR 0084), for an IPP job and a Windows spooler job alike.
/// </summary>
/// <remarks>
/// A read is kept unless the job has been restarted since it was asked, or it would replace one read once the job had
/// finished with one read while it ran: two reads at once may be answered out of order, and a job doesn't go back
/// from finished except by a restart (S-02 of the ADR 0084 audit). Safe to use from several threads at once.
/// </remarks>
internal sealed class KeptJobRead
{
	private Snapshot snapshot = new Snapshot(null, 0); // The read kept and its run, replaced whole

	/// <summary>
	/// Gets the run, how many times the job has been restarted: taken before a read is asked, and given to
	/// <see cref="Keep"/> with its answer.
	/// </summary>
	internal int Run
	{
		get
		{
			return Volatile.Read(ref this.snapshot).Run;
		}
	}

	/// <summary>
	/// Gets the read kept, or <see langword="null"/> where none is.
	/// </summary>
	internal PrintJobStatus? Status
	{
		get
		{
			return Volatile.Read(ref this.snapshot).Status;
		}
	}

	/// <summary>
	/// Keeps a read of the job's status, unless the job has been restarted since it was asked, or a read once the job
	/// had finished is kept already and this one was read while it ran.
	/// </summary>
	/// <param name="status">The status read.</param>
	/// <param name="run">The run the read was asked in, from <see cref="Run"/> before it was asked.</param>
	internal void Keep(PrintJobStatus status, int run)
	{
		Snapshot kept = Volatile.Read(ref this.snapshot);

		while (kept.Run == run && (status.IsTerminal || kept.Status is not { IsTerminal: true }))
		{
			Snapshot found = Interlocked.CompareExchange(ref this.snapshot, new Snapshot(status, run), kept);

			if (ReferenceEquals(found, kept))
			{
				return;
			}

			kept = found;
		}
	}

	/// <summary>
	/// Starts a new run once the job is restarted, keeping no read, so neither the run before's counts nor a read asked
	/// in it are this run's.
	/// </summary>
	internal void StartNewRun()
	{
		Snapshot kept = Volatile.Read(ref this.snapshot);

		while (Interlocked.CompareExchange(ref this.snapshot, new Snapshot(null, kept.Run + 1), kept) is var found && !ReferenceEquals(found, kept))
		{
			kept = found;
		}
	}

	/// <summary>
	/// A read kept, with the run it was asked in.
	/// </summary>
	/// <param name="Status">The status, or <see langword="null"/> where none is kept.</param>
	/// <param name="Run">How many times the job had been restarted when it was asked.</param>
	private sealed record Snapshot(PrintJobStatus? Status, int Run);
}
