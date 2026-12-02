namespace Latiprimere.Demo.Settings;

/// <summary>
/// A job remembered between runs, to look up again with <see cref="IPrinter.GetJobAsync"/>: its IDs and what it was,
/// never its document.
/// </summary>
/// <remarks>
/// The properties have setters for the JSON reader, as <see cref="PrintSystemSettings"/> explains.
/// </remarks>
internal sealed record RememberedJob
{
	/// <summary>Gets or sets the printer's ID, as the catalog gives it.</summary>
	public string PrinterId { get; set; } = string.Empty;

	/// <summary>Gets or sets the job's ID, as the print system gave it.</summary>
	public string JobId { get; set; } = string.Empty;

	/// <summary>Gets or sets the printer's name, to show before it is looked up.</summary>
	public string PrinterName { get; set; } = string.Empty;

	/// <summary>Gets or sets what was printed.</summary>
	public string ContentName { get; set; } = string.Empty;

	/// <summary>Gets or sets when it was submitted, or looked up.</summary>
	public DateTimeOffset SubmittedAt { get; set; }
}
