namespace Latiprimere.Designer.Printing;

/// <summary>
/// Prints the document open, through the print dialog.
/// </summary>
internal interface IDocumentPrinting
{
	/// <summary>
	/// Shows the print dialog, which prints when the user asks.
	/// </summary>
	/// <param name="pdf">The document as PDF.</param>
	/// <param name="paper">The paper it is designed on, chosen where the printer has it.</param>
	/// <param name="jobName">The job's name.</param>
	/// <returns>A task that completes when the dialog closes.</returns>
	Task PrintAsync(byte[] pdf, MediaSize paper, string jobName);
}
