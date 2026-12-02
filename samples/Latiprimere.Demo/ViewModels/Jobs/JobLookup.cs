namespace Latiprimere.Demo.ViewModels.Jobs;

/// <summary>
/// Whether a job on the Jobs page is in hand, to follow, cancel and read.
/// </summary>
internal enum JobLookup
{
	/// <summary>The job is in hand, from the print systems in use.</summary>
	Connected,

	/// <summary>Being looked up again, after the print systems were rebuilt or the demo started.</summary>
	Reconnecting,

	/// <summary>The print system no longer knows the job: it has most likely finished.</summary>
	NoLongerKnown,

	/// <summary>The job couldn't be looked up, as when its printer has gone or its print system failed.</summary>
	Unreachable,
}
