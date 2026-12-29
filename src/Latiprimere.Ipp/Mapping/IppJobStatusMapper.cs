using Latiprimere.Ipp.Resources;
using SharpIpp.Protocol.Models;

namespace Latiprimere.Ipp.Mapping;

/// <summary>
/// Maps IPP job attributes to <see cref="PrintJobStatus"/>.
/// </summary>
internal static class IppJobStatusMapper
{
	/// <summary>
	/// Creates a job status from the attributes returned by Get-Job-Attributes.
	/// </summary>
	/// <param name="attributes">The job's IPP attributes, or <see langword="null"/> if none were returned.</param>
	/// <param name="jobId">The Latiprimere job identifier.</param>
	/// <param name="timestamp">The time the status was read.</param>
	/// <returns>The job status.</returns>
	/// <remarks>
	/// The printer's own <c>job-state-message</c> is kept when it gives one. Otherwise the message says what the most
	/// telling of its <c>job-state-reasons</c> means, as CUPS, which cancels a job its printer refuses, gives no
	/// message for it. A job with no state, but with a time at which it finished, ended without the printer knowing how,
	/// which IPP has no state for (ADR 0095).
	/// </remarks>
	internal static PrintJobStatus ToPrintJobStatus(JobDescriptionAttributes? attributes, string jobId, DateTimeOffset timestamp)
	{
		IReadOnlyList<string> reasons = IppJobStateReasons.Read(attributes);
		string? message = IppValueReader.ReadString(attributes?.JobStateMessage);
		int? impressions = IppValueReader.ReadValue(attributes?.JobImpressionsCompleted);
		(int? color, int? monochrome) = IppJobStatusMapper.SplitImpressions(IppValueReader.ReadReference(attributes?.JobImpressionsCompletedCol), impressions);

		PrintJobState state = IppJobStatusMapper.ToPrintJobState(IppValueReader.ReadValue(attributes?.JobState));

		return new PrintJobStatus
		{
			JobId                          = jobId,
			State                          = state,
			IsEndUnknown                   = state == PrintJobState.Unknown && IppValueReader.ReadValue(attributes?.TimeAtCompleted) > 0,
			StateMessage                   = string.IsNullOrWhiteSpace(message) ? IppJobStateReasons.Explain(reasons) : message,
			StateReasons                   = reasons,
			PagesCompleted                 = impressions,
			ImpressionsCompleted           = impressions,
			SheetsCompleted                = IppValueReader.ReadValue(attributes?.JobMediaSheetsCompleted),
			ColorImpressionsCompleted      = color,
			MonochromeImpressionsCompleted = monochrome,
			Timestamp                      = timestamp
		};
	}

	/// <summary>
	/// Splits a job's sides into colour and black from <c>job-impressions-completed-col</c>, checked against its total.
	/// </summary>
	/// <param name="split">The printer's split, or <see langword="null"/> if it gives none.</param>
	/// <param name="impressions">The sides printed, <c>job-impressions-completed</c>, if given.</param>
	/// <returns>The sides in colour, full and highlight together, and in black; both <see langword="null"/> where the
	/// split isn't given or can't be read for certain.</returns>
	/// <remarks>
	/// The members' registration doesn't say whether a <c>-two-sided</c> count is part of its one-sided count or apart
	/// from it (OL-1), so the reading whose sum, blank sides included, is the total is used; with neither, the split
	/// isn't guessed. Without two-sided counts there is one reading, kept where it sums to the total or there is none to
	/// check it against. A negative count, which no printer could have printed, gives no split.
	/// </remarks>
	internal static (int? Color, int? Monochrome) SplitImpressions(JobCounter? split, int? impressions)
	{
		if (split is not { } counter)
		{
			return (null, null);
		}

		int? fullColor = IppValueReader.ReadValue(counter.FullColor);
		int? highlightColor = IppValueReader.ReadValue(counter.HighlightColor);
		int? black = IppValueReader.ReadValue(counter.Monochrome);
		int? blank = IppValueReader.ReadValue(counter.Blank);
		int? fullColorTwoSided = IppValueReader.ReadValue(counter.FullColorTwoSided);
		int? highlightColorTwoSided = IppValueReader.ReadValue(counter.HighlightColorTwoSided);
		int? blackTwoSided = IppValueReader.ReadValue(counter.MonochromeTwoSided);
		int? blankTwoSided = IppValueReader.ReadValue(counter.BlankTwoSided);

		if (fullColor is null && highlightColor is null && black is null
			&& fullColorTwoSided is null && highlightColorTwoSided is null && blackTwoSided is null)
		{
			return (null, null);
		}

		if (new[] { fullColor, highlightColor, black, blank, fullColorTwoSided, highlightColorTwoSided, blackTwoSided, blankTwoSided }.Any(count => count < 0))
		{
			return (null, null);
		}

		long colorOneSided = (long)(fullColor ?? 0) + (highlightColor ?? 0);
		long blackOneSided = black ?? 0;
		long colorTwoSided = (long)(fullColorTwoSided ?? 0) + (highlightColorTwoSided ?? 0);
		long blackOnTwoSides = blackTwoSided ?? 0;
		long oneSided = colorOneSided + blackOneSided + (blank ?? 0);
		long twoSided = colorTwoSided + blackOnTwoSides + (blankTwoSided ?? 0);

		// One reading, kept unchecked only when there is no total; otherwise whichever sums to it
		(long Color, long Black)? counted = twoSided == 0 && impressions is null ? (colorOneSided, blackOneSided)
			: impressions == oneSided ? (colorOneSided, blackOneSided)
			: impressions == oneSided + twoSided ? (colorOneSided + colorTwoSided, blackOneSided + blackOnTwoSides)
			: null;

		return counted is { } sides && sides.Color <= int.MaxValue && sides.Black <= int.MaxValue
			? ((int)sides.Color, (int)sides.Black)
			: (null, null);
	}

	/// <summary>
	/// Gives a forgotten job's status the counts last read for it, so what it used isn't lost, when that read was once
	/// the job had finished (ADR 0084). Counts read before then were part of the job's, and would undercount it.
	/// </summary>
	/// <param name="status">The status, with no counts.</param>
	/// <param name="counted">The status last read, if any.</param>
	/// <returns>The status, with the counts if they were final, or without any.</returns>
	internal static PrintJobStatus WithCounts(PrintJobStatus status, PrintJobStatus? counted)
	{
		return counted is not { IsTerminal: true }
			? status
			: status with
			{
				PagesCompleted                 = counted.PagesCompleted,
				ImpressionsCompleted           = counted.ImpressionsCompleted,
				SheetsCompleted                = counted.SheetsCompleted,
				ColorImpressionsCompleted      = counted.ColorImpressionsCompleted,
				MonochromeImpressionsCompleted = counted.MonochromeImpressionsCompleted
			};
	}

	/// <summary>
	/// Creates the status of a job the printer no longer lists.
	/// </summary>
	/// <param name="jobId">The Latiprimere job identifier.</param>
	/// <param name="isCancelRequested">Whether Latiprimere cancelled the job.</param>
	/// <param name="timestamp">The time the status was read.</param>
	/// <returns>The job status.</returns>
	/// <remarks>
	/// Printers with little or no job history forget a job soon after it finishes, and then answer not-found for
	/// it. As with the Windows spooler, such a job is reported as cancelled if Latiprimere cancelled it, and
	/// otherwise as completed.
	/// </remarks>
	internal static PrintJobStatus ToNoLongerListedStatus(string jobId, bool isCancelRequested, DateTimeOffset timestamp)
	{
		return new PrintJobStatus
		{
			JobId        = jobId,
			State        = isCancelRequested ? PrintJobState.Canceled : PrintJobState.Completed,
			StateMessage = isCancelRequested ? null : DisplayStrings.JobNoLongerListed,
			Timestamp    = timestamp
		};
	}

	/// <summary>
	/// Creates the status of a job whose printer or queue no longer exists either.
	/// </summary>
	/// <param name="jobId">The Latiprimere job identifier.</param>
	/// <param name="isCancelRequested">Whether Latiprimere cancelled the job.</param>
	/// <param name="timestamp">The time the status was read.</param>
	/// <returns>The job status: cancelled if Latiprimere cancelled it, otherwise aborted.</returns>
	/// <remarks>
	/// Deleting a CUPS queue cancels its jobs, so reporting the job completed would be wrong. Aborted is final, so
	/// following the job ends; its message says that how the job ended isn't known.
	/// </remarks>
	internal static PrintJobStatus ToPrinterGoneStatus(string jobId, bool isCancelRequested, DateTimeOffset timestamp)
	{
		return new PrintJobStatus
		{
			JobId        = jobId,
			State        = isCancelRequested ? PrintJobState.Canceled : PrintJobState.Aborted,
			StateMessage = isCancelRequested ? null : DisplayStrings.JobPrinterGone,
			Timestamp    = timestamp
		};
	}

	/// <summary>
	/// Creates the status of a job that is no longer kept, and may have printed or not.
	/// </summary>
	/// <param name="jobId">The Latiprimere job identifier.</param>
	/// <param name="timestamp">The time the status was read.</param>
	/// <returns>The job status, unknown.</returns>
	internal static PrintJobStatus ToEndNotKnownStatus(string jobId, DateTimeOffset timestamp)
	{
		return new PrintJobStatus
		{
			JobId        = jobId,
			State        = PrintJobState.Unknown,
			IsEndUnknown = true,
			StateMessage = DisplayStrings.JobEndNotKnown,
			Timestamp    = timestamp
		};
	}

	/// <summary>
	/// Maps an IPP <c>job-state</c> value.
	/// </summary>
	/// <param name="state">The IPP job state, or <see langword="null"/> if not reported.</param>
	/// <returns>The Latiprimere job state.</returns>
	internal static PrintJobState ToPrintJobState(JobState? state)
	{
		return state switch
		{
			JobState.Pending           => PrintJobState.Pending,
			JobState.PendingHeld       => PrintJobState.Held,
			JobState.Processing        => PrintJobState.Processing,
			JobState.ProcessingStopped => PrintJobState.Stopped,
			JobState.Canceled          => PrintJobState.Canceled,
			JobState.Aborted           => PrintJobState.Aborted,
			JobState.Completed         => PrintJobState.Completed,
			_                          => PrintJobState.Unknown,
		};
	}
}
