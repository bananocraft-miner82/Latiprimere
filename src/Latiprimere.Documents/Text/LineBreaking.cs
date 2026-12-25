using System.Text;

namespace Latiprimere.Documents.Text;

/// <summary>
/// Where a line may break between two characters that aren't spaces (ADR 0089, D7): before or after an ideograph,
/// kana or full-width form, as Unicode's line breaking algorithm (UAX #14) does for its ideographic class, but never
/// before closing punctuation, small kana and the marks that follow a syllable, nor after opening punctuation.
/// </summary>
/// <remarks>
/// Latin, Greek and Cyrillic text, and Korean, written with spaces, break only where they did: at spaces, after
/// hyphens and dashes, and at soft hyphens. Thai, Lao, Khmer and Myanmar, which break by dictionary, aren't
/// supported.
/// </remarks>
internal static class LineBreaking
{
	/// <summary>
	/// Gets whether a line may break between two characters.
	/// </summary>
	/// <param name="before">The character before.</param>
	/// <param name="after">The character after.</param>
	/// <returns>Whether it may.</returns>
	public static bool CanBreakBetween(Rune before, Rune after)
	{
		BreakClass first = LineBreaking.Classify(before);
		BreakClass second = LineBreaking.Classify(after);

		return second is not (BreakClass.Closing or BreakClass.WideClosing)
			&& first is not (BreakClass.Opening or BreakClass.WideOpening)
			&& (first is BreakClass.Ideographic or BreakClass.WideClosing || second is BreakClass.Ideographic or BreakClass.WideOpening);
	}

	/// <summary>
	/// Gets what a character does at a line break.
	/// </summary>
	/// <param name="character">The character.</param>
	/// <returns>Its class.</returns>
	public static BreakClass Classify(Rune character)
	{
		int value = character.Value;

		return value switch
		{
			// Opening punctuation: no break after it; the wide forms allow one before
			'(' or '[' or '{' or '\u2018' or '\u201C' => BreakClass.Opening,
			0x3008 or 0x300A or 0x300C or 0x300E or 0x3010 or 0x3014 or 0x3016 or 0x3018 or 0x301A or 0x301D
				or 0xFF08 or 0xFF3B or 0xFF5B or 0xFF5F or 0xFF62 => BreakClass.WideOpening,

			// Closing punctuation: no break before it; the wide forms, and the CJK marks that follow a syllable, allow
			// one after
			')' or ']' or '}' or '!' or '?' or ',' or '.' or ':' or ';' or '\u2019' or '\u201D' or '\u2025' or '\u2026' => BreakClass.Closing,
			0x3000 or 0x3001 or 0x3002 or 0x3005 or 0x3009 or 0x300B or 0x300D or 0x300F or 0x3011 or 0x3015 or 0x3017
				or 0x3019 or 0x301B or 0x301E or 0x301F or 0x303B or 0x309B or 0x309C or 0x309D or 0x309E or 0x30A0
				or 0x30FB or 0x30FC or 0x30FD or 0x30FE => BreakClass.WideClosing,

			// Small kana, which belong to the syllable before
			0x3041 or 0x3043 or 0x3045 or 0x3047 or 0x3049 or 0x3063 or 0x3083 or 0x3085 or 0x3087 or 0x308E or 0x3095
				or 0x3096 or 0x30A1 or 0x30A3 or 0x30A5 or 0x30A7 or 0x30A9 or 0x30C3 or 0x30E3 or 0x30E5 or 0x30E7
				or 0x30EE or 0x30F5 or 0x30F6 or (>= 0x31F0 and <= 0x31FF) => BreakClass.WideClosing,

			// Full-width and half-width punctuation that closes, small kana and marks
			0xFF01 or 0xFF09 or 0xFF0C or 0xFF0E or 0xFF1A or 0xFF1B or 0xFF1F or 0xFF3D or 0xFF5D or 0xFF60 or 0xFF61
				or 0xFF63 or 0xFF64 or 0xFF65 or (>= 0xFF67 and <= 0xFF70) or 0xFF9E or 0xFF9F => BreakClass.WideClosing,

			// Ideographs, kana, bopomofo, Yi, CJK symbols and full-width forms
			(>= 0x2E80 and <= 0x2FFF) or (>= 0x3003 and <= 0x303F) or (>= 0x3040 and <= 0x30FF) or (>= 0x3100 and <= 0x312F)
				or (>= 0x3190 and <= 0x31EF) or (>= 0x3200 and <= 0x4DBF) or (>= 0x4E00 and <= 0x9FFF) or (>= 0xA000 and <= 0xA4CF)
				or (>= 0xF900 and <= 0xFAFF) or (>= 0xFE30 and <= 0xFE4F) or (>= 0xFF00 and <= 0xFF66) or (>= 0xFF71 and <= 0xFF9D)
				or (>= 0xFFE0 and <= 0xFFE6) or (>= 0x1F200 and <= 0x1F2FF) or (>= 0x20000 and <= 0x3FFFD) => BreakClass.Ideographic,

			_ => BreakClass.Other,
		};
	}
}
