using Latiprimere.Rendering;

namespace Latiprimere.Ipp.Raster;

/// <summary>
/// Renders pages that are black and white only, as <see cref="ColorMode.BiLevel"/> asks (ADR 0067): without
/// smoothing, which would turn edges grey, then each pixel made black or white at half grey rather than dithered, so
/// text, lines and barcodes keep sharp edges. One is made for each job, as it remembers a rasteriser that can't turn
/// smoothing off.
/// </summary>
internal sealed class BiLevelRendering
{
	/// <summary>The grey, or luma, below which a pixel is black.</summary>
	internal const byte HalfGrey = 0x80;

	/// <summary>How pages that are black and white only are rendered: without smoothing.</summary>
	internal static readonly RasterRenderOptions SharpEdges = new RasterRenderOptions
	{
		SmoothText   = false,
		SmoothLines  = false,
		SmoothImages = false
	};

	private const byte White = 0xFF;      // White in grey and in each colour channel
	private const int BytesPerColour = 4; // Blue, green, red and unused

	private readonly bool isBiLevel;     // Whether the job is black and white only
	private bool canTurnOffSmoothing = true; // Cleared once the rasteriser says it can't

	/// <summary>
	/// Initialises a new instance of the <see cref="BiLevelRendering"/> class.
	/// </summary>
	/// <param name="isBiLevel">Whether the job is black and white only; otherwise bands are rendered and left as
	/// they are.</param>
	internal BiLevelRendering(bool isBiLevel)
	{
		this.isBiLevel = isBiLevel;
	}

	/// <summary>
	/// Gets a value indicating whether bands are rendered with smoothing off: the job is black and white only, and the
	/// rasteriser hasn't said it can't.
	/// </summary>
	internal bool IsSharp
	{
		get
		{
			return this.isBiLevel && this.canTurnOffSmoothing;
		}
	}

	/// <summary>
	/// Renders a band, with smoothing off for a job that is black and white only, then makes each of its pixels black
	/// or white. A rasteriser that can't turn smoothing off says so with <see cref="NotSupportedException"/>, as
	/// <see cref="RasterRenderOptions"/> asks; the band, and the rest of the job, are then rendered smoothed and
	/// still made black and white.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="pageIndex">The zero-based page index.</param>
	/// <param name="band">The band.</param>
	/// <param name="pixels">Where its pixels go.</param>
	internal void RenderBand(IRasterDocument document, int pageIndex, RasterBand band, Span<byte> pixels)
	{
		ArgumentNullException.ThrowIfNull(document);

		if (this.IsSharp)
		{
			try
			{
				document.RenderBand(pageIndex, band, pixels, BiLevelRendering.SharpEdges);
			}
			catch (NotSupportedException)
			{
				// Rendered with the defaults instead; a failure for any other reason fails again here
				document.RenderBand(pageIndex, band, pixels);
				this.canTurnOffSmoothing = false;
			}
		}
		else
		{
			document.RenderBand(pageIndex, band, pixels);
		}

		if (this.isBiLevel)
		{
			for (int row = 0; row < band.Height; row++)
			{
				BiLevelRendering.Threshold(pixels.Slice(row * band.Stride, band.PageWidth * band.BytesPerPixel), band.PixelFormat);
			}
		}
	}

	/// <summary>
	/// Makes each pixel of a line black or white at half grey: no dithering. Colour pixels go by their luma, with
	/// Latiprimere's weights, and become black or white in all three channels. A grey line made so converts to 1-bit
	/// black exactly, as the dither matrix's thresholds all lie between black and white.
	/// </summary>
	/// <param name="line">The line's pixels.</param>
	/// <param name="pixelFormat">How they are laid out.</param>
	internal static void Threshold(Span<byte> line, RasterPixelFormat pixelFormat)
	{
		if (pixelFormat == RasterPixelFormat.Gray8)
		{
			for (int x = 0; x < line.Length; x++)
			{
				line[x] = line[x] < BiLevelRendering.HalfGrey ? (byte)0 : BiLevelRendering.White;
			}

			return;
		}

		for (int x = 0; x + BiLevelRendering.BytesPerColour <= line.Length; x += BiLevelRendering.BytesPerColour)
		{
			int luma = ((29 * line[x]) + (150 * line[x + 1]) + (77 * line[x + 2]) + 128) >> 8;
			byte value = luma < BiLevelRendering.HalfGrey ? (byte)0 : BiLevelRendering.White;
			line[x] = value;
			line[x + 1] = value;
			line[x + 2] = value;
		}
	}
}
