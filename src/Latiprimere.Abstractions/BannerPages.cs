namespace Latiprimere;

/// <summary>
/// Banner pages printed with a job, sheets that name it and who sent it, as IPP's <c>job-sheets</c> has them.
/// </summary>
public enum BannerPages
{
	/// <summary>Use the printer's default.</summary>
	PrinterDefault = 0,

	/// <summary>No banner page.</summary>
	None = 1,

	/// <summary>A banner page before the job.</summary>
	Start = 2,

	/// <summary>A banner page after the job.</summary>
	End = 3,

	/// <summary>A banner page before the job and another after it.</summary>
	Both = 4,
}
