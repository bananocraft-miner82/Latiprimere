using System.Globalization;
using Latiprimere.CloudPrinting.Server.Queue;
using Latiprimere.Ipp.Raw;
using SharpIpp.Protocol.Models;

namespace Latiprimere.CloudPrinting.Server.Operations;

/// <summary>
/// Describes a job in IPP's attributes.
/// </summary>
internal static class JobDescription
{
	/// <summary>
	/// Describes a job.
	/// </summary>
	/// <param name="job">The job.</param>
	/// <param name="printerUri">Its printer's address, as whoever asks reaches it.</param>
	/// <param name="isForOffice">Whether an office asks. It is told that a job being cancelled is cancelled, so it stops;
	/// the application, that it is being cancelled, until the office has stopped.</param>
	/// <param name="now">The time.</param>
	/// <returns>The attributes, without the job's settings.</returns>
	internal static IppAttributeSet Describe(CloudJob job, string printerUri, bool isForOffice, DateTimeOffset now)
	{
		IppAttributeSet set = new IppAttributeSet()
			.Add(Tag.Integer, "job-id", job.Id)
			.Add(Tag.Uri, "job-uri", string.Create(CultureInfo.InvariantCulture, $"{printerUri}/{job.Id}"))
			.Add(Tag.Uri, "job-printer-uri", printerUri);

		JobDescription.AddState(set, job, isForOffice);

		if (job.Message is not null)
		{
			set.Add(Tag.TextWithoutLanguage, "job-state-message", job.Message);
		}

		if (job.Name is not null)
		{
			set.Add(Tag.NameWithoutLanguage, "job-name", job.Name);
		}

		set.Add(Tag.NameWithoutLanguage, "job-originating-user-name", job.UserName)
			.Add(Tag.Integer, "number-of-documents", 1)
			.Add(Tag.Integer, "job-k-octets", (int)Math.Min(int.MaxValue, (job.DocumentBytes + 1023) / 1024))
			.Add(Tag.Integer, "job-printer-up-time", IppTime.ToSeconds(now))
			.Add("date-time-at-creation", job.CreatedAt)
			.Add("date-time-at-processing", job.ProcessingAt)
			.Add("date-time-at-completed", job.FinishedAt)
			.Add(Tag.Integer, "time-at-creation", IppTime.ToSeconds(job.CreatedAt));

		JobDescription.AddSeconds(set, "time-at-processing", job.ProcessingAt);
		JobDescription.AddSeconds(set, "time-at-completed", job.FinishedAt);

		if (job.DeviceId is not null)
		{
			set.Add(Tag.Uri, "output-device-uuid-assigned", job.DeviceId);
		}

		if (job.Impressions is int impressions)
		{
			set.Add(Tag.Integer, "job-impressions-completed", impressions);
		}

		if (job.Sheets is int sheets)
		{
			set.Add(Tag.Integer, "job-media-sheets-completed", sheets);
		}

		return set;
	}

	/// <summary>
	/// Adds a job's state and the reasons for it.
	/// </summary>
	/// <param name="set">Where to add them.</param>
	/// <param name="job">The job.</param>
	/// <param name="isForOffice">Whether an office asks.</param>
	/// <returns>The set.</returns>
	internal static IppAttributeSet AddState(IppAttributeSet set, CloudJob job, bool isForOffice)
	{
		CloudJobState state = isForOffice && job.IsCancelRequested && !job.IsFinished ? CloudJobState.Canceled : job.State;

		// IPP has no state for this, but every attribute can be unknown (RFC 8011, 5.1)
		if (state == CloudJobState.Unknown)
		{
			set.AddUnknown("job-state");
		}
		else
		{
			set.Add(Tag.Enum, "job-state", (int)state);
		}

		IReadOnlyList<string> reasons = job.IsFetchable ? ["job-fetchable"] : job.Reasons.Count > 0 ? job.Reasons : ["none"];

		foreach (string reason in reasons)
		{
			set.Add(Tag.Keyword, "job-state-reasons", reason);
		}

		return set;
	}

	/// <summary>
	/// Adds a time in seconds, which has no value for as long as it hasn't come (RFC 8011, 5.3.14).
	/// </summary>
	/// <param name="set">The attributes to add it to.</param>
	/// <param name="name">Its name.</param>
	/// <param name="time">The time, or <see langword="null"/>.</param>
	private static void AddSeconds(IppAttributeSet set, string name, DateTimeOffset? time)
	{
		if (time is { } value)
		{
			set.Add(Tag.Integer, name, IppTime.ToSeconds(value));
		}
		else
		{
			set.AddNoValue(name);
		}
	}
}
