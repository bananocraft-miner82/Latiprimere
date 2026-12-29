namespace Latiprimere;

/// <summary>
/// Describes the status of a print job at a point in time.
/// </summary>
public sealed record PrintJobStatus
{
	/// <summary>
	/// Gets the identifier of the job, as assigned by the print system.
	/// </summary>
	public required string JobId { get; init; }

	/// <summary>
	/// Gets the job's state.
	/// </summary>
	public required PrintJobState State { get; init; }

	/// <summary>
	/// Gets additional detail about the state from the print system, if any.
	/// </summary>
	/// <remarks>
	/// The printer's or server's own message when it gives one. For a printer reached over IPP or a CUPS queue that
	/// gives none, it says what <see cref="StateReasons"/> means, when Latiprimere knows the reason, such as a job
	/// cancelled at the printer, or one it can't print with the options chosen.
	/// </remarks>
	public string? StateMessage { get; init; }

	/// <summary>
	/// Gets why the job is in its state, as IPP <c>job-state-reasons</c> keywords, such as
	/// <c>job-canceled-at-device</c>, <c>aborted-by-system</c> or <c>printer-stopped</c>; or none, when the print system
	/// gives no reason.
	/// </summary>
	/// <remarks>
	/// Reported by printers reached over IPP and by CUPS, in the order they give them, without <c>none</c>. The Windows
	/// spooler gives none, except for jobs it sends to a queue's IPP printer. The keywords are defined by RFC 8011,
	/// section 5.3.8, and the PWG; printers may add their own.
	/// </remarks>
	public IReadOnlyList<string> StateReasons { get; init; } = Array.Empty<string>();

	/// <summary>
	/// Gets the number of pages printed so far, if the print system reports it.
	/// </summary>
	/// <remarks>
	/// IPP printers and CUPS give the sides printed, as <see cref="ImpressionsCompleted"/> does; the Windows spooler
	/// gives its own count of pages printed.
	/// </remarks>
	public int? PagesCompleted { get; init; }

	/// <summary>
	/// Gets the number of sides of paper printed so far, if the print system reports it: two for a sheet printed on
	/// both sides, and one for a sheet of several pages (<see cref="PrintOptions.PagesPerSheet"/>).
	/// </summary>
	/// <remarks>
	/// IPP's <c>job-impressions-completed</c>, and the Windows spooler's pages printed, which on Latiprimere's GDI path
	/// are sides. A Windows job of raw data, or one found with <see cref="IPrinter.GetJobAsync"/> or a job listing, has
	/// none, as its pages may not be sides. Copies count each time they print. A job the print system no longer lists keeps the counts read once
	/// it had finished, and has none if it was last read while it still printed, as those would undercount it.
	/// </remarks>
	public int? ImpressionsCompleted { get; init; }

	/// <summary>
	/// Gets the number of sheets of paper used so far, if the print system reports it; a sheet printed on both sides
	/// counts once.
	/// </summary>
	/// <remarks>
	/// IPP's <c>job-media-sheets-completed</c>. The Windows spooler doesn't report it, except for a job it sends to a
	/// queue's IPP printer.
	/// </remarks>
	public int? SheetsCompleted { get; init; }

	/// <summary>
	/// Gets the number of sides printed in colour so far, full colour and highlight colour together, if the printer
	/// reports the split.
	/// </summary>
	/// <remarks>
	/// From IPP's <c>job-impressions-completed-col</c>, which some printers report for accounting. Blank sides are in
	/// neither this nor <see cref="MonochromeImpressionsCompleted"/>. <see langword="null"/> where the split isn't
	/// reported, its counts don't add up to <see cref="ImpressionsCompleted"/>, or one is negative. Where the printer
	/// reports no total, the split is given if it can be read only one way, without two-sided counts.
	/// </remarks>
	public int? ColorImpressionsCompleted { get; init; }

	/// <summary>
	/// Gets the number of sides printed in black alone so far, if the printer reports the split.
	/// </summary>
	/// <remarks>
	/// From IPP's <c>job-impressions-completed-col</c>, as <see cref="ColorImpressionsCompleted"/> is.
	/// </remarks>
	public int? MonochromeImpressionsCompleted { get; init; }

	/// <summary>
	/// Gets the time at which this status was read.
	/// </summary>
	public required DateTimeOffset Timestamp { get; init; }

	/// <summary>
	/// Gets a value indicating whether the job has ended without the print system knowing how: it may have printed or
	/// not, so someone has to look before it is printed again. <see cref="State"/> is then
	/// <see cref="PrintJobState.Unknown"/>.
	/// </summary>
	/// <remarks>
	/// Jobs printed through <c>Latiprimere.CloudPrinting.Server</c> can end so, as when an office's computer loses power
	/// while it prints one. The Windows spooler and CUPS don't report it.
	/// </remarks>
	public bool IsEndUnknown { get; init; }

	/// <summary>
	/// Gets a value indicating whether the job has reached a final state and will not change again, or has ended without
	/// anyone knowing how (<see cref="IsEndUnknown"/>).
	/// </summary>
	public bool IsTerminal
	{
		get
		{
			// Completed, cancelled and aborted jobs never change state again
			return this.IsEndUnknown || this.State is PrintJobState.Completed or PrintJobState.Canceled or PrintJobState.Aborted;
		}
	}
}
