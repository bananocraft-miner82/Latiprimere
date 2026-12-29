using System.Diagnostics.CodeAnalysis;

namespace Latiprimere.CloudPrinting.Server.Storage;

/// <summary>
/// One printer in the file store: its folder, and what the files in it hold.
/// </summary>
[SuppressMessage
(
	"Design",
	"CA1001:Types that own disposable fields should be disposable",
	Justification = "The semaphore's wait handle is never asked for, so it holds nothing to release."
)]
internal sealed class PrinterFolder
{
	private readonly Lock changeLock = new Lock();                        // Guards the two fields below
	private int lastNumber;                                               // The latest number given
	private TaskCompletionSource changed = PrinterFolder.CreateSignal();  // Completed, and replaced, at each new number

	/// <summary>
	/// Initialises a new instance of the <see cref="PrinterFolder"/> class.
	/// </summary>
	/// <param name="path">The folder, which may not exist yet.</param>
	internal PrinterFolder(string path)
	{
		this.Path = path;
	}

	/// <summary>
	/// Gets the folder.
	/// </summary>
	internal string Path { get; }

	/// <summary>
	/// Gets what lets one change at a time write to the folder.
	/// </summary>
	internal SemaphoreSlim Gate { get; } = new SemaphoreSlim(1, 1);

	/// <summary>
	/// Gets the jobs, by number. It is replaced whole, by whoever holds the gate, so it can be read without it.
	/// </summary>
	internal IReadOnlyDictionary<int, StoredCloudJob> Jobs { get; private set; } = new Dictionary<int, StoredCloudJob>();

	/// <summary>
	/// Gets or sets the printer, or <see langword="null"/> if it isn't stored.
	/// </summary>
	internal StoredCloudPrinter? Printer { get; set; }

	/// <summary>
	/// Gets the latest number given.
	/// </summary>
	internal int LastNumber
	{
		get
		{
			lock (this.changeLock)
			{
				return this.lastNumber;
			}
		}
	}

	/// <summary>
	/// Adds or replaces a job. The caller holds the gate.
	/// </summary>
	/// <param name="job">The job.</param>
	internal void SetJob(StoredCloudJob job)
	{
		this.Jobs = new Dictionary<int, StoredCloudJob>(this.Jobs) { [job.JobId] = job };
	}

	/// <summary>
	/// Removes jobs. The caller holds the gate.
	/// </summary>
	/// <param name="isRemoved">Whether to remove one.</param>
	internal void RemoveJobs(Func<StoredCloudJob, bool> isRemoved)
	{
		this.Jobs = this.Jobs.Where(job => !isRemoved(job.Value)).ToDictionary();
	}

	/// <summary>
	/// Records a number as given, and wakes whoever waits for one.
	/// </summary>
	/// <param name="number">The number.</param>
	internal void Announce(int number)
	{
		TaskCompletionSource signal;

		lock (this.changeLock)
		{
			this.lastNumber = Math.Max(this.lastNumber, number);
			signal = this.changed;
			this.changed = PrinterFolder.CreateSignal();
		}

		signal.TrySetResult();
	}

	/// <summary>
	/// Waits for a number higher than one given.
	/// </summary>
	/// <param name="after">The number.</param>
	/// <param name="cancellationToken">A token to stop waiting.</param>
	/// <returns>The latest number.</returns>
	internal async Task<int> WaitAsync(int after, CancellationToken cancellationToken)
	{
		while (true)
		{
			Task signal;

			lock (this.changeLock)
			{
				if (this.lastNumber > after)
				{
					return this.lastNumber;
				}

				signal = this.changed.Task;
			}

			await signal.WaitAsync(cancellationToken).ConfigureAwait(false);
		}
	}

	/// <summary>
	/// Creates a signal whose waiters don't run on the thread that sets it.
	/// </summary>
	/// <returns>The signal.</returns>
	private static TaskCompletionSource CreateSignal()
	{
		return new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
	}
}
