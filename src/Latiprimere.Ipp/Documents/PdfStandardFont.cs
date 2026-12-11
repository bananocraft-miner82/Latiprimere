namespace Latiprimere.Ipp.Documents;

/// <summary>
/// The 14 standard fonts every PDF reader has, which a PDF can use without embedding them (ISO 32000-1, 9.6.2.2).
/// </summary>
internal enum PdfStandardFont
{
	/// <summary>Courier.</summary>
	Courier,

	/// <summary>Courier bold.</summary>
	CourierBold,

	/// <summary>Courier oblique.</summary>
	CourierOblique,

	/// <summary>Courier bold oblique.</summary>
	CourierBoldOblique,

	/// <summary>Helvetica.</summary>
	Helvetica,

	/// <summary>Helvetica bold.</summary>
	HelveticaBold,

	/// <summary>Helvetica oblique.</summary>
	HelveticaOblique,

	/// <summary>Helvetica bold oblique.</summary>
	HelveticaBoldOblique,

	/// <summary>Times roman.</summary>
	TimesRoman,

	/// <summary>Times bold.</summary>
	TimesBold,

	/// <summary>Times italic.</summary>
	TimesItalic,

	/// <summary>Times bold italic.</summary>
	TimesBoldItalic,

	/// <summary>Symbol, Greek letters and mathematical signs, in its own encoding.</summary>
	Symbol,

	/// <summary>ZapfDingbats, ornaments and arrows, in its own encoding.</summary>
	ZapfDingbats,
}
