namespace Latiprimere.Designer.Printing;

/// <summary>
/// Printing from the app (ADR 0081, D11): the printers Latiprimere finds, a printer's paper, and a PDF sent to it.
/// </summary>
internal interface IPrinting
{
	/// <summary>
	/// Lists the printers, from every print system that answers.
	/// </summary>
	/// <param name="cancellationToken">Stops it.</param>
	/// <returns>The printers, the default first if there is one.</returns>
	Task<IReadOnlyList<PrinterInfo>> GetPrintersAsync(CancellationToken cancellationToken);

	/// <summary>
	/// Lists the paper a printer takes, or the common sizes if it doesn't say, with the document's own first if the
	/// printer doesn't list it but takes any size in a range it is in, as a roll's or a label's.
	/// </summary>
	/// <param name="printerId">The printer.</param>
	/// <param name="designedOn">The document's paper.</param>
	/// <param name="cancellationToken">Stops it.</param>
	/// <returns>The sizes.</returns>
	Task<IReadOnlyList<MediaSize>> GetPaperAsync(string printerId, MediaSize designedOn, CancellationToken cancellationToken);

	/// <summary>
	/// Sends a PDF to a printer.
	/// </summary>
	/// <param name="printerId">The printer.</param>
	/// <param name="pdf">The PDF.</param>
	/// <param name="options">How to print it.</param>
	/// <param name="cancellationToken">Stops it.</param>
	/// <returns>A task that completes once the printer has the job.</returns>
	/// <exception cref="PrintException">The printer can't take it.</exception>
	Task PrintAsync(string printerId, byte[] pdf, PrintOptions options, CancellationToken cancellationToken);
}
