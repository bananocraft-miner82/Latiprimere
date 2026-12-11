using Latiprimere.Rendering;

namespace Latiprimere.Windows.Tests.Fakes;

/// <summary>
/// A document of A4 pages that renders plain white, but for a small mark in the middle of some, and records whether it
/// was disposed.
/// </summary>
internal sealed class FakeRasterDocument : IRasterDocument
{
	/// <summary>
	/// Initialises a new instance of the <see cref="FakeRasterDocument"/> class.
	/// </summary>
	/// <param name="pageCount">The number of pages.</param>
	public FakeRasterDocument(int pageCount)
	{
		this.PageCount = pageCount;
	}

	/// <summary>Gets the number of pages.</summary>
	public int PageCount { get; }

	/// <summary>Gets a value indicating whether the document has been disposed.</summary>
	public bool IsDisposed { get; private set; }

	/// <summary>Gets the zero-based pages with a small red mark in the middle.</summary>
	public IReadOnlySet<int> RedPages { get; init; } = new HashSet<int>();

	/// <summary>Gets the zero-based pages with a small grey mark in the middle, its red, green and blue a little
	/// apart, as an image's greys may be.</summary>
	public IReadOnlySet<int> GreyPages { get; init; } = new HashSet<int>();

	/// <summary>Gets every page's size: A4 portrait unless set.</summary>
	public PageSize Size { get; init; } = new PageSize(595, 842);

	/// <summary>Gets every band rendered, in order.</summary>
	public List<RasterBand> Bands { get; } = [];

	/// <summary>Returns <see cref="Size"/> for every page.</summary>
	/// <param name="pageIndex">Not used.</param>
	/// <returns>The page size.</returns>
	public PageSize GetPageSize(int pageIndex)
	{
		return this.Size;
	}

	/// <summary>Fills the band with white, with the page's mark, if it has one, as 32-bit pixels.</summary>
	/// <param name="pageIndex">The page.</param>
	/// <param name="band">The band.</param>
	/// <param name="pixels">The pixels to fill.</param>
	/// <param name="options">Not used.</param>
	public void RenderBand(int pageIndex, RasterBand band, Span<byte> pixels, RasterRenderOptions? options = null)
	{
		this.Bands.Add(band);
		pixels[..(int)band.ByteCount].Fill(byte.MaxValue);

		(byte Blue, byte Green, byte Red)? mark = this.RedPages.Contains(pageIndex)
			? ((byte)0, (byte)0, (byte)255)
			: this.GreyPages.Contains(pageIndex) ? ((byte)130, (byte)126, (byte)120) : null;

		if (mark is not { } colour || band.PixelFormat != RasterPixelFormat.Bgra32)
		{
			return;
		}

		// Two pixels square, in the middle of the page
		for (int y = band.PageHeight / 2; y < (band.PageHeight / 2) + 2; y++)
		{
			if (y < band.Top || y >= band.Top + band.Height)
			{
				continue;
			}

			for (int x = band.PageWidth / 2; x < (band.PageWidth / 2) + 2; x++)
			{
				int offset = ((y - band.Top) * band.Stride) + (x * 4);
				pixels[offset] = colour.Blue;
				pixels[offset + 1] = colour.Green;
				pixels[offset + 2] = colour.Red;
			}
		}
	}

	/// <summary>Marks the document as disposed.</summary>
	public void Dispose()
	{
		this.IsDisposed = true;
	}
}
