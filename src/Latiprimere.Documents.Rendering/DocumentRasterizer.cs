using Latiprimere.Documents.Commands;
using Latiprimere.Documents.Layout;
using Latiprimere.Documents.Rendering.Resources;
using Latiprimere.Rendering;

namespace Latiprimere.Documents.Rendering;

/// <summary>
/// Renders a document's pages as black dots at a printer's resolution (ADR 0090, D2 and D3): laid out for its dots,
/// written as a PDF whose lines, areas and barcodes are on them, then rendered with nothing smoothed but its images.
/// </summary>
internal static class DocumentRasterizer
{
	/// <summary>The most dots a page may have: as many as a <see cref="MonochromeImage"/> may.</summary>
	private const long MaxDots = 64_000_000;

	/// <summary>About how many dots are rendered at once, a byte each.</summary>
	private const int BandDots = 4_000_000;

	/// <summary>The rows the dither repeats after, which each band is a multiple of, so it carries on across them.</summary>
	private const int DitherRows = 8;

	/// <summary>
	/// How the PDF is rendered. Text and lines aren't smoothed, as a smoothed edge is grey, which a printer of black dots
	/// can't print; images are, as they're made smaller, so no thin line of theirs is skipped.
	/// </summary>
	private static readonly RasterRenderOptions Sharp = new RasterRenderOptions { SmoothText = false, SmoothLines = false };

	/// <summary>
	/// Lays a document out for a printer's dots.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="dpi">The printer's resolution, in dots an inch.</param>
	/// <returns>Its pages.</returns>
	/// <exception cref="ArgumentException">An element is out of range, or text can't be printed.</exception>
	/// <exception cref="ArgumentOutOfRangeException">A page would have more than 64 million dots.</exception>
	/// <exception cref="DocumentLayoutException">Something can't be placed on any page, or a barcode's modules would be
	/// less than a dot wide.</exception>
	internal static DotLayout LayOut(Document document, int dpi)
	{
		document.Validate();

		double dot = 72.0 / dpi;
		DotSnapper snapper = new DotSnapper(dot);
		int width = DocumentRasterizer.ToDots(document.Page.Width.Points, dot);
		List<int> heights = [];
		List<PageLayout> pages = [];

		foreach (PageLayout page in DocumentPaginator.Paginate(document, marksElements: false, dot))
		{
			int height = DocumentRasterizer.ToDots(page.Height, dot);

			if ((long)width * height > DocumentRasterizer.MaxDots)
			{
				throw new ArgumentOutOfRangeException(nameof(dpi), dpi, ExceptionMessages.FormatPageTooManyDots(dpi, width, height, DocumentRasterizer.MaxDots));
			}

			heights.Add(height);
			pages.Add(snapper.Snap(page) with { Height = height * dot });
		}

		return new DotLayout(document, dot, width, heights, pages);
	}

	/// <summary>
	/// Renders a document's pages, one at a time as they're asked for.
	/// </summary>
	/// <param name="layout">The document, laid out.</param>
	/// <param name="rasterizer">Renders its PDF.</param>
	/// <param name="rotation">How far each page is turned.</param>
	/// <param name="options">How its images become dots.</param>
	/// <returns>Each page, all of it, a pixel for each dot.</returns>
	/// <exception cref="PrintException">The rasteriser couldn't render a page.</exception>
	internal static IEnumerable<MonochromeImage> Render(DotLayout layout, IPdfRasterizer rasterizer, RasterRotation rotation, DocumentRasterOptions options)
	{
		using MemoryStream pdf = new MemoryStream();
		DocumentRenderer.Write(layout.Document, layout.Pages, layout.Width * layout.Dot, pdf);
		pdf.Position = 0;

		using IRasterDocument raster = rasterizer.Open(pdf);
		bool isSideways = rotation is RasterRotation.Clockwise90 or RasterRotation.Counterclockwise90;

		for (int page = 0; page < layout.Pages.Count; page++)
		{
			int height = layout.Heights[page];

			yield return DocumentRasterizer.RenderPage(raster, page, isSideways ? height : layout.Width, isSideways ? layout.Width : height, rotation, options);
		}
	}

	/// <summary>
	/// Renders a page, a band at a time, so only its dots are held whole, an eighth of a byte each.
	/// </summary>
	private static MonochromeImage RenderPage(IRasterDocument raster, int page, int width, int height, RasterRotation rotation, DocumentRasterOptions options)
	{
		int bandRows = Math.Max(1, DocumentRasterizer.BandDots / width / DocumentRasterizer.DitherRows) * DocumentRasterizer.DitherRows;
		int bytesPerRow = (width + 7) / 8;
		byte[] rows = new byte[(long)bytesPerRow * height];
		byte[] grey = new byte[(long)width * Math.Min(bandRows, height)];
		MonochromeImageOptions conversion = new MonochromeImageOptions { Conversion = options.ImageConversion };

		for (int top = 0; top < height; top += bandRows)
		{
			int count = Math.Min(bandRows, height - top);
			RasterBand band = RasterBand.Create(width, height, top, count, RasterPixelFormat.Gray8) with { Rotation = rotation };
			raster.RenderBand(page, band, grey, DocumentRasterizer.Sharp);

			// Everything but the images is black or white already, which neither conversion changes
			MonochromeImage dots = MonochromeImage.FromGray(grey, width, count, conversion);

			for (int row = 0; row < count; row++)
			{
				dots.GetRow(row).CopyTo(rows.AsSpan((top + row) * bytesPerRow));
			}
		}

		return MonochromeImage.FromPackedRows(rows, width, height);
	}

	/// <summary>
	/// Rounds a side of a page to whole dots, at least one.
	/// </summary>
	private static int ToDots(double points, double dot)
	{
		return (int)Math.Clamp(Math.Round(points / dot, MidpointRounding.AwayFromZero), 1, int.MaxValue);
	}
}
