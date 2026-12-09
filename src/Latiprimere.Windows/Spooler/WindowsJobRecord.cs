using Latiprimere.Windows.Interop;

namespace Latiprimere.Windows.Spooler;

/// <summary>
/// A print job as reported by the Windows spooler, copied out of the native buffer.
/// </summary>
internal sealed record WindowsJobRecord
{
	/// <summary>Gets the job ID.</summary>
	public required int JobId { get; init; }

	/// <summary>Gets the job's status flags.</summary>
	public JobStatusFlags Status { get; init; }

	/// <summary>Gets a status description from the port monitor or driver, if any.</summary>
	public string? StatusText { get; init; }

	/// <summary>Gets the number of pages in the job, or zero if unknown.</summary>
	public int TotalPages { get; init; }

	/// <summary>Gets the number of pages printed so far.</summary>
	public int PagesPrinted { get; init; }

	/// <summary>Gets the document name the job was submitted with, if any.</summary>
	public string? DocumentName { get; init; }

	/// <summary>Gets the user who submitted the job, if the spooler says.</summary>
	public string? UserName { get; init; }

	/// <summary>Gets the job's position in the queue, from 1, or zero if unknown.</summary>
	public int Position { get; init; }

	/// <summary>Gets <c>Priority</c>: 1 to 99, or 0 if not given.</summary>
	public int Priority { get; init; }

	/// <summary>Gets when the job was submitted, if the spooler gives a valid time.</summary>
	public DateTimeOffset? Submitted { get; init; }
}
