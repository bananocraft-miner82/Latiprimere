namespace Latiprimere.CloudPrinting.Server.Queue;

/// <summary>
/// Enumerates the states of a job, with IPP's own values, but for one that IPP has no value for.
/// </summary>
internal enum CloudJobState
{
	/// <summary>
	/// The office had the job, and whether it printed isn't known. It isn't printed again.
	/// </summary>
	Unknown = 0,

	/// <summary>
	/// The job waits for its office to collect it.
	/// </summary>
	Pending = 3,

	/// <summary>
	/// The office has the job.
	/// </summary>
	Processing = 5,

	/// <summary>
	/// The office has the job, and it has stopped, or is being cancelled.
	/// </summary>
	Stopped = 6,

	/// <summary>
	/// The job was cancelled.
	/// </summary>
	Canceled = 7,

	/// <summary>
	/// The job failed, or was never collected.
	/// </summary>
	Aborted = 8,

	/// <summary>
	/// The job printed.
	/// </summary>
	Completed = 9
}
