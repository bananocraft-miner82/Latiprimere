namespace Latiprimere.Documents.Fonts;

/// <summary>
/// Finds the font a style's text is set in: its family's face for bold and italic (ADR 0078, D3).
/// </summary>
internal static class DocumentFonts
{
	/// <summary>
	/// Finds a style's font.
	/// </summary>
	/// <param name="style">The style.</param>
	/// <returns>The font.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="style"/> is <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException">The style's family isn't one this package has.</exception>
	internal static IDocumentFont Resolve(TextStyle style)
	{
		ArgumentNullException.ThrowIfNull(style);

		FontFamily family = style.Family;

		if (family == FontFamily.Symbol)
		{
			return StandardFontData.Symbol;
		}

		if (family == FontFamily.ZapfDingbats)
		{
			return StandardFontData.ZapfDingbats;
		}

		StandardFontMetrics[] faces = family == FontFamily.Helvetica ? DocumentFonts.Helvetica
			: family == FontFamily.Times ? DocumentFonts.Times
			: family == FontFamily.Courier ? DocumentFonts.Courier
			: throw new ArgumentException(null, nameof(style));

		return faces[(style.IsBold ? 1 : 0) + (style.IsItalic ? 2 : 0)];
	}

	/// <summary>Gets Helvetica's faces: regular, bold, oblique, bold oblique.</summary>
	private static StandardFontMetrics[] Helvetica { get; } =
	[
		StandardFontData.Helvetica, StandardFontData.HelveticaBold, StandardFontData.HelveticaOblique, StandardFontData.HelveticaBoldOblique
	];

	/// <summary>Gets Times's faces: roman, bold, italic, bold italic.</summary>
	private static StandardFontMetrics[] Times { get; } =
	[
		StandardFontData.TimesRoman, StandardFontData.TimesBold, StandardFontData.TimesItalic, StandardFontData.TimesBoldItalic
	];

	/// <summary>Gets Courier's faces: regular, bold, oblique, bold oblique.</summary>
	private static StandardFontMetrics[] Courier { get; } =
	[
		StandardFontData.Courier, StandardFontData.CourierBold, StandardFontData.CourierOblique, StandardFontData.CourierBoldOblique
	];
}
