namespace Latiprimere.Ipp.Documents;

/// <summary>
/// What a PDF names each of the standard 14 fonts, and how their text is encoded (ISO 32000-1, 9.6.2.2 and annex D).
/// </summary>
internal static class PdfStandardFonts
{
	/// <summary>
	/// Gets a font's PostScript name, its <c>/BaseFont</c>.
	/// </summary>
	/// <param name="font">The font.</param>
	/// <returns>Its name, such as <c>Helvetica-Bold</c>.</returns>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="font"/> isn't one of the 14.</exception>
	internal static string GetBaseFont(PdfStandardFont font)
	{
		return font switch
		{
			PdfStandardFont.Courier              => "Courier",
			PdfStandardFont.CourierBold          => "Courier-Bold",
			PdfStandardFont.CourierOblique       => "Courier-Oblique",
			PdfStandardFont.CourierBoldOblique   => "Courier-BoldOblique",
			PdfStandardFont.Helvetica            => "Helvetica",
			PdfStandardFont.HelveticaBold        => "Helvetica-Bold",
			PdfStandardFont.HelveticaOblique     => "Helvetica-Oblique",
			PdfStandardFont.HelveticaBoldOblique => "Helvetica-BoldOblique",
			PdfStandardFont.TimesRoman           => "Times-Roman",
			PdfStandardFont.TimesBold            => "Times-Bold",
			PdfStandardFont.TimesItalic          => "Times-Italic",
			PdfStandardFont.TimesBoldItalic      => "Times-BoldItalic",
			PdfStandardFont.Symbol               => "Symbol",
			PdfStandardFont.ZapfDingbats         => "ZapfDingbats",
			_                                    => throw new ArgumentOutOfRangeException(nameof(font), font, null),
		};
	}

	/// <summary>
	/// Gets whether a font's text is in <c>WinAnsiEncoding</c>, which <see cref="PdfWinAnsiEncoding"/> writes. Symbol
	/// and ZapfDingbats have encodings of their own, built in, which their dictionaries don't name.
	/// </summary>
	/// <param name="font">The font.</param>
	/// <returns>Whether it is.</returns>
	internal static bool UsesWinAnsiEncoding(PdfStandardFont font)
	{
		return font is not (PdfStandardFont.Symbol or PdfStandardFont.ZapfDingbats);
	}
}
