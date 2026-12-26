using Latiprimere.Rendering;
using Latiprimere.Rendering.Pdfium;

namespace Latiprimere.Documents.Rendering.Tests;

/// <summary>
/// PDFium, keeping count of what it rendered: the bands asked for, and the pixels neither black nor white.
/// </summary>
internal sealed class RecordingRasterizer : IPdfRasterizer
{
	/// <summary>Gets the bands rendered, in order.</summary>
	public List<RasterBand> Bands { get; } = [];

	/// <summary>Gets how many pixels rendered were neither black nor white.</summary>
	public int GreyPixels { get; private set; }

	/// <summary>Gets how many documents are open.</summary>
	public int Open { get; private set; }

	/// <inheritdoc/>
	IRasterDocument IPdfRasterizer.Open(Stream content, PdfOpenOptions? options)
	{
		this.Open++;

		return new RecordingDocument(this, new PdfiumRasterizer().Open(content, options));
	}

	/// <summary>
	/// A document opened in PDFium.
	/// </summary>
	private sealed class RecordingDocument(RecordingRasterizer owner, IRasterDocument inner) : IRasterDocument
	{
		/// <inheritdoc/>
		public int PageCount
		{
			get
			{
				return inner.PageCount;
			}
		}

		/// <inheritdoc/>
		public PageSize GetPageSize(int pageIndex)
		{
			return inner.GetPageSize(pageIndex);
		}

		/// <inheritdoc/>
		public void RenderBand(int pageIndex, RasterBand band, Span<byte> pixels, RasterRenderOptions? options = null)
		{
			inner.RenderBand(pageIndex, band, pixels, options);
			owner.Bands.Add(band);

			foreach (byte pixel in pixels[..(int)band.ByteCount])
			{
				owner.GreyPixels += pixel is 0 or 255 ? 0 : 1;
			}
		}

		/// <inheritdoc/>
		public void Dispose()
		{
			inner.Dispose();
			owner.Open--;
		}
	}
}
