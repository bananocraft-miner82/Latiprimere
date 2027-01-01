using Latiprimere.Scanning.Resources;

namespace Latiprimere.Scanning;

/// <summary>
/// Saves one scan as a PDF (ADR 0091, S3): its pages put in one with <see cref="ScanPdfWriter"/>, or the PDF the scanner
/// made as it is.
/// </summary>
internal static class ScanPdf
{
	/// <summary>
	/// Saves a scan as one PDF.
	/// </summary>
	/// <param name="job">The scan.</param>
	/// <param name="output">Where the PDF goes.</param>
	/// <param name="maxBytes">The most it is let grow to, before what ends it.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>A task that completes when it is written.</returns>
	/// <exception cref="ScanException">The scan failed, or gave something a PDF can't hold.</exception>
	internal static async Task SaveAsync(IScanJob job, Stream output, long maxBytes, CancellationToken cancellationToken)
	{
		ScanPdfWriter pdf = new ScanPdfWriter(output, maxBytes); // Writes nothing before its first page
		bool isPassedOn = false;                                 // Whether the scanner made the PDF, and it has been written

		await using (pdf.ConfigureAwait(false))
		{
			try
			{
				await foreach (ScannedDocument document in job.GetDocumentsAsync(cancellationToken).ConfigureAwait(false))
				{
					if (isPassedOn || (document.Format == ScanFormat.Pdf && pdf.PageCount > 0))
					{
						throw new ScanException(ExceptionMessages.PdfSeveralDocuments);
					}

					if (document.Format == ScanFormat.Pdf)
					{
						await document.Content.CopyToAsync(output, cancellationToken).ConfigureAwait(false);
						isPassedOn = true;

						continue;
					}

					await pdf.AddDocumentAsync(document, job.Options.Resolution, cancellationToken).ConfigureAwait(false);
				}

				if (pdf.PageCount > 0)
				{
					await pdf.CompleteAsync(cancellationToken).ConfigureAwait(false);
				}
				else if (isPassedOn)
				{
					await output.FlushAsync(cancellationToken).ConfigureAwait(false);
				}
				else
				{
					throw new ScanException(ExceptionMessages.PdfWithoutPages);
				}
			}
			catch (ScanException) when (pdf.PageCount > 0)
			{
				// The pages before the failure are good, and may be most of a long stack
				await pdf.CompleteAsync(cancellationToken).ConfigureAwait(false);

				throw;
			}
		}
	}
}
