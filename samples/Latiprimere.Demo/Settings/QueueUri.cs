namespace Latiprimere.Demo.Settings;

/// <summary>
/// The IPP URI of a Windows queue, for printing PDFs straight to the printer over IPP.
/// </summary>
/// <remarks>
/// The properties have setters for the JSON reader, as <see cref="PrintSystemSettings"/> explains.
/// </remarks>
internal sealed record QueueUri
{
	/// <summary>Gets or sets the queue's name.</summary>
	public string QueueName { get; set; } = string.Empty;

	/// <summary>Gets or sets the printer's IPP URI.</summary>
	public string PrinterUri { get; set; } = string.Empty;
}
