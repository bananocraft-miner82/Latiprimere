namespace Latiprimere.CloudPrinting.Server.Queue;

/// <summary>
/// What an office says of a job.
/// </summary>
internal sealed record OfficeJobReport
{
	/// <summary>Gets the job's state, or <see langword="null"/> if the office didn't say.</summary>
	internal CloudJobState? State { get; init; }

	/// <summary>Gets whether the office gave only the state, so that it has no reasons or message says nothing.</summary>
	internal bool IsStateOnly { get; init; }

	/// <summary>Gets IPP's keywords for why.</summary>
	internal IReadOnlyList<string> Reasons { get; init; } = [];

	/// <summary>Gets more on that, in words.</summary>
	internal string? Message { get; init; }

	/// <summary>Gets how many sides have printed.</summary>
	internal int? Impressions { get; init; }

	/// <summary>Gets how many sheets have printed.</summary>
	internal int? Sheets { get; init; }
}
