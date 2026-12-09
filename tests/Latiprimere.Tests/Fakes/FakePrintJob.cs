namespace Latiprimere.Tests.Fakes;

/// <summary>
/// An in-memory print job that reports a scripted sequence of statuses, one per status request.
/// Once the script runs out, the last status is reported for every further request.
/// </summary>
internal sealed class FakePrintJob : IPrintJob
{
	private readonly Queue<PrintJobStatus> scriptedStatuses; // Statuses still to report, in order
	private PrintJobStatus lastStatus;                       // Most recently reported status

	/// <summary>
	/// Initialises a new instance of the <see cref="FakePrintJob"/> class.
	/// </summary>
	/// <param name="firstStatus">The status reported by the first request.</param>
	/// <param name="laterStatuses">The statuses reported by later requests, in order.</param>
	public FakePrintJob(PrintJobStatus firstStatus, params PrintJobStatus[] laterStatuses)
	{
		this.lastStatus = firstStatus;
		this.scriptedStatuses = new Queue<PrintJobStatus>(laterStatuses.Prepend(firstStatus));
	}

	/// <summary>
	/// Gets the job identifier.
	/// </summary>
	public string Id
	{
		get
		{
			return this.lastStatus.JobId;
		}
	}

	/// <summary>
	/// Gets the identifier of the printer the job was submitted to.
	/// </summary>
	public string PrinterId { get; init; } = "printer-1";

	/// <summary>
	/// Gets the number of times the job's status has been requested.
	/// </summary>
	public int StatusRequestCount { get; private set; }

	/// <summary>
	/// Gets the failure each read after the first throws, <see cref="FailuresAfterFirst"/> times, before the script
	/// goes on: a printer that drops off the network for a moment.
	/// </summary>
	public PrintException? FailureAfterFirst { get; init; }

	/// <summary>
	/// Gets how many reads after the first throw <see cref="FailureAfterFirst"/>.
	/// </summary>
	public int FailuresAfterFirst { get; init; }

	/// <summary>
	/// Gets an exception to throw once the script has run out, instead of repeating the last status, as when the
	/// printer stops answering partway through.
	/// </summary>
	public PrintException? FailureAfterScript { get; init; }

	/// <summary>
	/// Reports the next scripted status; once the script has run out, throws <see cref="FailureAfterScript"/> if set,
	/// or repeats the last status.
	/// </summary>
	/// <param name="cancellationToken">Not used.</param>
	/// <returns>The status.</returns>
	/// <exception cref="PrintException">The script has run out and <see cref="FailureAfterScript"/> is set.</exception>
	public Task<PrintJobStatus> GetStatusAsync(CancellationToken cancellationToken)
	{
		// Advance through the script, holding on the final entry
		this.StatusRequestCount++;

		if (this.FailureAfterFirst is not null && this.StatusRequestCount > 1 && this.StatusRequestCount <= 1 + this.FailuresAfterFirst)
		{
			return Task.FromException<PrintJobStatus>(this.FailureAfterFirst);
		}

		if (this.scriptedStatuses.Count > 0)
		{
			this.lastStatus = this.scriptedStatuses.Dequeue();
		}
		else if (this.FailureAfterScript is not null)
		{
			return Task.FromException<PrintJobStatus>(this.FailureAfterScript);
		}

		// The status is the one read now, answered once the gate opens, as a slow print system's would be
		PrintJobStatus status = this.lastStatus;

		return this.StatusAnswerGate is null ? Task.FromResult(status) : this.StatusAnswerGate.ContinueWith(_ => status, TaskScheduler.Default);
	}

	/// <summary>
	/// Gets or sets a task the next status answers wait for, with the status read when asked; or <see langword="null"/>
	/// to answer at once.
	/// </summary>
	public Task? StatusAnswerGate { get; set; }

	/// <summary>
	/// Accepts the cancellation unless the last status reported was final.
	/// </summary>
	/// <param name="cancellationToken">Not used.</param>
	/// <returns>Whether the job was still running.</returns>
	public Task<bool> CancelAsync(CancellationToken cancellationToken)
	{
		return Task.FromResult(!this.lastStatus.IsTerminal);
	}

	/// <summary>
	/// Gets the changes asked of the job, in order: <c>hold</c>, <c>release</c>, <c>restart</c>, or
	/// <c>priority N</c>.
	/// </summary>
	public List<string> Changes { get; } = [];

	/// <summary>
	/// Gets what each change gives: whether the job was changed.
	/// </summary>
	public bool IsChanged { get; init; } = true;

	/// <summary>
	/// Gets a failure each change throws, or <see langword="null"/>.
	/// </summary>
	public Exception? ChangeFailure { get; init; }

	/// <summary>Records the hold.</summary>
	/// <param name="cancellationToken">Not used.</param>
	/// <returns><see cref="IsChanged"/>.</returns>
	public Task<bool> HoldAsync(CancellationToken cancellationToken)
	{
		return this.RecordChange("hold");
	}

	/// <summary>Records the release.</summary>
	/// <param name="cancellationToken">Not used.</param>
	/// <returns><see cref="IsChanged"/>.</returns>
	public Task<bool> ReleaseAsync(CancellationToken cancellationToken)
	{
		return this.RecordChange("release");
	}

	/// <summary>Records the restart.</summary>
	/// <param name="cancellationToken">Not used.</param>
	/// <returns><see cref="IsChanged"/>.</returns>
	public Task<bool> RestartAsync(CancellationToken cancellationToken)
	{
		return this.RecordChange("restart");
	}

	/// <summary>Records the priority.</summary>
	/// <param name="priority">The priority.</param>
	/// <param name="cancellationToken">Not used.</param>
	/// <returns><see cref="IsChanged"/>.</returns>
	public Task<bool> SetPriorityAsync(int priority, CancellationToken cancellationToken)
	{
		return this.RecordChange(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"priority {priority}"));
	}

	/// <summary>
	/// Records a change, then fails as set, or gives <see cref="IsChanged"/>.
	/// </summary>
	/// <param name="change">The change.</param>
	/// <returns>Whether the job was changed.</returns>
	private Task<bool> RecordChange(string change)
	{
		this.Changes.Add(change);

		return this.ChangeFailure is null ? Task.FromResult(this.IsChanged) : Task.FromException<bool>(this.ChangeFailure);
	}
}
