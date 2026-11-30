namespace Latiprimere.Windows.Gdi;

/// <summary>
/// Prints rendered documents through GDI. Keeps the rest of the adapter free of GDI and lets tests substitute a fake.
/// </summary>
internal interface IGdiPrinter
{
	/// <summary>
	/// Renders every page of a document onto a printer device context and spools the job. Blocks until the job has
	/// been spooled.
	/// </summary>
	/// <param name="request">What to print, where and how.</param>
	/// <param name="cancellationToken">A token to abandon spooling; the partial job is removed.</param>
	/// <returns>The spooler's job ID.</returns>
	/// <exception cref="PrintException">GDI or the spooler failed; see <see cref="Mapping.WindowsErrorMapper"/>.</exception>
	/// <exception cref="OperationCanceledException">Spooling was cancelled.</exception>
	int PrintRasterDocument(GdiPrintRequest request, CancellationToken cancellationToken);

	/// <summary>
	/// Reads the unprintable margins of one paper, in portrait, from an information context set to it (ADR 0061).
	/// Blocks.
	/// </summary>
	/// <param name="printerName">The printer.</param>
	/// <param name="paperId">The driver's paper, a DMPAPER_* number; or <see langword="null"/> for a custom size or
	/// the driver's default.</param>
	/// <param name="customPaper">A custom size, in tenths of a millimetre; or <see langword="null"/>.</param>
	/// <returns>The margins, or <see langword="null"/> if the information context couldn't be opened.</returns>
	/// <exception cref="PrintException">The printer can't be opened, or its driver refuses the settings.</exception>
	PageMargins? ReadMargins(string printerName, short? paperId, (short Width, short Length)? customPaper);
}
