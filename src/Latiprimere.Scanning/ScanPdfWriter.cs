using Latiprimere.Rendering;
using Latiprimere.Scanning.Resources;

namespace Latiprimere.Scanning;

/// <summary>
/// Puts the pages of any number of scans in one PDF, such as several sheets scanned one by one on the glass.
/// </summary>
/// <remarks>
/// <para>
/// Add each scan or page in the order wanted, then call <see cref="CompleteAsync"/>: before that, what is written isn't
/// a whole PDF, and disposing the writer doesn't finish it. For a single scan, use
/// <see cref="ScanJobExtensions.SaveAsPdfAsync"/>.
/// </para>
/// <para>
/// Each page is the size of what was scanned, the image in it unchanged, and is written as it is added, so one page is
/// held in memory at a time. If a scan fails, or a page can't go in a PDF, the pages before it stay and you can go on: scan
/// the rest, or complete the PDF without it. Only when writing to the stream fails or is cancelled is the PDF lost, and
/// every call after that refused.
/// </para>
/// <para>
/// Not safe to use from several threads at once: wait for each call before the next.
/// </para>
/// </remarks>
public sealed class ScanPdfWriter : IAsyncDisposable
{
	/// <summary>
	/// The most a PDF is let grow to: its table of where things are has ten digits for each (ISO 32000-1, 7.5.4). What
	/// ends it is kept free. It also ends a scan from a feeder that never runs out.
	/// </summary>
	internal const long MaxBytes = 9_990_000_000;

	private readonly Stream output;                            // Where the PDF goes, not owned
	private readonly long maxBytes;                            // The most it is let grow to, before what ends it
	private readonly MemoryStream buffer = new MemoryStream(); // What the writer has written since the last flush
	private readonly PdfDocumentWriter writer;                 // Writes to the buffer, as it can't write asynchronously
	private long written;                                      // Bytes passed on to the output
	private bool isWriting;                                    // Whether a page or the end is on its way, or failed to get there
	private bool isCompleted;                                  // Whether the PDF is whole
	private bool isDisposed;                                   // Whether it was disposed

	/// <summary>
	/// Initialises a new instance of the <see cref="ScanPdfWriter"/> class. Nothing is written until a page is added.
	/// </summary>
	/// <param name="output">Where to write the PDF, from its position on. It needn't seek, is only written to
	/// asynchronously, and isn't closed.</param>
	/// <exception cref="ArgumentNullException"><paramref name="output"/> is <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException"><paramref name="output"/> can't be written.</exception>
	public ScanPdfWriter(Stream output)
		: this(output, ScanPdfWriter.MaxBytes)
	{
	}

	/// <summary>
	/// Initialises a new instance of the <see cref="ScanPdfWriter"/> class with a limit of its own.
	/// </summary>
	/// <param name="output">Where the PDF goes.</param>
	/// <param name="maxBytes">The most it is let grow to, before what ends it.</param>
	internal ScanPdfWriter(Stream output, long maxBytes)
	{
		ArgumentNullException.ThrowIfNull(output);

		if (!output.CanWrite)
		{
			throw new ArgumentException(ExceptionMessages.PdfOutputNotWritable, nameof(output));
		}

		this.output = output;
		this.maxBytes = maxBytes;
		this.writer = new PdfDocumentWriter(this.buffer);
	}

	/// <summary>
	/// Gets how many pages have been added.
	/// </summary>
	public int PageCount { get; private set; }

	/// <summary>
	/// Adds every page of a scan as it comes.
	/// </summary>
	/// <param name="job">The scan, as <see cref="ScanFormat.Jpeg"/>. Its documents mustn't have been asked for yet, and it
	/// isn't disposed.</param>
	/// <param name="cancellationToken">A token to stop. It doesn't stop the scanner; disposing the scan does. The pages
	/// already added stay.</param>
	/// <returns>A task that completes when the scan has ended and its pages are written.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="job"/> is <see langword="null"/>.</exception>
	/// <exception cref="InvalidOperationException">The scan's documents have been asked for before, the PDF is complete, or
	/// writing it failed.</exception>
	/// <exception cref="ObjectDisposedException">The writer is disposed.</exception>
	/// <exception cref="ScanException">The scan failed on the way, gave no pages, or gave something that can't be added,
	/// such as a PDF. The pages before that are added: <see cref="PageCount"/> says how many there are.</exception>
	public Task AddAsync(IScanJob job, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(job);

		// Before the scanner's pages are taken, which it gives only once
		this.CheckUsable();

		return this.AddScanAsync(job, cancellationToken);
	}

	/// <summary>
	/// Adds one page, such as a scanned page kept from before.
	/// </summary>
	/// <param name="jpeg">The page, a JPEG. It is read from its position to its end, and isn't closed.</param>
	/// <param name="resolution">The resolution it was scanned at, in dots per inch, which gives the page its size; or
	/// <see langword="null"/> for the one the JPEG says it has, or else
	/// <see cref="ScanOptions.PreferredResolution"/>. Give it if you know it, as scanners often leave a wrong one in
	/// their JPEGs.</param>
	/// <param name="rotation">How far to turn the page. The image itself isn't changed, so nothing of it is lost.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>A task that completes when the page is written.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="jpeg"/> is <see langword="null"/>.</exception>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="resolution"/> is less than 1, or
	/// <paramref name="rotation"/> isn't a value the enum defines.</exception>
	/// <exception cref="InvalidOperationException">The PDF is complete, or writing it failed.</exception>
	/// <exception cref="ObjectDisposedException">The writer is disposed.</exception>
	/// <exception cref="ScanException">It isn't a JPEG a PDF can hold, or the PDF is full.</exception>
	public Task AddPageAsync
	(
		Stream            jpeg,
		int?              resolution = null,
		RasterRotation    rotation = RasterRotation.None,
		CancellationToken cancellationToken = default
	)
	{
		ArgumentNullException.ThrowIfNull(jpeg);

		if (resolution is not null)
		{
			ArgumentOutOfRangeException.ThrowIfLessThan(resolution.Value, 1, nameof(resolution));
		}

		if (rotation is < RasterRotation.None or > RasterRotation.Counterclockwise90)
		{
			throw new ArgumentOutOfRangeException(nameof(rotation), rotation, null);
		}

		this.CheckUsable();

		return this.AddImageAsync(jpeg, resolution, rotation, ExceptionMessages.PdfImageUnusable, cancellationToken);
	}

	/// <summary>
	/// Ends the PDF, which is whole after that. No page can be added any more.
	/// </summary>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>A task that completes when everything is written and the stream flushed.</returns>
	/// <exception cref="InvalidOperationException">No page has been added, the PDF is complete already, or writing it
	/// failed.</exception>
	/// <exception cref="ObjectDisposedException">The writer is disposed.</exception>
	public Task CompleteAsync(CancellationToken cancellationToken = default)
	{
		this.CheckUsable();

		// A PDF has at least one
		if (this.PageCount == 0)
		{
			throw new InvalidOperationException(ExceptionMessages.PdfNothingAdded);
		}

		return this.FinishAsync(cancellationToken);
	}

	/// <summary>
	/// Releases the writer's memory. The stream isn't closed, and a PDF that isn't complete isn't finished.
	/// </summary>
	/// <returns>A completed task.</returns>
	public ValueTask DisposeAsync()
	{
		if (!this.isDisposed)
		{
			this.isDisposed = true;
			this.writer.Dispose();
			this.buffer.Dispose();
		}

		return ValueTask.CompletedTask;
	}

	/// <summary>
	/// Adds a page of a scan.
	/// </summary>
	/// <param name="document">The page, as a JPEG.</param>
	/// <param name="resolution">The resolution the scan was settled on, if known.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>A task that completes when it is written.</returns>
	/// <exception cref="ScanException">The scanner stopped sending it, or a PDF can't hold it.</exception>
	internal Task AddDocumentAsync(ScannedDocument document, int? resolution, CancellationToken cancellationToken)
	{
		string problem = ExceptionMessages.FormatPdfPageUnusable(document.Number);

		return this.AddImageAsync(document.Content, resolution, RasterRotation.None, problem, cancellationToken);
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
	/// Gives the resolution a JPEG says it has, or the usual one if it says none that can be right.
	/// </summary>
	/// <param name="dpi">What it says.</param>
	/// <returns>The resolution.</returns>
	private static double OrPreferred(double? dpi)
	{
		return dpi is >= 1 and <= 100_000 ? dpi.Value : ScanOptions.PreferredResolution;
	}

	/// <summary>
	/// Checks that the PDF can still be added to or ended.
	/// </summary>
	/// <exception cref="InvalidOperationException">It is complete, or writing it failed.</exception>
	/// <exception cref="ObjectDisposedException">The writer is disposed.</exception>
	private void CheckUsable()
	{
		ObjectDisposedException.ThrowIf(this.isDisposed, this);

		if (this.isCompleted)
		{
			throw new InvalidOperationException(ExceptionMessages.PdfAlreadyComplete);
		}

		if (this.isWriting)
		{
			throw new InvalidOperationException(ExceptionMessages.PdfWritingFailed);
		}
	}

	/// <summary>
	/// Adds every page of a scan.
	/// </summary>
	/// <param name="job">The scan.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>A task that completes when they are written.</returns>
	private async Task AddScanAsync(IScanJob job, CancellationToken cancellationToken)
	{
		int before = this.PageCount;

		await foreach (ScannedDocument document in job.GetDocumentsAsync(cancellationToken).ConfigureAwait(false))
		{
			if (document.Format != ScanFormat.Jpeg)
			{
				throw new ScanException(ExceptionMessages.PdfNotJoinable);
			}

			await this.AddDocumentAsync(document, job.Options.Resolution, cancellationToken).ConfigureAwait(false);
		}

		if (this.PageCount == before)
		{
			throw new ScanException(ExceptionMessages.PdfWithoutPages);
		}
	}

	/// <summary>
	/// Adds a page the size of its image, and passes it on.
	/// </summary>
	/// <param name="content">The JPEG.</param>
	/// <param name="resolution">The resolution it was scanned at, in dots per inch, if known: it is what the scanner
	/// was told, where what a JPEG says of itself is often left at a default.</param>
	/// <param name="rotation">How far to turn it.</param>
	/// <param name="problem">What to say if a PDF can't hold it.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>A task that completes when it is written.</returns>
	/// <exception cref="ScanException">A PDF can't hold it, or is full.</exception>
	private async Task AddImageAsync
	(
		Stream            content,
		int?              resolution,
		RasterRotation    rotation,
		string            problem,
		CancellationToken cancellationToken
	)
	{
		// The whole page first, so one that is cut off leaves nothing of itself in the PDF
		byte[] page = await ScanPdfWriter.ReadAsync(content, cancellationToken).ConfigureAwait(false);
		PageImage image;

		try
		{
			image = JpegReader.Read(page);
		}
		catch (PrintException exception)
		{
			// The reader is printing's too, and an application that scans doesn't expect its exceptions
			throw new ScanException(problem, exception);
		}

		if (this.written + page.Length > this.maxBytes)
		{
			throw new ScanException(ExceptionMessages.FormatPdfTooLarge(this.maxBytes, this.PageCount + 1));
		}

		cancellationToken.ThrowIfCancellationRequested();
		double width = Units.DotsToPoints(image.Width, resolution ?? ScanPdfWriter.OrPreferred(image.DpiX));
		double height = Units.DotsToPoints(image.Height, resolution ?? ScanPdfWriter.OrPreferred(image.DpiY));

		// EXIF's orientations from 5 show the image on its side
		if (image.Orientation >= 5)
		{
			(width, height) = (height, width);
		}

		this.isWriting = true;
		this.writer.PageRotation = (int)rotation * 90;
		this.writer.BeginPage(width, height);
		this.writer.DrawImage(image.Image, ImageOrientation.Matrix(image.Orientation, 0, 0, width, height));
		this.writer.EndPage();
		await this.FlushAsync(cancellationToken).ConfigureAwait(false);
		this.PageCount++;
		this.isWriting = false;
	}

	/// <summary>
	/// Ends the PDF.
	/// </summary>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>A task that completes when it is written.</returns>
	private async Task FinishAsync(CancellationToken cancellationToken)
	{
		cancellationToken.ThrowIfCancellationRequested();
		this.isWriting = true;
		this.writer.Complete();
		await this.FlushAsync(cancellationToken).ConfigureAwait(false);
		await this.output.FlushAsync(cancellationToken).ConfigureAwait(false);
		this.isCompleted = true;
		this.isWriting = false;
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
