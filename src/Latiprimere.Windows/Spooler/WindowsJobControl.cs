namespace Latiprimere.Windows.Spooler;

/// <summary>
/// The commands <see cref="IWinSpool.ControlJob"/> sends, as the spooler's <c>JOB_CONTROL_*</c> values (ADR 0077).
/// </summary>
internal enum WindowsJobControl : uint
{
	/// <summary>JOB_CONTROL_PAUSE: holds the job, even one that is printing.</summary>
	Pause = 1,

	/// <summary>JOB_CONTROL_RESUME: releases a paused job.</summary>
	Resume = 2,

	/// <summary>JOB_CONTROL_RESTART: prints the job again from the start.</summary>
	Restart = 4,
}
