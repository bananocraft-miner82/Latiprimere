using System.Diagnostics;
using System.Runtime.CompilerServices;
using Latiprimere.Telemetry;

namespace Latiprimere;

/// <summary>
/// The catalog's own print job, around a print system's, as <see cref="CatalogPrinter"/> is around its printer
/// (ADR 0055). It records a span for cancelling the job, and, for a job submitted through the catalog, counts it once
/// when its final state is seen (ADR 0065).
/// </summary>
internal sealed class CatalogPrintJob : IPrintJob
{
	private readonly IPrintJob job;              // The print system's job
	private readonly string printSystemName;     // Its print system, as telemetry names it
	private readonly bool isCountedWhenFinished; // Whether its final state is counted: only for a job submitted here
	private int isFinishRecorded;                // 1 once its final state has been counted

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
		PrintJobStatus status = await this.job.GetStatusAsync(cancellationToken).ConfigureAwait(false);
		this.RecordIfFinished(status);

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
	public async IAsyncEnumerable<PrintJobStatus> WatchStatusAsync
	(
		TimeSpan                                   pollInterval,
		[EnumeratorCancellation] CancellationToken cancellationToken = default
	)
	{
		await foreach (PrintJobStatus status in this.job.WatchStatusAsync(pollInterval, cancellationToken).ConfigureAwait(false))
		{
			this.RecordIfFinished(status);

			yield return status;
		}
	}

	/// <inheritdoc/>
	public T? GetFeature<T>()
		where T : class
	{
		return this as T ?? this.job.GetFeature<T>();
	}

	/// <summary>
	/// Counts a job submitted here the first time it is seen in a final state, however often that state is read again.
	/// </summary>
	/// <param name="status">The status just read.</param>
	private void RecordIfFinished(PrintJobStatus status)
	{
		if (this.isCountedWhenFinished && status.IsTerminal && Interlocked.Exchange(ref this.isFinishRecorded, 1) == 0)
		{
			CatalogTelemetry.RecordFinished(this.printSystemName, status.State);
		}
	}
}
