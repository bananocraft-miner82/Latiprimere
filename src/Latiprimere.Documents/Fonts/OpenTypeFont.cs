using System.Text;
using Latiprimere.Documents.Resources;

namespace Latiprimere.Documents.Fonts;

/// <summary>
/// A face of a TrueType or OpenType font file, read for embedding (ADR 0089, D1, D2, D5 and D12): its characters,
/// widths, metrics, kerning, names and embedding licence. Its codes are its glyph indexes.
/// </summary>
/// <remarks>
/// <para>
/// The tables every font needs (<c>head</c>, <c>hhea</c>, <c>hmtx</c>, <c>maxp</c> and <c>cmap</c>, and <c>loca</c>
/// for TrueType outlines), and the optional ones it reads (<c>OS/2</c>, <c>post</c> and <c>name</c>), refuse the font
/// when damaged. The kerning tables, <c>GPOS</c> and <c>kern</c>, are left out when damaged, costing only the kerning.
/// </para>
/// <para>
/// Measurements are in thousandths of the font's size, as <see cref="IDocumentFont"/> gives them, scaled from the
/// font's own units per em. The embedding licence is read, not enforced: a face that may not be embedded is refused
/// when it's loaded for a document, so the designer can still list it with its reason.
/// </para>
/// <para>
/// It's embedded in PDFs as <see cref="IPdfEmbeddedFont"/>: a TrueType subset, or a CID-keyed CFF one (D4), or the
/// whole face where its licence forbids subsetting (D2).
/// </para>
/// </remarks>
internal sealed class OpenTypeFont : IDocumentFont, IPdfEmbeddedFont
{
	private readonly FontDirectory directory;
	private readonly CharacterMap characters;
	private readonly ushort[] advances;          // Each glyph's advance width, in the font's units
	private readonly IFontKerning? kerning;
	private readonly double scale;               // From the font's units to thousandths of its size

	/// <summary>
	/// Initialises a new instance of the <see cref="OpenTypeFont"/> class.
	/// </summary>
	/// <param name="directory">The face's tables.</param>
	/// <param name="source">What the font is called in messages.</param>
	/// <exception cref="FontFormatException">A table is damaged or missing, or the font's outlines or character map
	/// can't be used.</exception>
	private OpenTypeFont(FontDirectory directory, string source)
	{
		this.directory = directory;

		// head: version, fontRevision, checkSumAdjustment, magicNumber, flags, unitsPerEm, created, modified, the
		// bounds, macStyle, lowestRecPPEM, fontDirectionHint, indexToLocFormat, glyphDataFormat
		FontTable head = directory.Get("head");
		head.Require(0, 54);
		ushort unitsPerEm = head.UInt16(18);
		short indexToLocFormat = head.Int16(50);

		if (head.UInt32(12) != 0x5F0F3CF5 || unitsPerEm is < 16 or > 16384 || indexToLocFormat is not (0 or 1))
		{
			throw FontFormatException.Damaged("head");
		}

		this.UnitsPerEm = unitsPerEm;
		this.scale = 1000.0 / unitsPerEm;
		this.Bounds = (head.Int16(36) * this.scale, head.Int16(38) * this.scale, head.Int16(40) * this.scale, head.Int16(42) * this.scale);
		ushort macStyle = head.UInt16(44);

		// maxp: version, numGlyphs
		FontTable maxp = directory.Get("maxp");
		this.GlyphCount = maxp.UInt16(4);

		if (this.GlyphCount == 0)
		{
			throw FontFormatException.Damaged("maxp");
		}

		this.Outlines = OpenTypeFont.FindOutlines(directory, source);

		this.Glyphs = this.Outlines == FontOutlines.TrueType
			? new TrueTypeGlyphs(directory.Get("loca"), directory.Get("glyf"), indexToLocFormat == 1, this.GlyphCount)
			: null;

		this.Cff = this.Outlines == FontOutlines.Cff ? CffFont.Read(directory.Get("CFF "), this.GlyphCount) : null;
		this.IsVariable = directory.Has("fvar");

		// hhea and hmtx: the long metrics, then the left side bearings of glyphs that share the last advance
		FontTable hhea = directory.Get("hhea");
		hhea.Require(0, 36);
		int longMetrics = hhea.UInt16(34);

		if (longMetrics == 0 || longMetrics > this.GlyphCount)
		{
			throw FontFormatException.Damaged("hhea");
		}

		FontTable hmtx = directory.Get("hmtx");
		hmtx.Require(0, (long)longMetrics * 4);
		this.advances = new ushort[this.GlyphCount];

		for (int glyph = 0; glyph < this.GlyphCount; glyph++)
		{
			this.advances[glyph] = hmtx.UInt16((long)Math.Min(glyph, longMetrics - 1) * 4);
		}

		this.characters = CharacterMap.Read(directory.Get("cmap"), this.GlyphCount)
			?? throw FontFormatException.Refused(ExceptionMessages.FormatFontNoUnicodeMap(source));

		this.Names = directory.TryGet("name", out FontTable name) ? FontNames.Read(name) : FontNames.None;
		this.Name = this.Names.FullName ?? this.Names.PostScriptName ?? source;

		this.ReadMetrics(directory, hhea, macStyle);
		this.ReadPost(directory);

		this.kerning = directory.TryGet("GPOS", out FontTable gpos) ? GposKerning.TryRead(gpos) : null;

		if (this.kerning is null && directory.TryGet("kern", out FontTable kern))
		{
			this.kerning = KernTableKerning.TryRead(kern);
		}
	}

	/// <inheritdoc/>
	public string Name { get; }

	/// <summary>Gets the font's names.</summary>
	public FontNames Names { get; }

	/// <summary>Gets how many faces the file it came from has: 1, or a collection's count.</summary>
	public int FaceCount
	{
		get
		{
			return this.directory.FaceCount;
		}
	}

	/// <summary>Gets the face's tables, for the subsetter.</summary>
	public FontDirectory Directory
	{
		get
		{
			return this.directory;
		}
	}

	/// <summary>Gets how its glyphs are drawn.</summary>
	public FontOutlines Outlines { get; }

	/// <summary>Gets its TrueType glyphs, or <see langword="null"/> for CFF outlines.</summary>
	public TrueTypeGlyphs? Glyphs { get; }

	/// <summary>Gets its CFF table, or <see langword="null"/> for TrueType outlines.</summary>
	public CffFont? Cff { get; }

	/// <summary>Gets a value indicating whether it's a variable font, used at its default instance.</summary>
	public bool IsVariable { get; }

	/// <summary>Gets how many glyphs it has.</summary>
	public int GlyphCount { get; }

	/// <summary>Gets its units per em, the size its own measurements are in.</summary>
	public int UnitsPerEm { get; }

	/// <summary>Gets the bounds of all its glyphs, in thousandths of its size.</summary>
	public (double XMin, double YMin, double XMax, double YMax) Bounds { get; }

	/// <summary>Gets what its licence allows when it's embedded.</summary>
	public FontEmbedding Embedding { get; private set; } = FontEmbedding.Installable;

	/// <summary>Gets its weight, from 1 to 1000: 400 regular, 700 bold.</summary>
	public int Weight { get; private set; } = 400;

	/// <summary>Gets a value indicating whether it's a bold face.</summary>
	public bool IsBold { get; private set; }

	/// <summary>Gets a value indicating whether it's an italic or oblique face.</summary>
	public bool IsItalic { get; private set; }

	/// <summary>Gets its italic angle, in degrees anticlockwise from vertical: negative for text that leans right.</summary>
	public double ItalicAngle { get; private set; }

	/// <summary>Gets a value indicating whether all its glyphs are the same width.</summary>
	public bool IsFixedPitch { get; private set; }

	/// <summary>Gets its PostScript name, or its full name without spaces where its name table hasn't one.</summary>
	public string PostScriptName
	{
		get
		{
			return this.Names.PostScriptName ?? this.Name.Replace(" ", string.Empty, StringComparison.Ordinal);
		}
	}

	/// <summary>Gets its stems' thickness, estimated from its weight as PDF writers do, as fonts don't record it.</summary>
	public double StemWidth
	{
		get
		{
			return 50 + Math.Pow(this.Weight / 65.0, 2);
		}
	}

	/// <inheritdoc/>
	PdfFontOutlines IPdfEmbeddedFont.Outlines
	{
		get
		{
			return this.Outlines == FontOutlines.TrueType ? PdfFontOutlines.TrueType : PdfFontOutlines.Cff;
		}
	}

	/// <inheritdoc/>
	public double Ascender { get; private set; }

	/// <inheritdoc/>
	public double Descender { get; private set; }

	/// <inheritdoc/>
	public double CapHeight { get; private set; }

	/// <inheritdoc/>
	public double XHeight { get; private set; }

	/// <inheritdoc/>
	public double UnderlinePosition { get; private set; }

	/// <inheritdoc/>
	public double UnderlineThickness { get; private set; }

	/// <summary>
	/// Reads a face of a font file.
	/// </summary>
	/// <param name="data">The whole file, which the font keeps, unchanged, for the subsetter.</param>
	/// <param name="index">The face: 0 for a single font, or its place in a collection.</param>
	/// <param name="source">What the font is called in messages until its name is read, such as its file's
	/// name.</param>
	/// <returns>The face.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="data"/> or <paramref name="source"/> is
	/// <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException">The file isn't a TrueType or OpenType font or collection, is a kind that
	/// can't be embedded, or is damaged; the message names the font and why.</exception>
	/// <exception cref="ArgumentOutOfRangeException">The file has no face <paramref name="index"/>.</exception>
	public static OpenTypeFont Read(byte[] data, int index, string source)
	{
		FontDirectory directory = FontDirectory.Read(data, index, source);

		try
		{
			return new OpenTypeFont(directory, source);
		}
		catch (FontFormatException exception)
		{
			string message = exception.Refusal ?? (exception.Tag is null ? ExceptionMessages.FormatFontDirectoryDamaged(source)
				: exception.IsMissing ? ExceptionMessages.FormatFontTableMissing(source, exception.Tag)
				: ExceptionMessages.FormatFontTableDamaged(source, exception.Tag));

			throw new ArgumentException(message, nameof(data));
		}
	}

	/// <summary>
	/// Gets why the face may not be embedded, if it may not.
	/// </summary>
	/// <returns>The reason, naming the font, or <see langword="null"/> if it may be.</returns>
	public string? GetEmbeddingRefusal()
	{
		return this.Embedding.BitmapOnly ? ExceptionMessages.FormatFontEmbeddingBitmapOnly(this.Name)
			: this.Embedding.Usage == FontEmbeddingUsage.Restricted ? ExceptionMessages.FormatFontEmbeddingRestricted(this.Name)
			: null;
	}

	/// <summary>
	/// Finds the glyph that shows a character.
	/// </summary>
	/// <param name="character">The character.</param>
	/// <returns>The glyph, or 0 if the font hasn't got one.</returns>
	public ushort GetGlyph(Rune character)
	{
		return this.characters.Lookup(character);
	}

	/// <inheritdoc/>
	/// <remarks>A character whose glyph is damaged is one the font can't show, so it's refused or replaced as a missing
	/// one, rather than the PDF failing as it's written.</remarks>
	public bool TryEncode(Rune character, out ushort code)
	{
		code = this.characters.Lookup(character);

		if (code != 0 && ((this.Glyphs is not null && !this.Glyphs.IsUsable(code)) || (this.Cff is not null && !this.Cff.IsUsable(code))))
		{
			code = 0;
		}

		return code != 0;
	}

	/// <inheritdoc/>
	double IPdfEmbeddedFont.GetWidth(ushort glyph)
	{
		return this.GetAdvance(glyph);
	}

	/// <inheritdoc/>
	public PdfFontProgram CreateProgram(IReadOnlyList<ushort> glyphs)
	{
		ArgumentNullException.ThrowIfNull(glyphs);

		if (this.Cff is not null)
		{
			return this.Embedding.NoSubsetting
				? new PdfFontProgram(CffSubsetter.WriteWhole(this.Cff, glyphs), false)
				: new PdfFontProgram(CffSubsetter.Write(this.Cff, glyphs), true);
		}

		return this.Embedding.NoSubsetting
			? new PdfFontProgram(TrueTypeSubsetter.WriteWhole(this), false)
			: new PdfFontProgram(TrueTypeSubsetter.Write(this, glyphs), true);
	}

	/// <inheritdoc/>
	public double GetAdvance(ushort code)
	{
		return code < this.advances.Length ? this.advances[code] * this.scale : 0;
	}

	/// <summary>
	/// Gets a glyph's advance width in the font's own units.
	/// </summary>
	/// <param name="glyph">The glyph.</param>
	/// <returns>Its advance.</returns>
	public int GetAdvanceUnits(ushort glyph)
	{
		return glyph < this.advances.Length ? this.advances[glyph] : 0;
	}

	/// <inheritdoc/>
	public double GetKerning(ushort first, ushort second)
	{
		return this.kerning is null
				|| first >= this.GlyphCount
				|| second >= this.GlyphCount ? 0 : this.kerning.GetAdjustment(first, second) * this.scale;
	}

	/// <summary>
	/// Finds how the font's glyphs are drawn, refusing kinds that can't be embedded.
	/// </summary>
	/// <param name="directory">Its tables.</param>
	/// <param name="source">What it's called in messages.</param>
	/// <returns>Its outlines.</returns>
	private static FontOutlines FindOutlines(FontDirectory directory, string source)
	{
		if (directory.Has("glyf"))
		{
			return FontOutlines.TrueType;
		}

		if (directory.Has("CFF "))
		{
			return FontOutlines.Cff;
		}

		if (directory.Has("CFF2"))
		{
			throw FontFormatException.Refused(ExceptionMessages.FormatFontCff2(source));
		}

		throw FontFormatException.Refused(ExceptionMessages.FormatFontNoOutlines(source));
	}

	/// <summary>
	/// Reads the vertical metrics, the style and the embedding licence, from OS/2 where the font has it, and from
	/// <c>hhea</c>, <c>head</c> and the glyphs' bounds where it hasn't.
	/// </summary>
	/// <param name="directory">The font's tables.</param>
	/// <param name="hhea">Its <c>hhea</c> table.</param>
	/// <param name="macStyle">Its <c>head</c> table's style bits.</param>
	private void ReadMetrics(FontDirectory directory, FontTable hhea, ushort macStyle)
	{
		double ascender = hhea.Int16(4) * this.scale;
		double descender = hhea.Int16(6) * this.scale;
		double? capHeight = null;
		double? xHeight = null;
		this.IsBold = (macStyle & 0x0001) != 0;
		this.IsItalic = (macStyle & 0x0002) != 0;

		// OS/2: version, xAvgCharWidth, usWeightClass, usWidthClass, fsType, ... fsSelection at 62, sTypoAscender and
		// sTypoDescender at 68 and 70; from version 2, sxHeight and sCapHeight at 86 and 88. Apple's early fonts have
		// a 68-byte version 0, with no typographic metrics
		if (directory.TryGet("OS/2", out FontTable os2))
		{
			ushort version = os2.UInt16(0);
			ushort weight = os2.UInt16(4);
			this.Weight = weight is >= 1 and <= 1000 ? weight : 400;
			this.Embedding = FontEmbedding.FromFsType(os2.UInt16(8));

			if (os2.Length >= 64)
			{
				ushort selection = os2.UInt16(62);
				this.IsItalic = (selection & 0x0001) != 0;
				this.IsBold = (selection & 0x0020) != 0;
			}

			if (os2.Length >= 72 && (os2.Int16(68) != 0 || os2.Int16(70) != 0))
			{
				ascender = os2.Int16(68) * this.scale;
				descender = os2.Int16(70) * this.scale;
			}

			if (version >= 2 && os2.Length >= 90)
			{
				capHeight = os2.Int16(88) > 0 ? os2.Int16(88) * this.scale : null;
				xHeight = os2.Int16(86) > 0 ? os2.Int16(86) * this.scale : null;
			}
		}

		this.Ascender = ascender;
		this.Descender = descender < 0 ? descender : -descender;

		// Without OS/2's heights, the tops of H's and x's outlines give them; without those, the usual proportions of the
		// ascender
		this.CapHeight = capHeight ?? this.MeasureGlyphTop('H') ?? ascender * 0.7;
		this.XHeight = xHeight ?? this.MeasureGlyphTop('x') ?? ascender * 0.5;
	}

	/// <summary>
	/// Reads the italic angle, the pitch and the underline from <c>post</c>, or Helvetica's underline without it.
	/// </summary>
	/// <param name="directory">The font's tables.</param>
	private void ReadPost(FontDirectory directory)
	{
		double position = -100;
		double thickness = 50;

		// post: version, italicAngle, underlinePosition, underlineThickness, isFixedPitch
		if (directory.TryGet("post", out FontTable post))
		{
			post.Require(0, 16);
			this.ItalicAngle = post.Fixed(4);
			this.IsFixedPitch = post.UInt32(12) != 0;
			double fontThickness = post.Int16(10) * this.scale;

			if (fontThickness > 0)
			{
				// post gives the underline's top, as the OpenType specification has it; the interface wants its centre
				thickness = fontThickness;
				position = (post.Int16(8) * this.scale) - (thickness / 2);
			}
		}

		this.UnderlinePosition = position;
		this.UnderlineThickness = thickness;
	}

	/// <summary>
	/// Measures how high a character's glyph reaches, from its TrueType outline's bounds.
	/// </summary>
	/// <param name="character">The character.</param>
	/// <returns>Its top, in thousandths of the size, or <see langword="null"/> without a TrueType glyph for it.</returns>
	private double? MeasureGlyphTop(char character)
	{
		ushort glyph = this.characters.Lookup(new Rune(character));

		double? top = this.Glyphs?.GetBounds(glyph)?.YMax ?? this.Cff?.GetBounds(glyph)?.YMax;

		return glyph != 0 && top > 0 ? top * this.scale : null;
	}
}
