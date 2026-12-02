using Latiprimere.Rendering;

namespace Latiprimere.Demo.Tests.Fakes;

/// <summary>
/// A rasteriser whose documents have the pages the test sets, render them as mid grey, and record what they are asked.
/// </summary>
internal sealed class FakeRasterizer : IPdfRasterizer, IRasterDocument
{
	/// <summary>The grey every pixel is rendered.</summary>
	public const byte Grey = 128;

	/// <summary>Gets or sets the pages' sizes, in points.</summary>
	public List<PageSize> Pages { get; set; } = [new PageSize(595, 842), new PageSize(842, 595)];

	/// <summary>Gets or sets an exception opening throws, such as a wrong password, or null.</summary>
	public Exception? OpenFailure { get; set; }

	/// <summary>Gets the options each document was opened with.</summary>
	public List<PdfOpenOptions?> Opened { get; } = [];

	/// <summary>Gets each page rendered, with its band and options.</summary>
	public List<(int Page, RasterBand Band, RasterRenderOptions? Options)> Rendered { get; } = [];

	/// <inheritdoc/>
	public int PageCount
	{
		get
		{
			return this.Pages.Count;
		}
	}

	/// <inheritdoc/>
	public IRasterDocument Open(Stream content, PdfOpenOptions? options = null)
	{
		this.Opened.Add(options);

		if (this.OpenFailure != null)
		{
			throw this.OpenFailure;
		}

		return this;
	}

	/// <inheritdoc/>
	public PageSize GetPageSize(int pageIndex)
	{
		return this.Pages[pageIndex];
	}

	/// <inheritdoc/>
	public void RenderBand(int pageIndex, RasterBand band, Span<byte> pixels, RasterRenderOptions? options = null)
	{
		this.Rendered.Add((pageIndex, band, options));
		pixels[..(int)band.ByteCount].Fill(FakeRasterizer.Grey);
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		// The document is the rasteriser itself, which outlives it
	}
}
