using Latiprimere.Scanning.Resources;

namespace Latiprimere.Scanning;

/// <summary>
/// What applications often do with a scan, for the scans of any scan system.
/// </summary>
public static class ScanJobExtensions
{
	/// <summary>
	/// Saves everything scanned as one PDF.
	/// </summary>
	/// <param name="job">The scan. Its documents mustn't have been asked for yet, and it isn't disposed.</param>
	/// <param name="output">Where to write the PDF, from its position on. It needn't seek, and isn't closed.</param>
	/// <param name="cancellationToken">A token to stop. It doesn't stop the scanner; disposing the scan does.</param>
	/// <returns>A task that completes when the PDF is written.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="job"/> or <paramref name="output"/> is
	/// <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException"><paramref name="output"/> can't be written.</exception>
	/// <exception cref="InvalidOperationException">The scan's documents have been asked for before: the scanner gives
	/// each only once.</exception>
	/// <exception cref="ScanException">The scan failed on the way, or gave something a PDF can't hold.</exception>
	/// <remarks>
	/// <para>
	/// Scanned as <see cref="ScanFormat.Jpeg"/>, each side of paper becomes a page the size of what was scanned, which is
	/// the paper's if <see cref="ScanOptions.MediaSize"/> gives it, the image in it unchanged. One page is held in memory
	/// at a time. A PDF the scanner made itself, with
	/// <see cref="ScanFormat.Pdf"/>, is written as it is.
	/// </para>
	/// <para>
	/// If a scan fails partway, as with a paper jam, a PDF of the pages before it is finished first, and the failure
	/// thrown then, so a long stack isn't lost: keep it or delete it. Where there was no page before the failure, where
	/// the scanner was making the PDF, or if you cancel, what was written isn't a whole PDF.
	/// </para>
	/// <para>
	/// To put several scans in one PDF, use <see cref="ScanPdfWriter"/>.
	/// </para>
	/// </remarks>
	public static Task SaveAsPdfAsync(this IScanJob job, Stream output, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(job);
		ArgumentNullException.ThrowIfNull(output);

		// Before the scanner's pages are taken, which it gives only once
		if (!output.CanWrite)
		{
			throw new ArgumentException(ExceptionMessages.PdfOutputNotWritable, nameof(output));
		}

		return ScanPdf.SaveAsync(job, output, ScanPdfWriter.MaxBytes, cancellationToken);
	}
}
