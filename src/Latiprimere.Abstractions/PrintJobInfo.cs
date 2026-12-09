namespace Latiprimere;

/// <summary>
/// Describes a job in a printer's queue, as <see cref="IPrinter.GetJobsAsync"/> lists it.
/// </summary>
/// <remarks>
/// To follow or cancel the job, pass <see cref="JobId"/> to <see cref="IPrinter.GetJobAsync"/>. A print system may
/// hide another user's job name and user name, as CUPS does by default; they are then <see langword="null"/>.
/// </remarks>
public sealed record PrintJobInfo
{
	/// <summary>
	/// Gets the identifier of the job, as <see cref="IPrintJob.Id"/> gives it. Unique only within its printer.
	/// </summary>
	public required string JobId { get; init; }

	/// <summary>
	/// Gets the identifier of the printer whose queue the job is in.
	/// </summary>
	public required string PrinterId { get; init; }

	/// <summary>
	/// Gets the job's name, as shown in print queues, or <see langword="null"/> if the print system doesn't give it.
	/// </summary>
	public string? Name { get; init; }

	/// <summary>
	/// Gets the name of the user who submitted the job, or <see langword="null"/> if the print system doesn't give it.
	/// </summary>
	/// <remarks>
	/// For a network printer, this is the name the computer that sent the job gave, which the printer doesn't check.
	/// </remarks>
	public string? UserName { get; init; }

	/// <summary>
	/// Gets when the job was submitted, or <see langword="null"/> if the print system doesn't give it.
	/// </summary>
	public DateTimeOffset? SubmittedAt { get; init; }

	/// <summary>
	/// Gets the job's priority, from 1, the lowest, to 100, the highest, or <see langword="null"/> if the print
	/// system doesn't give it.
	/// </summary>
	/// <remarks>
	/// IPP's <c>job-priority</c>, or the Windows spooler's priority, which runs from 1 to 99. See
	/// <see cref="PrintOptions.Priority"/>.
	/// </remarks>
	public int? Priority { get; init; }

	/// <summary>
	/// Gets the job's status when it was listed, as <see cref="IPrintJob.GetStatusAsync"/> would have read it.
	/// </summary>
	public required PrintJobStatus Status { get; init; }
}
