using System.Diagnostics;
using System.Runtime.CompilerServices;
using Latiprimere.Telemetry;

namespace Latiprimere;

/// <summary>
/// The catalog's own print job, around a print system's, as <see cref="CatalogPrinter"/> is around its printer
/// (ADR 0055). It records a span for cancelling, holding, releasing, restarting and reordering the job, and, for a job
/// submitted through the catalog, counts it once when its final state is seen (ADR 0065, ADR 0077).
/// </summary>
internal sealed class CatalogPrintJob : IPrintJob
{
	private readonly IPrintJob job;              // The print system's job
	private readonly string printSystemName;     // Its print system, as telemetry names it
	private readonly bool isCountedWhenFinished; // Whether its final state is counted: only for a job submitted here
	private int restarts;                        // Restarts accepted: each starts a new end to count
	private int lastCountedEnd = -1;             // The restart count whose end has been counted, -1 for none

	/// <summary>
	/// Initialises a new instance of the <see cref="CatalogPrintJob"/> class.
	/// </summary>
	/// <param name="job">The print system's job.</param>
	/// <param name="printSystemName">Its print system's name.</param>
	/// <param name="isCountedWhenFinished">Whether its final state is counted.</param>
	private CatalogPrintJob(IPrintJob job, string printSystemName, bool isCountedWhenFinished)
	{
		this.job = job;
		this.printSystemName = printSystemName;
		this.isCountedWhenFinished = isCountedWhenFinished;
	}

	/// <inheritdoc/>
	public string Id
	{
		get
		{
			return this.job.Id;
		}
	}

	/// <inheritdoc/>
	public string PrinterId
	{
		get
		{
			return this.job.PrinterId;
		}
	}

	/// <summary>
	/// Wraps a print system's job, unless it is wrapped already.
	/// </summary>
	/// <param name="job">The job.</param>
	/// <param name="printSystemName">Its print system's name, as <see cref="IPrintSystem.Name"/> gives it.</param>
	/// <param name="isCountedWhenFinished">Whether to count its final state when it is seen: for a job just submitted,
	/// not for one looked up by its ID, which may be looked up again and again.</param>
	/// <returns>The catalog's job.</returns>
	internal static IPrintJob Wrap(IPrintJob job, string printSystemName, bool isCountedWhenFinished)
	{
		return job is CatalogPrintJob ? job : new CatalogPrintJob(job, printSystemName, isCountedWhenFinished);
	}

	/// <inheritdoc/>
	public async Task<PrintJobStatus> GetStatusAsync(CancellationToken cancellationToken = default)
	{
		// The restarts as the request goes, so a final state read before a restart isn't counted as the new end
		int restartsSeen = Volatile.Read(ref this.restarts);
		PrintJobStatus status = await this.job.GetStatusAsync(cancellationToken).ConfigureAwait(false);
		this.RecordIfFinished(status, restartsSeen);

		return status;
	}

	/// <inheritdoc/>
	public async Task<bool> CancelAsync(CancellationToken cancellationToken = default)
	{
		using Activity? activity = CatalogTelemetry.StartSpan(CatalogTelemetry.CancelSpan, this.printSystemName, this.job.PrinterId);
		activity?.SetTag(CatalogTelemetry.JobIdTag, this.job.Id);

		try
		{
			bool isCanceled = await this.job.CancelAsync(cancellationToken).ConfigureAwait(false);
			activity?.SetTag(CatalogTelemetry.CanceledTag, isCanceled);

			return isCanceled;
		}
		catch (Exception exception)
		{
			// Recorded and thrown on as it was
			CatalogTelemetry.RecordException(activity, exception, cancellationToken);

			throw;
		}
	}

	/// <inheritdoc/>
	public Task<bool> HoldAsync(CancellationToken cancellationToken = default)
	{
		return this.ChangeAsync(CatalogTelemetry.HoldSpan, this.job.HoldAsync, cancellationToken);
	}

	/// <inheritdoc/>
	public Task<bool> ReleaseAsync(CancellationToken cancellationToken = default)
	{
		return this.ChangeAsync(CatalogTelemetry.ReleaseSpan, this.job.ReleaseAsync, cancellationToken);
	}

	/// <inheritdoc/>
	/// <remarks>A restarted job's next final state is counted too, as it is a new end, not a new submission.</remarks>
	public async Task<bool> RestartAsync(CancellationToken cancellationToken = default)
	{
		bool isRestarted = await this.ChangeAsync(CatalogTelemetry.RestartSpan, this.job.RestartAsync, cancellationToken).ConfigureAwait(false);

		if (isRestarted)
		{
			Interlocked.Increment(ref this.restarts);
		}

		return isRestarted;
	}

	/// <inheritdoc/>
	public Task<bool> SetPriorityAsync(int priority, CancellationToken cancellationToken = default)
	{
		ArgumentOutOfRangeException.ThrowIfLessThan(priority, PrintOptions.MinimumPriority);
		ArgumentOutOfRangeException.ThrowIfGreaterThan(priority, PrintOptions.MaximumPriority);

		return this.ChangeAsync(CatalogTelemetry.SetPrioritySpan, token => this.job.SetPriorityAsync(priority, token), cancellationToken);
	}

	/// <inheritdoc/>
	public async IAsyncEnumerable<PrintJobStatus> WatchStatusAsync
	(
		TimeSpan                                   pollInterval,
		[EnumeratorCancellation] CancellationToken cancellationToken = default
	)
	{
		IAsyncEnumerator<PrintJobStatus> statuses = this.job.WatchStatusAsync(pollInterval, cancellationToken).GetAsyncEnumerator(cancellationToken);

		try
		{
			while (true)
			{
				// As for GetStatusAsync: the restarts as each status is waited for
				int restartsSeen = Volatile.Read(ref this.restarts);

				if (!await statuses.MoveNextAsync().ConfigureAwait(false))
				{
					break;
				}

				this.RecordIfFinished(statuses.Current, restartsSeen);

				yield return statuses.Current;
			}
		}
		finally
		{
			await statuses.DisposeAsync().ConfigureAwait(false);
		}
	}

	/// <inheritdoc/>
	public T? GetFeature<T>()
		where T : class
	{
		return this as T ?? this.job.GetFeature<T>();
	}

	/// <summary>
	/// Asks the print system's job for a change, in a span of its own, recording whether it was made.
	/// </summary>
	/// <param name="spanName">The span's name.</param>
	/// <param name="change">Asks for the change.</param>
	/// <param name="cancellationToken">A token to cancel the request.</param>
	/// <returns>Whether the print system made it.</returns>
	private async Task<bool> ChangeAsync(string spanName, Func<CancellationToken, Task<bool>> change, CancellationToken cancellationToken)
	{
		using Activity? activity = CatalogTelemetry.StartSpan(spanName, this.printSystemName, this.job.PrinterId);
		activity?.SetTag(CatalogTelemetry.JobIdTag, this.job.Id);

		try
		{
			bool isChanged = await change(cancellationToken).ConfigureAwait(false);
			activity?.SetTag(CatalogTelemetry.JobChangedTag, isChanged);

			return isChanged;
		}
		catch (Exception exception)
		{
			// Recorded and thrown on as it was
			CatalogTelemetry.RecordException(activity, exception, cancellationToken);

			throw;
		}
	}

	/// <summary>
	/// Counts a job submitted here the first time it is seen in a final state, however often that state is read again:
	/// once for each time it was printed, its first and each restart's (ADR 0077). A final state read while a restart
	/// was being made belongs to the print before it, so it can't be counted as the restart's end.
	/// </summary>
	/// <param name="status">The status just read.</param>
	/// <param name="restartsSeen">The restarts accepted when the status was asked for.</param>
	private void RecordIfFinished(PrintJobStatus status, int restartsSeen)
	{
		if (!this.isCountedWhenFinished || !status.IsTerminal)
		{
			return;
		}

		int counted = Volatile.Read(ref this.lastCountedEnd);

		while (counted < restartsSeen)
		{
			int found = Interlocked.CompareExchange(ref this.lastCountedEnd, restartsSeen, counted);

			if (found == counted)
			{
				CatalogTelemetry.RecordFinished(this.printSystemName, status.State);

				return;
			}

			counted = found;
		}
	}
}
