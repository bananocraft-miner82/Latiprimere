using Latiprimere.Scanning.Resources;

namespace Latiprimere.Scanning;

/// <summary>
/// Puts a scan's pages in one PDF as they come (ADR 0091, S3).
/// </summary>
/// <remarks>
/// The PDF writer writes synchronously, which some streams refuse, such as an ASP.NET Core response. So it writes to
/// memory, a page at a time, and that goes on asynchronously.
/// </remarks>
internal sealed class ScanPdf : IDisposable
{
	/// <summary>
	/// The most a PDF is let grow to: its table of where things are has ten digits for each (ISO 32000-1, 7.5.4). What
	/// ends it is kept free. It also ends a scan from a feeder that never runs out.
	/// </summary>
	internal const long MaxBytes = 9_990_000_000;

	private readonly Stream output;                            // Where the PDF goes, not owned
	private readonly MemoryStream buffer = new MemoryStream(); // What the writer has written since the last flush
	private readonly PdfDocumentWriter writer;                 // Writes to the buffer
	private long written;                                      // Bytes passed on to the output

	/// <summary>
	/// Initialises a new instance of the <see cref="ScanPdf"/> class.
	/// </summary>
	/// <param name="output">Where the PDF goes.</param>
	private ScanPdf(Stream output)
	{
		this.output = output;
		this.writer = new PdfDocumentWriter(this.buffer);
	}

	/// <summary>
	/// Releases the writer and its memory. The output isn't closed.
	/// </summary>
	public void Dispose()
	{
		this.writer.Dispose();
		this.buffer.Dispose();
	}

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
		ScanPdf? pdf = null;       // Once there is a page to put in it
		bool isPassedOn = false;   // Whether the scanner made the PDF, and it has been written

		try
		{
			await foreach (ScannedDocument document in job.GetDocumentsAsync(cancellationToken).ConfigureAwait(false))
			{
				if (isPassedOn || (document.Format == ScanFormat.Pdf && pdf is not null))
				{
					throw new ScanException(ExceptionMessages.PdfSeveralDocuments);
				}

				if (document.Format == ScanFormat.Pdf)
				{
					await document.Content.CopyToAsync(output, cancellationToken).ConfigureAwait(false);
					isPassedOn = true;

					continue;
				}

				// The whole page first, so one that is cut off leaves nothing of itself in the PDF
				byte[] page = await ScanPdf.ReadAsync(document.Content, cancellationToken).ConfigureAwait(false);
				PageImage image = ScanPdf.ReadImage(page, document.Number);

				if ((pdf?.written ?? 0) + page.Length > maxBytes)
				{
					throw new ScanException(ExceptionMessages.FormatPdfTooLarge(maxBytes, document.Number));
				}

				pdf ??= new ScanPdf(output);
				await pdf.AddAsync(image, job.Options.Resolution, cancellationToken).ConfigureAwait(false);
			}

			if (pdf is not null)
			{
				await pdf.FinishAsync(cancellationToken).ConfigureAwait(false);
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
		catch (ScanException) when (pdf is not null)
		{
			// The pages before the failure are good, and may be most of a long stack
			await pdf.FinishAsync(cancellationToken).ConfigureAwait(false);

			throw;
		}
		finally
		{
			pdf?.Dispose();
		}
	}

	/// <summary>
	/// Reads a page whole.
	/// </summary>
	/// <param name="content">The page.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>Its bytes.</returns>
	private static async Task<byte[]> ReadAsync(Stream content, CancellationToken cancellationToken)
	{
		using MemoryStream copy = new MemoryStream();
		await content.CopyToAsync(copy, cancellationToken).ConfigureAwait(false);

		return copy.ToArray();
	}

	/// <summary>
	/// Reads a page's header, for its size, without decoding it.
	/// </summary>
	/// <param name="page">The JPEG.</param>
	/// <param name="number">Its place in the scan.</param>
	/// <returns>The image.</returns>
	/// <exception cref="ScanException">A PDF can't hold it.</exception>
	private static PageImage ReadImage(byte[] page, int number)
	{
		try
		{
			return JpegReader.Read(page);
		}
		catch (PrintException exception)
		{
			// The reader is printing's too, and an application that scans doesn't expect its exceptions
			throw new ScanException(ExceptionMessages.FormatPdfPageUnusable(number), exception);
		}
	}

	/// <summary>
	/// Adds a page the size of its image, and passes it on.
	/// </summary>
	/// <param name="image">The page.</param>
	/// <param name="resolution">The resolution it was scanned at, in dots per inch, if known: it is what the scanner
	/// was told, where what a JPEG says of itself is often left at a default.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>A task that completes when it is written.</returns>
	private Task AddAsync(PageImage image, int? resolution, CancellationToken cancellationToken)
	{
		double width = Units.DotsToPoints(image.Width, resolution ?? ScanPdf.OrPreferred(image.DpiX));
		double height = Units.DotsToPoints(image.Height, resolution ?? ScanPdf.OrPreferred(image.DpiY));

		// EXIF's orientations from 5 show the image on its side
		if (image.Orientation >= 5)
		{
			(width, height) = (height, width);
		}

		this.writer.BeginPage(width, height);
		this.writer.DrawImage(image.Image, ImageOrientation.Matrix(image.Orientation, 0, 0, width, height));
		this.writer.EndPage();

		return this.FlushAsync(cancellationToken);
	}

	/// <summary>
	/// Gives the resolution a JPEG says it has, or the usual one if it says none that can be right.
	/// </summary>
	/// <param name="dpi">What it says.</param>
	/// <returns>The resolution.</returns>
	private static double OrPreferred(double? dpi)
	{
		return dpi is >= 1 and <= 100_000 ? dpi.Value : ScanOptions.PreferredResolution;
	}

	/// <summary>
	/// Ends the PDF.
	/// </summary>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>A task that completes when it is written.</returns>
	private async Task FinishAsync(CancellationToken cancellationToken)
	{
		this.writer.Complete();
		await this.FlushAsync(cancellationToken).ConfigureAwait(false);
		await this.output.FlushAsync(cancellationToken).ConfigureAwait(false);
	}

	/// <summary>
	/// Passes on what the writer has written.
	/// </summary>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>A task that completes when it is written.</returns>
	private async Task FlushAsync(CancellationToken cancellationToken)
	{
		this.buffer.Position = 0;
		await this.buffer.CopyToAsync(this.output, cancellationToken).ConfigureAwait(false);
		this.written += this.buffer.Length;
		this.buffer.SetLength(0);
	}
}
