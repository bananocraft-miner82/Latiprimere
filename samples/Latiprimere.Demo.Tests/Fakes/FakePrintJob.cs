using System.Runtime.CompilerServices;
using System.Threading.Channels;
using Latiprimere.Dialogs.Avalonia;

namespace Latiprimere.Demo.Tests.Fakes;

/// <summary>
/// A job whose watch gives what the test writes to <see cref="StatusFeed"/>, and that records being cancelled.
/// </summary>
internal sealed class FakePrintJob : IPrintJob
{
	/// <summary>
	/// Initialises a new instance of the <see cref="FakePrintJob"/> class.
	/// </summary>
	/// <param name="id">The job's ID.</param>
	/// <param name="printerId">Its printer's ID.</param>
	public FakePrintJob(string id, string printerId = "office")
	{
		this.Id = id;
		this.PrinterId = printerId;
	}

	/// <inheritdoc/>
	public string Id { get; }

	/// <inheritdoc/>
	public string PrinterId { get; }

	/// <summary>Gets the file, for a job that was saved as a PDF instead of printed.</summary>
	public SavedPdf? Saved { get; init; }

	/// <summary>Gets or sets what reading the status once answers: a waiting job unless the test sets one.</summary>
	public PrintJobStatus? StatusAnswer { get; set; }

	/// <summary>Gets or sets what reading the status once or cancelling throws, or null.</summary>
	public Exception? Failure { get; set; }

	/// <summary>Gets how many times the job was followed.</summary>
	public int WatchCount { get; private set; }

	/// <summary>Gets a value indicating whether the last watch has ended.</summary>
	public bool WatchEnded { get; private set; }

	/// <summary>Gets the statuses the watch gives, as the test writes them.</summary>
	public Channel<PrintJobStatus> StatusFeed { get; } = Channel.CreateUnbounded<PrintJobStatus>();

	/// <summary>Gets or sets what cancelling answers.</summary>
	public bool CancelAnswer { get; set; } = true;

	/// <summary>Gets how many times the job was cancelled.</summary>
	public int CancelCount { get; private set; }

	/// <summary>Gets or sets what holding, releasing, restarting and reordering answer.</summary>
	public bool ChangeAnswer { get; set; } = true;

	/// <summary>Gets the changes asked for, in order: hold, release, restart, or priority N.</summary>
	public List<string> Changes { get; } = [];

	/// <summary>Gets or sets what holding, releasing, restarting and reordering throw, or null.</summary>
	public Exception? ChangeFailure { get; set; }

	/// <inheritdoc/>
	public T? GetFeature<T>()
		where T : class
	{
		return this.Saved as T ?? this as T;
	}

	/// <summary>
	/// Records a change, then throws <see cref="ChangeFailure"/> if set, or answers <see cref="ChangeAnswer"/>.
	/// </summary>
	/// <param name="change">The change.</param>
	/// <returns>The answer.</returns>
	private Task<bool> Change(string change)
	{
		this.Changes.Add(change);

		return this.ChangeFailure != null ? Task.FromException<bool>(this.ChangeFailure) : Task.FromResult(this.ChangeAnswer);
	}

	/// <summary>
	/// Makes a status of this job.
	/// </summary>
	/// <param name="state">Its state.</param>
	/// <param name="pages">The pages printed, or null.</param>
	/// <returns>The status.</returns>
	public PrintJobStatus Status(PrintJobState state, int? pages = null)
	{
		return new PrintJobStatus { JobId = this.Id, State = state, PagesCompleted = pages, Timestamp = DateTimeOffset.Now };
	}

	/// <inheritdoc/>
	public Task<PrintJobStatus> GetStatusAsync(CancellationToken cancellationToken = default)
	{
		if (this.Failure != null)
		{
			throw this.Failure;
		}

		return Task.FromResult(this.StatusAnswer ?? this.Status(PrintJobState.Pending));
	}

	/// <inheritdoc/>
	public Task<bool> CancelAsync(CancellationToken cancellationToken = default)
	{
		this.CancelCount++;

		if (this.Failure != null)
		{
			throw this.Failure;
		}

		return Task.FromResult(this.CancelAnswer);
	}

	/// <inheritdoc/>
	public Task<bool> HoldAsync(CancellationToken cancellationToken = default)
	{
		return this.Change("hold");
	}

	/// <inheritdoc/>
	public Task<bool> ReleaseAsync(CancellationToken cancellationToken = default)
	{
		return this.Change("release");
	}

	/// <inheritdoc/>
	public Task<bool> RestartAsync(CancellationToken cancellationToken = default)
	{
		return this.Change("restart");
	}

	/// <inheritdoc/>
	public Task<bool> SetPriorityAsync(int priority, CancellationToken cancellationToken = default)
	{
		return this.Change(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"priority {priority}"));
	}

	/// <inheritdoc/>
	public async IAsyncEnumerable<PrintJobStatus> WatchStatusAsync(TimeSpan pollInterval, [EnumeratorCancellation] CancellationToken cancellationToken = default)
	{
		this.WatchCount++;
		this.WatchEnded = false;

		try
		{
			// As a real watch, it ends with the job; a feed completed with an exception throws it, as a failed read
			await foreach (PrintJobStatus status in this.StatusFeed.Reader.ReadAllAsync(cancellationToken))
			{
				yield return status;

				if (status.IsTerminal)
				{
					yield break;
				}
			}
		}
		finally
		{
			this.WatchEnded = true;
		}
	}
}
