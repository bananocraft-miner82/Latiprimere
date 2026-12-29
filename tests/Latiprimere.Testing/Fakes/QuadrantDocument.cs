using Latiprimere.Rendering;

namespace Latiprimere.Testing.Fakes;

/// <summary>
/// A document whose pages are four quadrants, black, red, green and white, from top left, so where a page lands and
/// which way it is turned can be read from a few pixels.
/// </summary>
public sealed class QuadrantDocument : IRasterDocument
{
	/// <summary>The grey of the black quadrant.</summary>
	public const int Black = 0;

	/// <summary>The grey of the red quadrant, by the rasteriser's weights.</summary>
	public const int Red = 77;

	/// <summary>The grey of the green quadrant.</summary>
	public const int Green = 149;

	/// <summary>The grey of the white quadrant.</summary>
	public const int White = 255;

	private readonly PageSize[] pages; // Each page's size

	/// <summary>
	/// Initialises a new instance of the <see cref="QuadrantDocument"/> class.
	/// </summary>
	/// <param name="pages">Each page's size.</param>
	public QuadrantDocument(params PageSize[] pages)
	{
		this.pages = pages;
	}

	/// <summary>Gets the bands asked for.</summary>
	public List<RasterBand> Bands { get; } = [];

	/// <summary>Gets the options each band was rendered with.</summary>
	public List<RasterRenderOptions?> RenderOptions { get; } = [];

	/// <summary>Gets or sets a value indicating whether rendering without smoothing is refused, as a rasteriser that
	/// can't turn it off would.</summary>
	public bool RefusesSharpEdges { get; set; }

	/// <summary>Gets a value indicating whether the document has been disposed.</summary>
	public bool IsDisposed { get; private set; }

	/// <summary>Gets or sets what is told, on the drawing thread, before a band is rendered, or <see langword="null"/>;
	/// it can wait, or throw.</summary>
	public Action<int>? Rendering { get; set; }

	/// <summary>Gets or sets what is told each time a page's size is read, or <see langword="null"/>.</summary>
	public Action<int>? PageSizeRead { get; set; }

	/// <summary>Gets how many times a page's size has been read.</summary>
	public int PageSizeReads { get; private set; }

	/// <inheritdoc/>
	public int PageCount
	{
		get
		{
			return this.pages.Length;
		}
	}

	/// <inheritdoc/>
	public PageSize GetPageSize(int pageIndex)
	{
		this.PageSizeReads++;
		this.PageSizeRead?.Invoke(pageIndex);

		return this.pages[pageIndex];
	}

	/// <inheritdoc/>
	public void RenderBand(int pageIndex, RasterBand band, Span<byte> pixels, RasterRenderOptions? options = null)
	{
		this.Rendering?.Invoke(pageIndex);

		if (this.RefusesSharpEdges && options is { SmoothText: false })
		{
			throw new NotSupportedException();
		}

		this.Bands.Add(band);
		this.RenderOptions.Add(options);

		// The unturned page's size in pixels
		bool quarter = band.Rotation is RasterRotation.Clockwise90 or RasterRotation.Counterclockwise90;
		int sourceWidth = quarter ? band.PageHeight : band.PageWidth;
		int sourceHeight = quarter ? band.PageWidth : band.PageHeight;

		for (int row = 0; row < band.Height; row++)
		{
			int y = band.Top + row;

			for (int x = 0; x < band.PageWidth; x++)
			{
				// Where this output pixel comes from on the unturned page
				(int sx, int sy) = band.Rotation switch
				{
					RasterRotation.Counterclockwise90 => (sourceWidth - 1 - y, x),
					RasterRotation.Clockwise90        => (y, sourceHeight - 1 - x),
					RasterRotation.Half               => (sourceWidth - 1 - x, sourceHeight - 1 - y),
					_                                 => (x, y)
				};

				bool right = sx * 2 >= sourceWidth;
				bool bottom = sy * 2 >= sourceHeight;

				(byte r, byte g, byte b) = (right, bottom) switch
				{
					(false, false) => ((byte)0, (byte)0, (byte)0),
					(true, false)  => ((byte)255, (byte)0, (byte)0),
					(false, true)  => ((byte)0, (byte)255, (byte)0),
					_              => ((byte)255, (byte)255, (byte)255)
				};

				if (band.PixelFormat == RasterPixelFormat.Gray8)
				{
					pixels[(row * band.Stride) + x] = (byte)(((77 * r) + (150 * g) + (29 * b) + 128) >> 8);

					continue;
				}

				int offset = (row * band.Stride) + (x * band.BytesPerPixel);
				pixels[offset] = b;
				pixels[offset + 1] = g;
				pixels[offset + 2] = r;
				pixels[offset + 3] = 0xFF;
			}
		}
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		this.IsDisposed = true;
	}
}
