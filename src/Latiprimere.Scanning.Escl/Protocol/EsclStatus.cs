using System.Xml.Linq;

namespace Latiprimere.Scanning.Escl.Protocol;

/// <summary>
/// What a scanner is doing, from its <c>ScannerStatus</c>.
/// </summary>
internal sealed record EsclStatus
{
	/// <summary>The name of the answer's root.</summary>
	internal const string RootName = "ScannerStatus";

	/// <summary>Gets the scanner's state.</summary>
	public required ScannerState State { get; init; }

	/// <summary>Gets its feeder's state.</summary>
	public required ScanFeederState FeederState { get; init; }

	/// <summary>Gets the scans it lists, with the state of each: those going on, and some that have ended.</summary>
	public required IReadOnlyList<(string Id, string? Uuid, EsclJobState State)> Jobs { get; init; }

	/// <summary>
	/// Reads a scanner's answer.
	/// </summary>
	/// <param name="root">Its root.</param>
	/// <returns>What it says.</returns>
	internal static EsclStatus Read(XElement root)
	{
		return new EsclStatus
		{
			State       = EsclNames.ToScannerState(EsclXml.GetText(root, "State")),
			FeederState = EsclNames.ToFeederState(EsclXml.GetText(root, "AdfState")),
			Jobs        = EsclXml.FindAll(root, "JobInfo").Select(EsclStatus.ReadJob).ToList()
		};
	}

	/// <summary>
	/// Finds a scan's state.
	/// </summary>
	/// <param name="jobId">Its identifier, from its address.</param>
	/// <returns>The state, or <see langword="null"/> if the scanner doesn't list it.</returns>
	internal EsclJobState? FindJob(string jobId)
	{
		string? uuid = DnsSdText.NormalizeUuid(jobId);

		foreach ((string Id, string? Uuid, EsclJobState State) job in this.Jobs)
		{
			if (string.Equals(job.Id, jobId, StringComparison.OrdinalIgnoreCase) || (job.Uuid is not null && job.Uuid == uuid))
			{
				return job.State;
			}
		}

		return null;
	}

	/// <summary>
	/// Tells whether a scan is going on.
	/// </summary>
	/// <returns>Whether one is.</returns>
	internal bool HasActiveJob()
	{
		return this.Jobs.Any(job => job.State == EsclJobState.Active);
	}

	/// <summary>
	/// Reads one scan.
	/// </summary>
	/// <param name="job">Its element.</param>
	/// <returns>The scan.</returns>
	private static (string Id, string? Uuid, EsclJobState State) ReadJob(XElement job)
	{
		EsclJobState state = EsclXml.GetText(job, "JobState") switch
		{
			"Completed" => EsclJobState.Completed,
			"Canceled"  => EsclJobState.Canceled,
			"Aborted"   => EsclJobState.Aborted,
			_           => EsclJobState.Active
		};

		return (EsclAddress.GetJobId(EsclXml.GetText(job, "JobUri") ?? string.Empty), DnsSdText.NormalizeUuid(EsclXml.GetText(job, "JobUuid")), state);
	}
}
