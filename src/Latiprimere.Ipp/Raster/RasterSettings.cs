using Latiprimere.Ipp.Documents;

namespace Latiprimere.Ipp.Raster;

/// <summary>
/// How to turn a document into raster pages for a printer (ADR 0034).
/// </summary>
internal sealed record RasterSettings
{
	/// <summary>The default limit on the memory one rendered band takes: 16 MiB.</summary>
	internal const long DefaultMaxBandBytes = 16L * 1024 * 1024;

	private int? dpiDown; // Backs DpiDown; null for the same as Dpi

	/// <summary>Gets the format to write.</summary>
	public required RasterFormat Format { get; init; }

	/// <summary>Gets the colour space of the pixels.</summary>
	public required RasterColorSpace ColorSpace { get; init; }

	/// <summary>Gets the resolution across the page, in dots per inch; and down it too, unless
	/// <see cref="DpiDown"/> says otherwise.</summary>
	public required int Dpi { get; init; }

	/// <summary>Gets the resolution down the page, in lines per inch: <see cref="Dpi"/> unless set, as it is only for
	/// PWG raster to a printer whose resolution differs each way, such as 600 by 1200.</summary>
	public int DpiDown
	{
		get
		{
			return this.dpiDown ?? this.Dpi;
		}

		init
		{
			this.dpiDown = value;
		}
	}

	/// <summary>Gets the paper: each page is its whole size, with the document's page fitted inside.</summary>
	public required MediaSize Media { get; init; }

	/// <summary>Gets one- or two-sided printing; <see cref="DuplexMode.PrinterDefault"/> is written as
	/// one-sided.</summary>
	public DuplexMode Duplex { get; init; } = DuplexMode.OneSided;

	/// <summary>Gets how the printer wants the back of each two-sided sheet.</summary>
	public RasterBackSide BackSide { get; init; } = RasterBackSide.Normal;

	/// <summary>Gets the orientation: <see cref="PageOrientation.PrinterDefault"/> follows each page's own
	/// shape.</summary>
	public PageOrientation Orientation { get; init; } = PageOrientation.PrinterDefault;

	/// <summary>Gets a value indicating whether pages are black and white only, as <see cref="ColorMode.BiLevel"/>
	/// asks: rendered without smoothing, and each pixel made black or white at half grey rather than dithered
	/// (ADR 0067).</summary>
	public bool IsBiLevel { get; init; }

	/// <summary>Gets the IPP <c>print-quality</c> to put in the page headers, 3 to 5, or 0 for the printer's
	/// default.</summary>
	public int PrintQuality { get; init; }

	/// <summary>Gets the pages to render, counted from 1; empty for every page (ADR 0056).</summary>
	public IReadOnlyList<PageRange> PageRanges { get; init; } = Array.Empty<PageRange>();

	/// <summary>Gets the pages placed on each side of a sheet, 1 by default; above 1, the pages chosen are placed
	/// on sheets as they are rendered (ADR 0083).</summary>
	public int PagesPerSheet { get; init; } = 1;

	/// <summary>
	/// Gets a value indicating whether the pages are laid out as a booklet, two to a side (ADR 0084).
	/// </summary>
	public bool Booklet { get; init; }

	/// <summary>Gets the most memory one rendered band may take; a page is rendered in as many bands as that
	/// needs.</summary>
	public long MaxBandBytes { get; init; } = RasterSettings.DefaultMaxBandBytes;

	/// <summary>Gets the lines in each strip of a PCLm page, from the printer's <c>pclm-strip-height-preferred</c>.
	/// Defaults to 16, Mopria's own default.</summary>
	public int PclmStripHeight { get; init; } = 16;

	/// <summary>Gets how each strip of a PCLm page is compressed: Flate or run-length, as the printer prefers.
	/// Defaults to Flate.</summary>
	public PdfStreamEncoding PclmCompression { get; init; } = PdfStreamEncoding.Flate;
}
