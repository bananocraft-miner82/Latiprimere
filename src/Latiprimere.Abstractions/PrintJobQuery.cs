namespace Latiprimere;

/// <summary>
/// Says which of a printer's jobs <see cref="IPrinter.GetJobsAsync"/> lists.
/// </summary>
public sealed record PrintJobQuery
{
	/// <summary>
	/// The number of jobs listed when <see cref="Limit"/> isn't set.
	/// </summary>
	/// <remarks>
	/// Declared before <see cref="Default"/> because static fields are initialised in declaration order.
	/// </remarks>
	public static readonly int DefaultLimit = 100;

	/// <summary>
	/// The most jobs one listing can give.
	/// </summary>
	public static readonly int MaximumLimit = 1000;

	/// <summary>
	/// The query used when a caller gives none: every user's unfinished jobs, at most <see cref="DefaultLimit"/>.
	/// </summary>
	public static readonly PrintJobQuery Default = new PrintJobQuery();

	private int limit = PrintJobQuery.DefaultLimit; // The most jobs to list

	/// <summary>
	/// Gets a value indicating whether finished jobs (printed, cancelled or aborted) the print system still remembers
	/// are listed too, after the unfinished ones. Defaults to <see langword="false"/>.
	/// </summary>
	/// <remarks>
	/// Print systems forget finished jobs: CUPS keeps a history of them for a while, network printers keep a short one
	/// or none, and Windows keeps them only on queues set to keep printed documents.
	/// </remarks>
	public bool IncludeFinished { get; init; }

	/// <summary>
	/// Gets a value indicating whether only the requesting user's own jobs are listed. Defaults to
	/// <see langword="false"/>, every user's jobs the print system shows.
	/// </summary>
	/// <remarks>
	/// The requesting user is the one Latiprimere names to the print system: the user name in the CUPS or network
	/// printer options, else the signed-in user; on Windows, the signed-in user. A network printer takes the name as
	/// given, so for one this is a filter, not a guarantee. A job naming another user is left out even when the
	/// printer lists it; one naming no user is kept when the printer was asked for the requesting user's jobs alone.
	/// </remarks>
	public bool OnlyOwnJobs { get; init; }

	/// <summary>
	/// Gets the most jobs to list, from 1 to <see cref="MaximumLimit"/>. Defaults to <see cref="DefaultLimit"/>.
	/// Unfinished jobs fill it first.
	/// </summary>
	/// <exception cref="ArgumentOutOfRangeException">The value is less than 1 or more than
	/// <see cref="MaximumLimit"/>.</exception>
	public int Limit
	{
		get
		{
			return this.limit;
		}

		init
		{
			// Always bounded, as a print server's queue or a CUPS history can hold thousands
			ArgumentOutOfRangeException.ThrowIfLessThan(value, 1, nameof(PrintJobQuery.Limit));
			ArgumentOutOfRangeException.ThrowIfGreaterThan(value, PrintJobQuery.MaximumLimit, nameof(PrintJobQuery.Limit));
			this.limit = value;
		}
	}
}
