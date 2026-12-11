namespace Latiprimere.Ipp.Documents;

/// <summary>
/// Decodes a PNG's pixels into 8-bit grey or colour rows, with transparency laid over white (PNG specification,
/// third edition, 7 to 9): every colour type and bit depth, the five row filters, and Adam7 interlacing.
/// </summary>
/// <remarks>
/// <para>
/// Rows are decoded one at a time and written as they are, so an image that isn't interlaced is never held whole.
/// An interlaced image arrives in seven passes over the whole image, so it is put together in memory first.
/// </para>
/// <para>
/// An opaque PNG of 8-bit grey or colour that isn't interlaced isn't decoded at all: its image data goes into the
/// PDF as it is, as PDF's Flate filter with the PNG predictors reads PNG's own filtered rows (ISO 32000-1, 7.4.4.4).
/// </para>
/// </remarks>
internal static class PngDecoder
{
	/// <summary>
	/// Reads a PNG, ready to place on a page.
	/// </summary>
	/// <param name="data">The whole PNG file.</param>
	/// <returns>The image. Its samples are decoded as the PDF writer asks for them.</returns>
	/// <exception cref="PrintException">It isn't a PNG, is damaged, or is too large.</exception>
	public static PageImage Read(byte[] data)
	{
		PngHeader png = PngReader.Read(data);
		PdfColorSpace colorSpace = png.IsGrey ? PdfColorSpace.Gray : PdfColorSpace.Rgb;
		bool passesThrough = PngDecoder.CanPassThrough(png);

		// Image data that goes into the PDF as it is would otherwise be damaged at the printer, not here
		if (passesThrough)
		{
			PngRows.EnsureDataCompleteOrThrow(png);
		}

		PdfImage image = passesThrough
			? new PdfImage
			{
				Width            = png.Width,
				Height           = png.Height,
				ColorSpace       = colorSpace,
				Encoding         = PdfStreamEncoding.None,
				Filter           = "FlateDecode",
				DecodeParameters = FormattableString.Invariant($"<< /Predictor 15 /Colors {png.Channels} /BitsPerComponent 8 /Columns {png.Width} >>"),
				WriteData        = stream => new PngImageDataStream(png).CopyTo(stream)
			}
			: new PdfImage
			{
				Width      = png.Width,
				Height     = png.Height,
				ColorSpace = colorSpace,
				WriteData  = stream => PngRows.WriteRows(png, stream)
			};

		return new PageImage
		{
			Width       = png.Width,
			Height      = png.Height,
			DpiX        = png.DpiX,
			DpiY        = png.DpiY,
			Orientation = png.Orientation,
			Image       = image
		};
	}

	/// <summary>
	/// Checks whether a PNG's image data can go into a PDF as it is: 8-bit grey or colour, opaque, not interlaced.
	/// </summary>
	/// <param name="png">The PNG.</param>
	/// <returns>Whether it can.</returns>
	internal static bool CanPassThrough(PngHeader png)
	{
		ArgumentNullException.ThrowIfNull(png);

		return !png.Interlaced && png.BitDepth == 8 && png.ColorType is 0 or 2 && png.Transparency is null;
	}
}
