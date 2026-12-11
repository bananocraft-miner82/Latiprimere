using Latiprimere.Rendering;

namespace Latiprimere.Windows.Gdi;

/// <summary>
/// Checks whether a page has colour, for a job in <see cref="ColorMode.Auto"/>: Latiprimere prints each page in
/// colour or monochrome as its content needs, as an IPP printer does for <c>auto</c> (ADR 0067).
/// </summary>
internal static class PageColorCheck
{
	/// <summary>The resolution a page is checked at: coarse, and quick, but fine enough to see a coloured line.</summary>
	internal const int CheckDpi = 50;

	/// <summary>The most pixels a page is checked at along its longer side, so a page of any size takes at most about
	/// 4 MB to check, well inside the memory a band of the page takes as it is printed.</summary>
	internal const int MaxSide = 1000;

	/// <summary>How far apart a pixel's red, green and blue may be and still be grey, allowing for images whose greys
	/// aren't quite neutral.</summary>
	internal const int Tolerance = 12;

	/// <summary>
	/// Renders a page at <see cref="CheckDpi"/>, or smaller for a page larger than <see cref="MaxSide"/> pixels at that,
	/// and looks for colour.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="pageIndex">The zero-based page index.</param>
	/// <returns>Whether any pixel is coloured rather than grey.</returns>
	internal static bool HasColor(IRasterDocument document, int pageIndex)
	{
		ArgumentNullException.ThrowIfNull(document);

		PageSize size = document.GetPageSize(pageIndex);
		double longer = Math.Max(1, Math.Max(size.WidthPoints, size.HeightPoints));
		double scale = Math.Min(PageColorCheck.CheckDpi / PageSize.PointsPerInch, PageColorCheck.MaxSide / longer);
		int width = Math.Clamp((int)Math.Ceiling(size.WidthPoints * scale), 1, PageColorCheck.MaxSide);
		int height = Math.Clamp((int)Math.Ceiling(size.HeightPoints * scale), 1, PageColorCheck.MaxSide);
		RasterBand band = RasterBand.Create(width, height, 0, height, RasterPixelFormat.Bgra32);
		byte[] pixels = new byte[band.ByteCount];

		document.RenderBand(pageIndex, band, pixels);

		return PageColorCheck.HasColor(pixels, band);
	}

	/// <summary>
	/// Looks for colour in rendered pixels.
	/// </summary>
	/// <param name="pixels">The pixels: four bytes each, blue, green, red and unused.</param>
	/// <param name="band">Their size and stride.</param>
	/// <returns>Whether any pixel's red, green and blue differ by more than <see cref="Tolerance"/>.</returns>
	internal static bool HasColor(ReadOnlySpan<byte> pixels, RasterBand band)
	{
		for (int row = 0; row < band.Height; row++)
		{
			ReadOnlySpan<byte> line = pixels.Slice(row * band.Stride, band.PageWidth * 4);

			for (int x = 0; x < line.Length; x += 4)
			{
				int blue = line[x];
				int green = line[x + 1];
				int red = line[x + 2];
				int spread = Math.Max(red, Math.Max(green, blue)) - Math.Min(red, Math.Min(green, blue));

				if (spread > PageColorCheck.Tolerance)
				{
					return true;
				}
			}
		}

		return false;
	}
}
