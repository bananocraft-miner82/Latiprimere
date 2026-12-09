using System.Globalization;
using Latiprimere.Windows.Spooler;

namespace Latiprimere.Windows.Mapping;

/// <summary>
/// Maps the jobs the spooler lists to <see cref="PrintJobInfo"/> (ADR 0070).
/// </summary>
internal static class WindowsJobListingMapper
{
	/// <summary>
	/// Creates a job's description from the spooler's record of it.
	/// </summary>
	/// <param name="job">The spooler's record.</param>
	/// <param name="printerId">The Latiprimere identifier of the queue listed.</param>
	/// <param name="timestamp">The time the jobs were listed.</param>
	/// <returns>The description.</returns>
	internal static PrintJobInfo ToPrintJobInfo(WindowsJobRecord job, string printerId, DateTimeOffset timestamp)
	{
		string jobId = job.JobId.ToString(CultureInfo.InvariantCulture);

		return new PrintJobInfo
		{
			JobId       = jobId,
			PrinterId   = printerId,
			Name        = string.IsNullOrWhiteSpace(job.DocumentName) ? null : job.DocumentName,
			UserName    = string.IsNullOrWhiteSpace(job.UserName) ? null : job.UserName,
			SubmittedAt = job.Submitted,
			Priority    = job.Priority > 0 ? job.Priority : null,
			Status      = WindowsJobStatusMapper.ToPrintJobStatus(job, jobId, isCancelRequested: false, timestamp)
		};
	}
}
