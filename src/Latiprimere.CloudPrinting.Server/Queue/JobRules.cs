using System.Globalization;
using Latiprimere.CloudPrinting.Server.Resources;
using Latiprimere.Ipp.Raw;

namespace Latiprimere.CloudPrinting.Server.Queue;

/// <summary>
/// How a job moves from one state to the next. Each rule gives the job as it becomes, or <see langword="null"/> if the
/// move isn't possible.
/// </summary>
/// <remarks>
/// A job is offered to an office again only while nothing of its document has left the server. After that, one that is
/// lost track of ends as unknown, so it is never printed twice (ADR 0094, D5).
/// </remarks>
internal static class JobRules
{
	private const string CanceledByUser = "job-canceled-by-user";
	private const string AbortedBySystem = "aborted-by-system";
	private const string StoppingSoon = "processing-to-stop-point";
	private const int MaxReasons = 20;       // The most reasons kept of those an office gives
	private const int MaxMessageBytes = 1023; // IPP's limit for text

	/// <summary>
	/// Gives the job to a device in its office.
	/// </summary>
	/// <param name="job">The job.</param>
	/// <param name="deviceId">The device.</param>
	/// <param name="now">The time.</param>
	/// <returns>The job, or <see langword="null"/> if it isn't waiting to be taken.</returns>
	internal static CloudJob? Take(CloudJob job, string deviceId, DateTimeOffset now)
	{
		return job.IsFetchable
			? job with { State = CloudJobState.Processing, DeviceId = deviceId, ProcessingAt = now, Reasons = [], Message = null }
			: null;
	}

	/// <summary>
	/// Cancels the job for the application. The office is asked to stop one whose document it has begun to collect.
	/// </summary>
	/// <param name="job">The job.</param>
	/// <param name="now">The time.</param>
	/// <returns>The job, or <see langword="null"/> if it has finished or is being cancelled already.</returns>
	internal static CloudJob? Cancel(CloudJob job, DateTimeOffset now)
	{
		if (job.IsFinished || job.IsCancelRequested)
		{
			return null;
		}

		return job.IsDocumentFetched
			? job with { State = CloudJobState.Stopped, IsCancelRequested = true, Reasons = [JobRules.CanceledByUser, JobRules.StoppingSoon], Message = null }
			: job.Finish(CloudJobState.Canceled, [JobRules.CanceledByUser], null, now);
	}

	/// <summary>
	/// Records what the office says of a job it has.
	/// </summary>
	/// <param name="job">The job.</param>
	/// <param name="report">What it says.</param>
	/// <param name="now">The time.</param>
	/// <returns>The job. One that has finished stays as it is, but for one that ended as unknown and is known now.</returns>
	internal static CloudJob Report(CloudJob job, OfficeJobReport report, DateTimeOffset now)
	{
		bool isFinal = report.State is CloudJobState.Canceled or CloudJobState.Aborted or CloudJobState.Completed;

		if (job.IsFinished && !(job.State == CloudJobState.Unknown && isFinal))
		{
			return job;
		}

		string[] reasons = report.Reasons
			.Where(reason => IppText.IsKeyword(reason) && reason != "none")
			.Take(JobRules.MaxReasons)
			.ToArray();

		// The application shows and logs it, so it mustn't hold line breaks or a terminal's commands
		string? message = IppText.Clean(report.Message, JobRules.MaxMessageBytes);

		CloudJob counted = job with
		{
			Impressions = report.Impressions ?? job.Impressions,
			Sheets      = report.Sheets ?? job.Sheets
		};

		return report.State switch
		{
			null => counted,
			CloudJobState.Completed => counted.Finish(CloudJobState.Completed, reasons.Length > 0 ? reasons : ["job-completed-successfully"], message, now),
			CloudJobState.Canceled => counted.Finish
			(
				CloudJobState.Canceled,
				job.IsCancelRequested ? [JobRules.CanceledByUser] : reasons.Length > 0 ? reasons : ["job-canceled-at-device"],
				message,
				now
			),
			CloudJobState.Aborted => counted.Finish(CloudJobState.Aborted, reasons.Length > 0 ? reasons : [JobRules.AbortedBySystem], message, now),
			CloudJobState.Unknown => counted.Finish(CloudJobState.Unknown, reasons, message ?? ExceptionMessages.JobEndUnknown, now),

			// Still being cancelled, until the office says that it has stopped, or that it was too late
			_ when job.IsCancelRequested => counted,
			CloudJobState.Stopped => JobRules.Move(counted, CloudJobState.Stopped, report.IsStateOnly, reasons, message),
			_ => JobRules.Move(counted, CloudJobState.Processing, report.IsStateOnly, reasons, message)
		};
	}

	/// <summary>
	/// Moves a job that goes on to a state, with why it is in it.
	/// </summary>
	/// <param name="job">The job.</param>
	/// <param name="state">The state.</param>
	/// <param name="isStateOnly">Whether the office gave no more than that. What it said before of the same state then
	/// still holds, such as that the printer is out of paper.</param>
	/// <param name="reasons">IPP's keywords for why.</param>
	/// <param name="message">More on that, in words.</param>
	/// <returns>The job.</returns>
	private static CloudJob Move(CloudJob job, CloudJobState state, bool isStateOnly, IReadOnlyList<string> reasons, string? message)
	{
		return isStateOnly && job.State == state ? job : job with { State = state, Reasons = reasons, Message = message };
	}

	/// <summary>
	/// Ends a job the office can't print, as it said when it was offered the job or its document.
	/// </summary>
	/// <param name="job">The job.</param>
	/// <param name="reason">IPP's keyword for why.</param>
	/// <param name="message">What the office said.</param>
	/// <param name="now">The time.</param>
	/// <returns>The job, or <see langword="null"/> if it has finished.</returns>
	internal static CloudJob? Refuse(CloudJob job, string reason, string? message, DateTimeOffset now)
	{
		return job.IsFinished
			? null
			: JobRules.Report(job, new OfficeJobReport { State = CloudJobState.Aborted, Reasons = [reason], Message = message }, now);
	}

	/// <summary>
	/// Deals with a job whose device no longer knows of it, or is no longer there: it is offered again if nothing of
	/// its document has left the server. One that was being cancelled is taken to be.
	/// </summary>
	/// <param name="job">The job.</param>
	/// <param name="now">The time.</param>
	/// <returns>The job, or <see langword="null"/> if it has finished or no device had it.</returns>
	internal static CloudJob? Lose(CloudJob job, DateTimeOffset now)
	{
		if (job.IsFinished || job.DeviceId is null)
		{
			return null;
		}

		if (job.IsCancelRequested)
		{
			return job.Finish(CloudJobState.Canceled, [JobRules.CanceledByUser], null, now);
		}

		return job.IsDocumentFetched
			? job.Finish(CloudJobState.Unknown, [], ExceptionMessages.JobEndUnknown, now)
			: job with { State = CloudJobState.Pending, DeviceId = null, ProcessingAt = null, Reasons = [], Message = null };
	}

	/// <summary>
	/// Gives up on a job that has waited too long.
	/// </summary>
	/// <param name="job">The job.</param>
	/// <param name="waited">How long it has.</param>
	/// <param name="now">The time.</param>
	/// <returns>The job, or <see langword="null"/> if it has finished.</returns>
	internal static CloudJob? Expire(CloudJob job, TimeSpan waited, DateTimeOffset now)
	{
		if (job.IsFinished)
		{
			return null;
		}

		return job.IsDocumentFetched
			? job.Finish(CloudJobState.Unknown, [], ExceptionMessages.JobEndUnknown, now)
			: job.Finish(CloudJobState.Aborted, [JobRules.AbortedBySystem], ExceptionMessages.FormatJobNotCollected(waited.ToString("g", CultureInfo.CurrentCulture)), now);
	}
}
