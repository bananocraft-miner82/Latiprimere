using Latiprimere.Rendering;

namespace Latiprimere.Windows.Tests.Fakes;

/// <summary>
/// A document of A4 pages that can draw itself onto a device context, as a PDFium document can, recording each page
/// it was asked to draw and where, but drawing nothing. Its pixels are <see cref="FakeRasterDocument"/>'s, for the
/// colour check of an auto job.
/// </summary>
internal sealed class FakeDrawingDocument : IRasterDocument, IPdfPageDrawer
{
	private readonly FakeRasterDocument pixels; // Renders the pages' pixels

	/// <summary>
	/// Initialises a new instance of the <see cref="FakeDrawingDocument"/> class.
	/// </summary>
	/// <param name="pageCount">The number of pages.</param>
	public FakeDrawingDocument(int pageCount)
	{
		this.pixels = new FakeRasterDocument(pageCount);
	}

	/// <summary>Gets the number of pages.</summary>
	public int PageCount
	{
		get
		{
			return this.pixels.PageCount;
		}
	}

	/// <summary>Gets every page drawn, in order, with its rectangle, turn and whether it was drawn in grey.</summary>
	public List<(int PageIndex, int X, int Y, int Width, int Height, RasterRotation Rotation, bool Grayscale)> Drawn { get; } = [];

	/// <summary>Gets every band rendered, in order: only an auto job's colour check renders any.</summary>
	public IReadOnlyList<RasterBand> Bands
	{
		get
		{
			return this.pixels.Bands;
		}
	}

	/// <summary>Returns A4 portrait for every page.</summary>
	/// <param name="pageIndex">The page.</param>
	/// <returns>The page size.</returns>
	public PageSize GetPageSize(int pageIndex)
	{
		return this.pixels.GetPageSize(pageIndex);
	}

	/// <summary>Renders white pixels, as <see cref="FakeRasterDocument"/> does.</summary>
	/// <param name="pageIndex">The page.</param>
	/// <param name="band">The band.</param>
	/// <param name="pixels">The pixels to fill.</param>
	/// <param name="options">Not used.</param>
	public void RenderBand(int pageIndex, RasterBand band, Span<byte> pixels, RasterRenderOptions? options = null)
	{
		this.pixels.RenderBand(pageIndex, band, pixels, options);
	}

	/// <summary>Records the page and where it would go.</summary>
	/// <param name="pageIndex">The page.</param>
	/// <param name="deviceContext">The device context.</param>
	/// <param name="x">The left.</param>
	/// <param name="y">The top.</param>
	/// <param name="width">The width.</param>
	/// <param name="height">The height.</param>
	/// <param name="rotation">The turn.</param>
	/// <param name="grayscale">Whether in grey.</param>
	public void DrawPage(int pageIndex, nint deviceContext, int x, int y, int width, int height, RasterRotation rotation, bool grayscale)
	{
		this.Drawn.Add((pageIndex, x, y, width, height, rotation, grayscale));
	}

	/// <summary>Disposes the pixels' document.</summary>
	public void Dispose()
	{
		this.pixels.Dispose();
	}
}
