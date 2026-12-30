using Latiprimere.Ipp.Documents;

namespace Latiprimere.Preview;

/// <summary>
/// Makes the PDF a print dialog's Save as PDF saves: the document as it is, with none of a job's settings (ADR 0098, D2).
/// It needs no rasteriser and no printer.
/// </summary>
/// <remarks>
/// Internal, for Latiprimere's own dialogs. An app that makes PDFs uses Latiprimere.Documents (ADR 0074, D2).
/// </remarks>
internal static class StandardPdf
{
	/// <summary>
	/// Checks whether a document can become a PDF.
	/// </summary>
	/// <param name="format">The document's format.</param>
	/// <returns>Whether it can: every format but raw data, which only its printer can read.</returns>
	public static bool CanMake(DocumentFormat format)
	{
		return format == DocumentFormat.Pdf || DocumentConverter.CanConvert(format);
	}

	/// <summary>
	/// Makes the PDF in memory, off the caller's thread.
	/// </summary>
	/// <param name="content">The document. Its stream is read from its position to its end.</param>
	/// <param name="paper">The paper an image or text goes on, with the usual margins. A PDF keeps its own.</param>
	/// <param name="cancellationToken">Cancels reading a PDF. An image or text is laid out to its end.</param>
	/// <returns>The PDF, from its start: a PDF byte for byte, so its links, signature and password stay. The caller
	/// disposes the stream.</returns>
	/// <exception cref="ArgumentException">The content is raw data.</exception>
	/// <exception cref="PrintException">An image can't be read, or is too large.</exception>
	/// <exception cref="NotSupportedException">Text has a character that can't be shown without an embedded font.</exception>
	/// <exception cref="OperationCanceledException">The token was cancelled.</exception>
	public static Task<MemoryStream> MakeAsync(PrintContent content, MediaSize paper, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(content);
		ArgumentNullException.ThrowIfNull(paper);

		if (!StandardPdf.CanMake(content.Format))
		{
			throw new ArgumentException(null, nameof(content));
		}

		return content.Format == DocumentFormat.Pdf
			? Task.Run(() => StandardPdf.CopyAsync(content.Content, cancellationToken), cancellationToken)
			: Task.Run(() => DocumentConverter.ToPdf(content, paper, PrintOptions.Default).Pdf, cancellationToken);
	}

	/// <summary>
	/// Reads a stream into memory.
	/// </summary>
	/// <param name="stream">The stream.</param>
	/// <param name="cancellationToken">Cancels reading it.</param>
	/// <returns>What was in it, from its start.</returns>
	private static async Task<MemoryStream> CopyAsync(Stream stream, CancellationToken cancellationToken)
	{
		MemoryStream copy = new MemoryStream();

		try
		{
			await stream.CopyToAsync(copy, cancellationToken).ConfigureAwait(false);
			copy.Position = 0;

			return copy;
		}
		catch
		{
			await copy.DisposeAsync().ConfigureAwait(false);

			throw;
		}
	}
}
