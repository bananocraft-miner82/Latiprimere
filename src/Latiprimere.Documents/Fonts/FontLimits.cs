namespace Latiprimere.Documents.Fonts;

/// <summary>
/// The limits on font files, which are read as untrusted input (ADR 0089, D12).
/// </summary>
internal static class FontLimits
{
	/// <summary>The largest font file read, in bytes: 64 MB, above the largest CJK fonts.</summary>
	public const int MaxFileLength = 64 * 1024 * 1024;

	/// <summary>The most characters of a name kept from a font's name table, for messages and lists.</summary>
	public const int MaxNameLength = 256;

	/// <summary>How deeply a TrueType composite glyph's components may nest: a composite of simple glyphs is 1.</summary>
	public const int MaxCompositeDepth = 16;

	/// <summary>How deeply a CFF charstring's subroutines may nest, as the Type 2 charstring format sets.</summary>
	public const int MaxSubroutineDepth = 10;

	/// <summary>The most operands on a CFF charstring's stack, as the Type 2 charstring format sets.</summary>
	public const int MaxCharStringStack = 48;

	/// <summary>
	/// The most numbers and operators a CFF glyph's charstring, its subroutines included, may take to draw, so a glyph
	/// whose subroutines call each other over and over can't hang the reader: far above any real glyph's.
	/// </summary>
	public const int MaxCharStringOperations = 100_000;

	/// <summary>
	/// The most kerning subtables a font's GPOS or kern table may hold, counted over all its kerning lookups: a font
	/// with more has no kerning, so the subtables tried for each pair of glyphs stay few. Far above any real font's,
	/// whose largest hold under a hundred.
	/// </summary>
	public const int MaxKerningSubtables = 256;

	/// <summary>
	/// The most pair sets a font's GPOS kerning subtables may hold together, each checked when the font is read: a
	/// font with more has no kerning. Far above any real font's, whose largest hold a few thousand.
	/// </summary>
	public const int MaxKerningPairSets = 262_144;

	/// <summary>
	/// The most entries a font's GPOS script and feature lists may give while its kerning lookups are found: each
	/// script's features, and each <c>kern</c> feature's lookups. A font with more has no kerning. Far above any real
	/// font's, whose largest give a few thousand.
	/// </summary>
	public const int MaxKerningListEntries = 262_144;
}
