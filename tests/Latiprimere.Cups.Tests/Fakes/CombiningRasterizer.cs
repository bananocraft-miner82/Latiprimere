using Latiprimere.Rendering;

namespace Latiprimere.Cups.Tests.Fakes;

/// <summary>
/// A rasteriser that can combine PDFs, as PDFium's can, for tests that check it reaches the print system and never
/// call it.
/// </summary>
internal sealed class CombiningRasterizer : IPdfRasterizer, IPdfCombiner
{
	/// <inheritdoc/>
	public IRasterDocument Open(Stream content, PdfOpenOptions? options = null)
	{
		throw new NotSupportedException();
	}

	/// <inheritdoc/>
	public int Combine(IReadOnlyList<PrintContent> documents, Stream destination, PdfCombineOptions? options = null)
	{
		throw new NotSupportedException();
	}
}
