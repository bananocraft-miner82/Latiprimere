using Latiprimere.Ipp.Resources;
using Latiprimere.Rendering;

namespace Latiprimere.Ipp.Documents;

/// <summary>
/// Several documents in one job, for IPP printers, CUPS and Windows queues alike: the checks, and combining every
/// document but raw data into one PDF, which then prints as any PDF does (ADR 0087).
/// </summary>
internal static class MultipleDocumentJob
{
	/// <summary>
	/// Checks a job's documents and the settings that can't apply to several: page ranges, a booklet and uncollated
	/// copies. Raw data goes only with raw data.
	/// </summary>
	/// <param name="documents">The documents.</param>
	/// <param name="options">The job's options.</param>
	/// <exception cref="ArgumentNullException"><paramref name="documents"/> or <paramref name="options"/> is
	/// <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException">The list is empty, holds null, or reads a stream twice.</exception>
	/// <exception cref="NotSupportedException">A setting can't apply to several documents, or raw data is mixed with
	/// other formats.</exception>
	internal static void Check(IReadOnlyList<PrintContent> documents, PrintOptions options)
	{
		DocumentListChecks.Check(documents, nameof(documents));
		ArgumentNullException.ThrowIfNull(options);

		if (documents.Count == 1)
		{
			return;
		}

		string? setting = options.PageRanges.Count > 0 ? nameof(PrintOptions.PageRanges)
			: options.Booklet ? nameof(PrintOptions.Booklet)
			: options.Collate == false ? nameof(PrintOptions.Collate)
			: null;

		if (setting is not null)
		{
			throw new NotSupportedException(ExceptionMessages.FormatMultipleDocumentsSetting(setting));
		}

		int raw = documents.Count(document => document.Format == DocumentFormat.Raw);

		if (raw > 0 && raw < documents.Count)
		{
			throw new NotSupportedException(ExceptionMessages.MultipleDocumentsMixRawData);
		}
	}

	/// <summary>
	/// Tells whether every document is raw data, which goes as it is, one after another, not combined.
	/// </summary>
	/// <param name="documents">The documents, checked.</param>
	/// <returns>True if every one is raw data.</returns>
	internal static bool IsRawData(IReadOnlyList<PrintContent> documents)
	{
		return documents.All(document => document.Format == DocumentFormat.Raw);
	}

	/// <summary>
	/// Gives the print system's combiner, or refuses the job, saying what it needs, where it has none.
	/// </summary>
	/// <param name="combiner">The combiner, or <see langword="null"/> if there is none.</param>
	/// <param name="printerId">The printer's ID, for the message.</param>
	/// <returns>The combiner.</returns>
	/// <exception cref="NotSupportedException">There is none.</exception>
	internal static IPdfCombiner FindCombiner(IPdfCombiner? combiner, string printerId)
	{
		return combiner ?? throw new NotSupportedException(ExceptionMessages.FormatMultipleDocumentsNeedCombiner(printerId));
	}

	/// <summary>
	/// Gives the number of pages each document but the last is made up to, so the next starts on a new sheet: pages per
	/// sheet, twice that if two-sided.
	/// </summary>
	/// <param name="options">The job's options.</param>
	/// <param name="isTwoSided">Whether the job prints on both sides, as asked or by the printer's default.</param>
	/// <returns>The multiple.</returns>
	internal static int ToPageMultiple(PrintOptions options, bool isTwoSided)
	{
		return options.PagesPerSheet * (isTwoSided ? 2 : 1);
	}

	/// <summary>
	/// Combines the documents into one PDF: images and text laid out as PDFs first, then every page in order, with
	/// blank pages so each starts on a new sheet.
	/// </summary>
	/// <param name="documents">The documents, checked, none of them raw data.</param>
	/// <param name="combiner">The combiner.</param>
	/// <param name="pageMultiple">From <see cref="ToPageMultiple"/>.</param>
	/// <param name="layOutAsync">Lays an image or text out as a PDF on the printer's paper.</param>
	/// <param name="cancellationToken">A token to cancel it.</param>
	/// <returns>The combined PDF, from its start. The caller disposes it.</returns>
	internal static async Task<MemoryStream> CombineAsync
	(
		IReadOnlyList<PrintContent>                                  documents,
		IPdfCombiner                                                 combiner,
		int                                                          pageMultiple,
		Func<PrintContent, CancellationToken, Task<MemoryStream>>    layOutAsync,
		CancellationToken                                            cancellationToken
	)
	{
		List<MemoryStream> laidOut = [];

		try
		{
			List<PrintContent> pdfs = new List<PrintContent>(documents.Count);

			foreach (PrintContent document in documents)
			{
				if (document.Format == DocumentFormat.Pdf)
				{
					pdfs.Add(document);

					continue;
				}

				MemoryStream pdf = await layOutAsync(document, cancellationToken).ConfigureAwait(false);
				laidOut.Add(pdf);
				pdfs.Add(PrintContent.FromPdf(pdf));
			}

			cancellationToken.ThrowIfCancellationRequested();

			// PDFium blocks, so off the caller's thread
			MemoryStream combined = new MemoryStream();

			try
			{
				await Task.Run(() => combiner.Combine(pdfs, combined, new PdfCombineOptions { PageMultiple = pageMultiple }), cancellationToken).ConfigureAwait(false);
				combined.Position = 0;

				return combined;
			}
			catch
			{
				await combined.DisposeAsync().ConfigureAwait(false);

				throw;
			}
		}
		finally
		{
			foreach (MemoryStream pdf in laidOut)
			{
				await pdf.DisposeAsync().ConfigureAwait(false);
			}
		}
	}
}
