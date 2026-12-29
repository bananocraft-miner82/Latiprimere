namespace Latiprimere.CloudPrinting.Proxy;

/// <summary>
/// A printer an office shares, and how it stands with the cloud end.
/// </summary>
public sealed record SharedPrinter
{
	/// <summary>
	/// Gets the printer's name in the cloud.
	/// </summary>
	public required string Name { get; init; }

	/// <summary>
	/// Gets the printer's ID in the office.
	/// </summary>
	public required string PrinterId { get; init; }

	/// <summary>
	/// Gets how it stands with the cloud end.
	/// </summary>
	public required SharedPrinterState State { get; init; }

	/// <summary>
	/// Gets why it isn't connected, for the person who looks after the office; or <see langword="null"/>.
	/// </summary>
	public string? Message { get; init; }

	/// <summary>
	/// Gets how many jobs have been collected and haven't finished.
	/// </summary>
	public int UnfinishedJobs { get; init; }
}
