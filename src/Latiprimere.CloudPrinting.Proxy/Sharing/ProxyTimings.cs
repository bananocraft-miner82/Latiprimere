namespace Latiprimere.CloudPrinting.Proxy.Sharing;

/// <summary>
/// How often things are looked at and tried again.
/// </summary>
internal sealed record ProxyTimings
{
	/// <summary>
	/// Gets how long to wait before connecting again after the first failure, doubling from there.
	/// </summary>
	internal TimeSpan ReconnectAfter { get; init; } = TimeSpan.FromSeconds(2);

	/// <summary>
	/// Gets the longest to wait before connecting again.
	/// </summary>
	internal TimeSpan ReconnectAtMost { get; init; } = TimeSpan.FromMinutes(2);

	/// <summary>
	/// Gets how long the cloud end may keep a request for events waiting: more than it does by itself, 30 seconds.
	/// </summary>
	internal TimeSpan WaitForEvents { get; init; } = TimeSpan.FromMinutes(2);

	/// <summary>
	/// Gets how long the cloud end has to answer when the proxy stops.
	/// </summary>
	internal TimeSpan Leave { get; init; } = TimeSpan.FromSeconds(3);

	/// <summary>
	/// Gets how often jobs are asked for even though the cloud end has said nothing of any.
	/// </summary>
	internal TimeSpan CollectAnyway { get; init; } = TimeSpan.FromMinutes(5);

	/// <summary>
	/// Gets how long a job that can't be collected is left alone, while others are, before it is tried again.
	/// </summary>
	internal TimeSpan SetAsideFor { get; init; } = TimeSpan.FromMinutes(10);

	/// <summary>
	/// Gets how often a printer in the office is asked how it is.
	/// </summary>
	internal TimeSpan PrinterInterval { get; init; } = TimeSpan.FromSeconds(30);

	/// <summary>
	/// Gets how often a printer in the office is asked what it can do.
	/// </summary>
	internal TimeSpan DescribeInterval { get; init; } = TimeSpan.FromHours(1);

	/// <summary>
	/// Gets how often a printer in the office is asked about a job it has.
	/// </summary>
	internal TimeSpan JobInterval { get; init; } = TimeSpan.FromSeconds(5);

	/// <summary>
	/// Gets how long a printer in the office may say nothing of a job, before how it ended counts as unknown.
	/// </summary>
	internal TimeSpan JobSilence { get; init; } = TimeSpan.FromHours(1);

	/// <summary>
	/// Gets how long to wait before trying again when the folder can't be written, as when the disk is full.
	/// </summary>
	internal TimeSpan DiskRetry { get; init; } = TimeSpan.FromSeconds(30);
}
