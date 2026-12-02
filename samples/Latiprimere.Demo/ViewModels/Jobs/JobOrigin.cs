namespace Latiprimere.Demo.ViewModels.Jobs;

/// <summary>
/// Where a job on the Jobs page came from.
/// </summary>
internal enum JobOrigin
{
	/// <summary>Printed in this session, from the Print tab.</summary>
	ThisSession,

	/// <summary>Found by its ID with "Find a job".</summary>
	LookedUp,

	/// <summary>Remembered from an earlier run, and looked up again at start-up.</summary>
	EarlierRun,
}
