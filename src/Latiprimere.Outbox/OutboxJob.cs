using System.Runtime.CompilerServices;
using System.Threading.Channels;
using Latiprimere.Outbox.Sending;
using Latiprimere.Outbox.Storage;

namespace Latiprimere.Outbox;

/// <summary>
/// A job in a <see cref="PrintOutbox"/>: kept on disk until it is sent to its printer, fails or expires.
/// </summary>
public sealed class OutboxJob
{
	private readonly OutboxSender sender;        // The outbox's sender, which has the job
	private OutboxJobRecord last;                // The job as last seen, for once its record is deleted

	/// <summary>
	/// Initialises a new instance of the <see cref="OutboxJob"/> class.
	/// </summary>
	/// <param name="sender">The outbox's sender.</param>
	/// <param name="record">The job, as it is now.</param>
	internal OutboxJob(OutboxSender sender, OutboxJobRecord record)
	{
		this.sender = sender;
		this.last = record;
	}

	/// <summary>
	/// Gets the job's identifier in the outbox, for <see cref="PrintOutbox.GetJobAsync"/>.
	/// </summary>
	public string Id
	{
		get
		{
			return this.last.Id;
		}
	}

	/// <summary>
	/// Gets the identifier of the printer it is for.
	/// </summary>
	public string PrinterId
	{
		get
		{
			return this.last.PrinterId;
		}
	}

	/// <summary>
	/// Gets when it was queued.
	/// </summary>
	public DateTimeOffset QueuedAt
	{
		get
		{
			return this.last.QueuedAt;
		}
	}

	/// <summary>
	/// Gets what it is known by where it came from, or <see langword="null"/>: the office end of cloud printing keeps
	/// the cloud's printer and job here (ADR 0094).
	/// </summary>
	internal string? Reference
	{
		get
		{
			return this.last.Reference;
		}
	}

	/// <summary>
	/// Gets where the job has got to.
	/// </summary>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>Its status now; the last one known, once its record has been deleted.</returns>
	public Task<OutboxJobStatus> GetStatusAsync(CancellationToken cancellationToken = default)
	{
		cancellationToken.ThrowIfCancellationRequested();

		return Task.FromResult(OutboxJob.ToStatus(this.Refresh()));
	}

	/// <summary>
	/// Follows the job: gives its status now, then each change, and ends once it is finished, or
	/// <see cref="OutboxJobState.Unknown"/>, as it changes no more on its own.
	/// </summary>
	/// <param name="cancellationToken">A token to stop following it; the job carries on.</param>
	/// <returns>Its statuses.</returns>
	public async IAsyncEnumerable<OutboxJobStatus> WatchStatusAsync([EnumeratorCancellation] CancellationToken cancellationToken = default)
	{
		Channel<OutboxJobRecord> changes = Channel.CreateUnbounded<OutboxJobRecord>(new UnboundedChannelOptions { SingleReader = true });
		Action<OutboxJobRecord> listen = record =>
		{
			if (string.Equals(record.Id, this.last.Id, StringComparison.Ordinal))
			{
				changes.Writer.TryWrite(record);
			}
		};

		// Listening before reading the job, so no change falls between; one already read is passed over
		this.sender.JobChanged += listen;

		try
		{
			OutboxJobRecord seen = this.Refresh();

			yield return OutboxJob.ToStatus(seen);

			while (!OutboxJob.IsSettled(seen) && await changes.Reader.WaitToReadAsync(cancellationToken).ConfigureAwait(false))
			{
				while (!OutboxJob.IsSettled(seen) && changes.Reader.TryRead(out OutboxJobRecord? changed))
				{
					if (changed == seen)
					{
						continue;
					}

					seen = changed;
					this.last = changed;

					yield return OutboxJob.ToStatus(changed);
				}
			}
		}
		finally
		{
			this.sender.JobChanged -= listen;
		}
	}

	/// <summary>
	/// Cancels the job while it waits, or once its fate is <see cref="OutboxJobState.Unknown"/>, and deletes its
	/// documents. Once sent, it is the printer's job: cancel it through
	/// <see cref="IPrinter.GetJobAsync(string, CancellationToken)"/> and <see cref="IPrintJob.CancelAsync"/>.
	/// </summary>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>Whether it was canceled: not if it is being sent or has finished.</returns>
	public Task<bool> CancelAsync(CancellationToken cancellationToken = default)
	{
		return this.sender.CancelAsync(this.last.Id, cancellationToken);
	}

	/// <summary>
	/// Makes a job's status from its record.
	/// </summary>
	/// <param name="record">The record.</param>
	/// <returns>The status.</returns>
	internal static OutboxJobStatus ToStatus(OutboxJobRecord record)
	{
		return new OutboxJobStatus
		{
			JobId         = record.Id,
			PrinterId     = record.PrinterId,
			State         = record.State switch
			{
				OutboxRecordState.Waiting  => OutboxJobState.Waiting,
				OutboxRecordState.Sending  => OutboxJobState.Sending,
				OutboxRecordState.Sent     => OutboxJobState.Sent,
				OutboxRecordState.Failed   => OutboxJobState.Failed,
				OutboxRecordState.Expired  => OutboxJobState.Expired,
				OutboxRecordState.Canceled => OutboxJobState.Canceled,
				_                          => OutboxJobState.Unknown
			},
			QueuedAt      = record.QueuedAt,
			Attempts      = record.Attempts,
			LastAttemptAt = record.LastAttemptAt,
			NextAttemptAt = record.NextAttemptAt,
			FinishedAt    = record.FinishedAt,
			PrinterJobId  = record.PrinterJobId,
			Reason        = record.Reason
		};
	}

	/// <summary>
	/// Gets whether a job changes no more on its own: it is finished, or its fate is unknown.
	/// </summary>
	/// <param name="record">The job.</param>
	/// <returns>Whether it is settled.</returns>
	private static bool IsSettled(OutboxJobRecord record)
	{
		return record.IsFinished || record.State == OutboxRecordState.Unknown;
	}

	/// <summary>
	/// Reads the job as it is now, keeping it for once its record is deleted.
	/// </summary>
	/// <returns>The job, or as it was last seen.</returns>
	private OutboxJobRecord Refresh()
	{
		OutboxJobRecord? current = this.sender.GetJob(this.last.Id);

		if (current is not null)
		{
			this.last = current;
		}

		return this.last;
	}
}
