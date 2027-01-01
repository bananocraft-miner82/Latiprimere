using Latiprimere.Rendering;
using Latiprimere.Testing.Fakes;

namespace Latiprimere.Ipp.Tests.Fakes;

/// <summary>
/// A combiner that can also read a PDF's pages and place them on others, as PDFium's can, and notes what it was asked
/// for.
/// </summary>
/// <param name="pages">The size of each page of any document.</param>
internal sealed class ComposingCombiner(params PageSize[] pages) : IPdfCombiner, IPdfRasterizer, IPdfComposer
{
	/// <summary>What it writes.</summary>
	public static readonly byte[] Composed = [7, 7, 7];

	/// <summary>Reads the pages.</summary>
	private readonly QuadrantRasterizer rasterizer = new QuadrantRasterizer(pages);

	/// <summary>Gets what the last new PDF was to have on its pages, or <see langword="null"/>.</summary>
	public IReadOnlyList<PdfSheet>? Sheets { get; private set; }

	/// <summary>Gets the PDF whose pages were to be placed, or <see langword="null"/>.</summary>
	public byte[]? Document { get; private set; }

	/// <summary>Gets or sets what it fails to place pages with, or <see langword="null"/>.</summary>
	public Exception? Failure { get; set; }

	/// <inheritdoc/>
	public int Combine(IReadOnlyList<PrintContent> documents, Stream destination, PdfCombineOptions? options = null)
	{
		throw new NotSupportedException();
	}

	/// <inheritdoc/>
	public IRasterDocument Open(Stream content, PdfOpenOptions? options = null)
	{
		return this.rasterizer.Open(content, options);
	}

	/// <inheritdoc/>
	public void Compose(PrintContent document, IReadOnlyList<PdfSheet> sheets, Stream destination, PdfComposeOptions? options = null, CancellationToken cancellationToken = default)
	{
		using MemoryStream copy = new MemoryStream();
		document.Content.CopyTo(copy);
		this.Document = copy.ToArray();
		this.Sheets = sheets;

		if (this.Failure is not null)
		{
			throw this.Failure;
		}

		destination.Write(ComposingCombiner.Composed);
	}
}
