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

	/// <summary>
	/// Shows the driver's settings window. Blocks until the user closes it, so it needs a thread of its own, in a
	/// single-threaded apartment, as drivers expect (ADR 0096).
	/// </summary>
	/// <param name="settings">The settings to start from.</param>
	/// <param name="ownerWindow">The window it belongs to, on any thread, or zero.</param>
	/// <param name="cancellationToken">Closes the window.</param>
	/// <returns>The settings before and after, or <see langword="null"/> if the user cancelled.</returns>
	/// <exception cref="PrintException">The driver couldn't show it.</exception>
	/// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled.</exception>
	DriverSettings? ShowSettings(GdiJobSettings settings, nint ownerWindow, CancellationToken cancellationToken);
}
