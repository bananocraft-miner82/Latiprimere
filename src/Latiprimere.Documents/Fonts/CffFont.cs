namespace Latiprimere.Documents.Fonts;

/// <summary>
/// An OpenType font's CFF table (Adobe's technical note 5176): its glyphs' charstrings, its subroutines, and its
/// private dictionaries, one for a name-keyed font, or one for each font dictionary of a CID-keyed one, chosen for
/// each glyph by its <c>FDSelect</c> (ADR 0089, D1 and D4).
/// </summary>
/// <remarks>
/// The structure is checked when it's read, so a damaged table refuses the font. Each glyph's charstring is checked
/// the first time it's asked about, by running it (<see cref="CffCharString"/>), and the answer kept: one that can't be
/// drawn is a glyph the font can't show. Safe from several threads: two threads checking a glyph at once find the
/// same answer.
/// </remarks>
internal sealed class CffFont
{
	private const int Unchecked = 0;
	private const int Usable = 1;
	private const int Unusable = 2;

	private readonly byte[] fontDictionaries;    // Each glyph's font dictionary, or 255 for one that hasn't a valid one
	private readonly int[] checks;               // Each glyph's check: Unchecked, Usable or Unusable
	private readonly (double XMin, double YMin, double XMax, double YMax)?[] bounds; // Each usable glyph's bounds

	/// <summary>
	/// Initialises a new instance of the <see cref="CffFont"/> class.
	/// </summary>
	/// <param name="cff">The table.</param>
	/// <param name="glyphCount">How many glyphs the font has, from <c>maxp</c>.</param>
	/// <exception cref="FontFormatException">The table is damaged.</exception>
	private CffFont(FontTable cff, int glyphCount)
	{
		// Header: major, minor, hdrSize, offSize; then the Name, Top DICT, String and Global Subr INDEXes
		if (cff.UInt8(0) != 1)
		{
			throw FontFormatException.Damaged(cff.Tag);
		}

		CffIndex names = CffIndex.Read(cff, cff.UInt8(2));
		CffIndex topDictionaries = CffIndex.Read(cff, names.End);
		this.Strings = CffIndex.Read(cff, topDictionaries.End);
		this.GlobalSubroutines = CffIndex.Read(cff, this.Strings.End);

		if (names.Count < 1 || topDictionaries.Count < 1)
		{
			throw FontFormatException.Damaged(cff.Tag);
		}

		this.Name = names.Get(0);
		this.Top = CffDict.Read(topDictionaries.Get(0));

		// CharstringType: only Type 2 is in OpenType
		if (this.Top.GetInteger(1206, 1, 0, 2) is int type && type != 2)
		{
			throw FontFormatException.Damaged(cff.Tag);
		}

		int charStringsAt = this.Top.GetInteger(17, 1, 0, cff.Length) ?? throw FontFormatException.Damaged(cff.Tag);
		this.CharStrings = CffIndex.Read(cff, charStringsAt);

		if (this.CharStrings.Count < 1)
		{
			throw FontFormatException.Damaged(cff.Tag);
		}

		this.GlyphCount = Math.Min(glyphCount, this.CharStrings.Count);
		this.IsCidKeyed = this.Top.Get(1230) is not null;
		List<FontDictionary> dictionaries = new List<FontDictionary>();

		if (this.IsCidKeyed)
		{
			// FDArray: a Font DICT for each font dictionary, each with its Private DICT
			CffIndex array = CffIndex.Read(cff, this.Top.GetInteger(1236, 1, 0, cff.Length) ?? throw FontFormatException.Damaged(cff.Tag));

			if (array.Count is < 1 or > 255)
			{
				throw FontFormatException.Damaged(cff.Tag);
			}

			for (int index = 0; index < array.Count; index++)
			{
				CffDict font = CffDict.Read(array.Get(index));
				dictionaries.Add(CffFont.ReadPrivate(cff, font, font));
			}

			this.fontDictionaries = CffFont.ReadFontSelect(cff, this.Top.GetInteger(1237, 1, 0, cff.Length) ?? throw FontFormatException.Damaged(cff.Tag), this.GlyphCount, dictionaries.Count);
		}
		else
		{
			dictionaries.Add(CffFont.ReadPrivate(cff, this.Top, null));
			this.fontDictionaries = new byte[this.GlyphCount];
		}

		this.FontDictionaries = dictionaries;
		this.checks = new int[this.GlyphCount];
		this.bounds = new (double XMin, double YMin, double XMax, double YMax)?[this.GlyphCount];
	}

	/// <summary>Gets the font's name, from the Name INDEX, as its bytes.</summary>
	public FontTable Name { get; }

	/// <summary>Gets the Top DICT.</summary>
	public CffDict Top { get; }

	/// <summary>Gets the String INDEX, which the DICTs' string operands number from 391.</summary>
	public CffIndex Strings { get; }

	/// <summary>Gets the global subroutines.</summary>
	public CffIndex GlobalSubroutines { get; }

	/// <summary>Gets the glyphs' charstrings.</summary>
	public CffIndex CharStrings { get; }

	/// <summary>Gets how many glyphs there are: <c>maxp</c>'s count, or the charstrings', if fewer.</summary>
	public int GlyphCount { get; }

	/// <summary>Gets a value indicating whether the font is CID-keyed, with a font dictionary for each group of glyphs.</summary>
	public bool IsCidKeyed { get; }

	/// <summary>Gets the font dictionaries: one for a name-keyed font, whose Private DICT is the Top DICT's.</summary>
	public IReadOnlyList<FontDictionary> FontDictionaries { get; }

	/// <summary>
	/// Reads a CFF table.
	/// </summary>
	/// <param name="cff">The table.</param>
	/// <param name="glyphCount">How many glyphs the font has, from <c>maxp</c>.</param>
	/// <returns>The table, read.</returns>
	/// <exception cref="FontFormatException">It's damaged.</exception>
	public static CffFont Read(FontTable cff, int glyphCount)
	{
		return new CffFont(cff, glyphCount);
	}

	/// <summary>
	/// Gets a glyph's font dictionary.
	/// </summary>
	/// <param name="glyph">The glyph.</param>
	/// <returns>Its index in <see cref="FontDictionaries"/>, or -1 for a glyph without a valid one.</returns>
	public int GetFontDictionary(ushort glyph)
	{
		return glyph < this.GlyphCount && this.fontDictionaries[glyph] != 255 ? this.fontDictionaries[glyph] : -1;
	}

	/// <summary>
	/// Gets whether a glyph's charstring can be drawn.
	/// </summary>
	/// <param name="glyph">The glyph.</param>
	/// <returns>Whether it can.</returns>
	public bool IsUsable(ushort glyph)
	{
		return this.Check(glyph);
	}

	/// <summary>
	/// Gets a glyph's outline's bounds, its control points included.
	/// </summary>
	/// <param name="glyph">The glyph.</param>
	/// <returns>Its bounds in the font's units, or <see langword="null"/> for an empty glyph or one that can't be drawn.</returns>
	public (double XMin, double YMin, double XMax, double YMax)? GetBounds(ushort glyph)
	{
		return this.Check(glyph) ? this.bounds[glyph] : null;
	}

	/// <summary>
	/// Runs a usable glyph's charstring again, collecting the subroutines it calls.
	/// </summary>
	/// <param name="glyph">The glyph.</param>
	/// <param name="globals">Collects the global subroutines, numbered as stored.</param>
	/// <param name="locals">Collects its font dictionary's local subroutines.</param>
	public void CollectSubroutines(ushort glyph, HashSet<int> globals, HashSet<int> locals)
	{
		if (this.Check(glyph))
		{
			_ = CffCharString.Run(this.CharStrings.Get(glyph), this.GlobalSubroutines, this.FontDictionaries[this.fontDictionaries[glyph]].Subroutines, globals, locals);
		}
	}

	/// <summary>
	/// Reads a font dictionary's Private DICT, and its local subroutines, whose offset is from the DICT's start.
	/// </summary>
	/// <param name="cff">The table.</param>
	/// <param name="owner">The DICT with the Private operator: the Top DICT, or a Font DICT.</param>
	/// <param name="font">The Font DICT, or <see langword="null"/> for a name-keyed font.</param>
	/// <returns>The font dictionary.</returns>
	private static FontDictionary ReadPrivate(FontTable cff, CffDict owner, CffDict? font)
	{
		double[]? operands = owner.Get(18);

		if (operands is null)
		{
			throw FontFormatException.Damaged(cff.Tag);
		}

		int size = owner.GetInteger(18, 2, 0, cff.Length)!.Value;
		int offset = owner.GetInteger(18, 2, 1, cff.Length)!.Value;
		FontTable bytes = cff.Slice(offset, size);
		CffDict dictionary = CffDict.Read(bytes);
		int? subroutinesAt = dictionary.GetInteger(19, 1, 0, cff.Length - (long)offset);
		CffIndex? subroutines = subroutinesAt is int at ? CffIndex.Read(cff, offset + (long)at) : null;

		return new FontDictionary(font, dictionary, subroutines);
	}

	/// <summary>
	/// Reads which font dictionary each glyph uses, from FDSelect's format 0 or 3.
	/// </summary>
	/// <param name="cff">The table.</param>
	/// <param name="at">Where FDSelect starts.</param>
	/// <param name="glyphCount">How many glyphs there are.</param>
	/// <param name="dictionaryCount">How many font dictionaries there are.</param>
	/// <returns>Each glyph's, 255 for one out of range.</returns>
	/// <exception cref="FontFormatException">It's of another format, or its ranges don't start at glyph 0 and rise.</exception>
	private static byte[] ReadFontSelect(FontTable cff, int at, int glyphCount, int dictionaryCount)
	{
		byte[] selected = new byte[glyphCount];
		Array.Fill(selected, (byte)255);
		byte format = cff.UInt8(at);

		static byte valid(byte value, int count)
		{
			return value < count ? value : (byte)255;
		}

		if (format == 0)
		{
			for (int glyph = 0; glyph < glyphCount; glyph++)
			{
				selected[glyph] = valid(cff.UInt8(at + 1 + glyph), dictionaryCount);
			}
		}
		else if (format == 3)
		{
			// nRanges, then each range's first glyph and font dictionary, then the sentinel, after the last glyph. The
			// first range starts at glyph 0 and each starts after the one before, as CFF requires; ranges out of order
			// could each cover the whole font again, billions of steps
			int ranges = cff.UInt16(at + 1);

			for (int range = 0; range < ranges; range++)
			{
				long record = at + 3 + (range * 3L);
				int first = cff.UInt16(record);
				int next = cff.UInt16(record + 3);
				byte dictionary = valid(cff.UInt8(record + 2), dictionaryCount);

				if ((range == 0 && first != 0) || next <= first)
				{
					throw FontFormatException.Damaged(cff.Tag);
				}

				for (int glyph = first; glyph < next && glyph < glyphCount; glyph++)
				{
					selected[glyph] = dictionary;
				}
			}
		}
		else
		{
			throw FontFormatException.Damaged(cff.Tag);
		}

		return selected;
	}

	/// <summary>
	/// Checks a glyph, the first time it's asked about, and keeps the answer.
	/// </summary>
	/// <param name="glyph">The glyph.</param>
	/// <returns>Whether it can be drawn.</returns>
	private bool Check(ushort glyph)
	{
		if (glyph >= this.GlyphCount)
		{
			return false;
		}

		int known = Volatile.Read(ref this.checks[glyph]);

		if (known != CffFont.Unchecked)
		{
			return known == CffFont.Usable;
		}

		bool isUsable = false;

		if (this.fontDictionaries[glyph] != 255)
		{
			(isUsable, this.bounds[glyph]) = CffCharString.Run(this.CharStrings.Get(glyph), this.GlobalSubroutines, this.FontDictionaries[this.fontDictionaries[glyph]].Subroutines);
		}

		Volatile.Write(ref this.checks[glyph], isUsable ? CffFont.Usable : CffFont.Unusable);

		return isUsable;
	}

	/// <summary>
	/// A font dictionary: its Font DICT, if the font is CID-keyed, its Private DICT, and its local subroutines.
	/// </summary>
	/// <param name="Font">Its Font DICT, or <see langword="null"/> for a name-keyed font's.</param>
	/// <param name="Private">Its Private DICT.</param>
	/// <param name="Subroutines">Its local subroutines, or <see langword="null"/>.</param>
	internal sealed record FontDictionary(CffDict? Font, CffDict Private, CffIndex? Subroutines);
}
