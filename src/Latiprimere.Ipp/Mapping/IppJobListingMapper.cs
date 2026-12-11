using System.Globalization;
using SharpIpp.Protocol.Models;

namespace Latiprimere.Ipp.Mapping;

/// <summary>
/// Maps the jobs Get-Jobs gives to <see cref="PrintJobInfo"/> (ADR 0070).
/// </summary>
internal static class IppJobListingMapper
{
	/// <summary>
	/// Creates a job's description from its attributes.
	/// </summary>
	/// <param name="attributes">The job's IPP attributes.</param>
	/// <param name="printerId">The Latiprimere identifier of the printer listed.</param>
	/// <param name="jobIdPrefix">Put before the <c>job-id</c> in the job's identifier, as the printer's jobs have it,
	/// or empty.</param>
	/// <param name="timestamp">The time the jobs were listed.</param>
	/// <returns>The description, or <see langword="null"/> for a job without a <c>job-id</c>, which can't be looked up
	/// again.</returns>
	internal static PrintJobInfo? ToPrintJobInfo(JobDescriptionAttributes attributes, string printerId, string jobIdPrefix, DateTimeOffset timestamp)
	{
		if (IppValueReader.ReadValue(attributes.JobId) is not int jobNumber || jobNumber <= 0)
		{
			return null;
		}

		string jobId = jobIdPrefix + jobNumber.ToString(CultureInfo.InvariantCulture);

		return new PrintJobInfo
		{
			JobId       = jobId,
			PrinterId   = printerId,
			Name        = IppJobListingMapper.ReadText(attributes.JobName),
			UserName    = IppJobListingMapper.ReadText(attributes.JobOriginatingUserName),
			SubmittedAt = IppValueReader.ReadValue(attributes.DateTimeAtCreation),
			Priority    = IppJobListingMapper.ReadPriority(attributes),
			Status      = IppJobStatusMapper.ToPrintJobStatus(attributes, jobId, timestamp)
		};
	}

	/// <summary>
	/// Orders finished jobs newest first: by <c>date-time-at-completed</c>, then <c>time-at-completed</c>, then
	/// <c>job-id</c>, as printers don't agree on the order they give them in.
	/// </summary>
	/// <param name="jobs">The finished jobs, as the printer gave them.</param>
	/// <returns>The jobs, newest first.</returns>
	internal static IEnumerable<JobDescriptionAttributes> NewestFirst(IEnumerable<JobDescriptionAttributes> jobs)
	{
		return jobs
			.OrderByDescending(job => IppValueReader.ReadValue(job.DateTimeAtCompleted) ?? DateTimeOffset.MinValue)
			.ThenByDescending(job => IppValueReader.ReadValue(job.TimeAtCompleted) ?? int.MinValue)
			.ThenByDescending(job => IppValueReader.ReadValue(job.JobId) ?? int.MinValue);
	}

	/// <summary>
	/// Reads the job's priority: <c>job-priority-actual</c>, which the client fills from <c>job-priority</c> when the
	/// printer gives only that.
	/// </summary>
	/// <param name="attributes">The job's attributes.</param>
	/// <returns>The priority, or <see langword="null"/> when not given or out of IPP's range.</returns>
	private static int? ReadPriority(JobDescriptionAttributes attributes)
	{
		int[]? values = IppValueReader.ReadReference(attributes.JobPriorityActual);

		return values is [int priority, ..] && priority >= PrintOptions.MinimumPriority && priority <= PrintOptions.MaximumPriority
			? priority
			: null;
	}

	/// <summary>
	/// Reads a name the printer may have hidden or left empty.
	/// </summary>
	/// <param name="value">The attribute's value, if present.</param>
	/// <returns>The text, or <see langword="null"/> if absent or empty.</returns>
	private static string? ReadText(StringWithLanguage? value)
	{
		string? text = IppValueReader.ReadString(value);

		return string.IsNullOrWhiteSpace(text) ? null : text;
	}
}
