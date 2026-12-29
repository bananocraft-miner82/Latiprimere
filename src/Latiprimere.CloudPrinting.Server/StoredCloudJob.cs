namespace Latiprimere.CloudPrinting.Server;

/// <summary>
/// A print job, as an <see cref="ICloudPrintStore"/> keeps it.
/// </summary>
public sealed record StoredCloudJob
{
	/// <summary>
	/// Gets the office the job is for.
	/// </summary>
	public required string OfficeId { get; init; }

	/// <summary>
	/// Gets the printer the job is for.
	/// </summary>
	public required string PrinterName { get; init; }

	/// <summary>
	/// Gets the key the job's document is stored under. No two jobs have the same one.
	/// </summary>
	public required string Key { get; init; }

	/// <summary>
	/// Gets the job's number, its own within the printer, which the store gives it.
	/// </summary>
	public int JobId { get; init; }

	/// <summary>
	/// Gets the printer's number when the job was last stored, which the store gives it.
	/// </summary>
	public int Version { get; init; }

	/// <summary>
	/// Gets a value indicating whether the job has finished, however it ended.
	/// </summary>
	public required bool IsFinished { get; init; }

	/// <summary>
	/// Gets when the job last changed.
	/// </summary>
	public required DateTimeOffset ChangedAt { get; init; }

	/// <summary>
	/// Gets the job's settings and state, encrypted.
	/// </summary>
	public required ReadOnlyMemory<byte> Data { get; init; }
}
