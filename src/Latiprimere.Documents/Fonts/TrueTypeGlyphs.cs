namespace Latiprimere.Documents.Fonts;

/// <summary>
/// A TrueType font's glyphs: where each is in its <c>glyf</c> table, from <c>loca</c>, its bounds, the glyphs a
/// composite glyph is made of, and whether a glyph's outline can be used (ADR 0089, D4 and D12).
/// </summary>
/// <remarks>
/// <para>
/// A glyph whose location runs backwards or past the <c>glyf</c> table is taken as empty, as other readers do, rather
/// than refusing the font.
/// </para>
/// <para>
/// A glyph is checked the first time it's asked about, and the answer kept: a simple glyph's points must fit its data,
/// and a composite glyph's components must be glyphs the font has, usable themselves, with no cycle, nested at most
/// <see cref="FontLimits.MaxCompositeDepth"/> deep. A glyph that fails is one the font can't show, so its character
/// is refused or replaced as a missing one, rather than the PDF failing as it's written. Safe from several threads:
/// two threads checking a glyph at once find the same answer.
/// </para>
/// </remarks>
internal sealed class TrueTypeGlyphs
{
	private const ushort ArgumentsAreWords = 0x0001;
	private const ushort HasScale = 0x0008;
	private const ushort MoreComponents = 0x0020;
	private const ushort HasXAndYScale = 0x0040;
	private const ushort HasTwoByTwo = 0x0080;
	private const ushort HasInstructions = 0x0100;

	private const int Bad = -1;        // A glyph that can't be used
	private const int TooDeep = -2;    // A check cut off by the depth limit, which says nothing of the glyph it reached

	private readonly FontTable locations;  // loca
	private readonly FontTable glyphs;     // glyf
	private readonly bool isLong;          // Whether loca holds 32-bit offsets, rather than 16-bit halves
	private readonly int[] heights;        // Each glyph's composite nesting plus 1, Bad, or 0 until checked

	/// <summary>
	/// Initialises a new instance of the <see cref="TrueTypeGlyphs"/> class.
	/// </summary>
	/// <param name="locations">The <c>loca</c> table.</param>
	/// <param name="glyphs">The <c>glyf</c> table.</param>
	/// <param name="isLong">Whether <c>loca</c> is in its long format.</param>
	/// <param name="glyphCount">How many glyphs the font has.</param>
	/// <exception cref="FontFormatException"><c>loca</c> is too short for the glyphs.</exception>
	public TrueTypeGlyphs(FontTable locations, FontTable glyphs, bool isLong, int glyphCount)
	{
		locations.Require(0, (long)(glyphCount + 1) * (isLong ? 4 : 2));
		this.locations = locations;
		this.glyphs = glyphs;
		this.isLong = isLong;
		this.GlyphCount = glyphCount;
		this.heights = new int[glyphCount];
	}

	/// <summary>Gets how many glyphs there are.</summary>
	public int GlyphCount { get; }

	/// <summary>
	/// Finds the components of a composite glyph.
	/// </summary>
	/// <param name="data">The glyph's data.</param>
	/// <returns>Each component's glyph and where its index is in the data, or an empty list for a simple or empty
	/// glyph.</returns>
	/// <exception cref="FontFormatException">The glyph's data is damaged.</exception>
	public static List<(int At, ushort Glyph)> ReadComponents(FontTable data)
	{
		List<(int At, ushort Glyph)> components = new List<(int At, ushort Glyph)>();

		if (data.Length < 10 || data.Int16(0) >= 0)
		{
			return components;
		}

		// Each component: flags, glyphIndex, two arguments as bytes or words, then a scale, an x and y scale, or a
		// 2 by 2 matrix, each of 2.14 numbers; after the last, instructions if the flags say so
		long at = 10;
		ushort flags;

		do
		{
			flags = data.UInt16(at);
			components.Add(((int)at + 2, data.UInt16(at + 2)));
			at += 4 + ((flags & TrueTypeGlyphs.ArgumentsAreWords) != 0 ? 4 : 2);
			at += (flags & TrueTypeGlyphs.HasTwoByTwo) != 0 ? 8 : (flags & TrueTypeGlyphs.HasXAndYScale) != 0 ? 4 : (flags & TrueTypeGlyphs.HasScale) != 0 ? 2 : 0;
			data.Require(at, 0);
		}
		while ((flags & TrueTypeGlyphs.MoreComponents) != 0);

		if ((flags & TrueTypeGlyphs.HasInstructions) != 0)
		{
			data.Require(at + 2, data.UInt16(at));
		}

		return components;
	}

	/// <summary>
	/// Gets a glyph's data.
	/// </summary>
	/// <param name="glyph">The glyph.</param>
	/// <returns>Its data, empty for a glyph with no outline, such as a space.</returns>
	public FontTable GetGlyph(ushort glyph)
	{
		if (glyph >= this.GlyphCount)
		{
			return this.glyphs.Slice(0, 0);
		}

		long start = this.isLong ? this.locations.UInt32((long)glyph * 4) : this.locations.UInt16((long)glyph * 2) * 2L;
		long end = this.isLong ? this.locations.UInt32(((long)glyph + 1) * 4) : this.locations.UInt16(((long)glyph + 1) * 2) * 2L;

		return end > start && end <= this.glyphs.Length ? this.glyphs.Slice(start, end - start) : this.glyphs.Slice(0, 0);
	}

	/// <summary>
	/// Gets a glyph's bounds, from its header.
	/// </summary>
	/// <param name="glyph">The glyph.</param>
	/// <returns>Its bounds in the font's units, or <see langword="null"/> for a glyph with no outline.</returns>
	public (short XMin, short YMin, short XMax, short YMax)? GetBounds(ushort glyph)
	{
		FontTable data = this.GetGlyph(glyph);

		// numberOfContours, xMin, yMin, xMax, yMax
		return data.Length >= 10 ? (data.Int16(2), data.Int16(4), data.Int16(6), data.Int16(8)) : null;
	}

	/// <summary>
	/// Gets whether a glyph's outline can be used: empty, a simple glyph whose points fit its data, or a composite of
	/// usable glyphs nested no deeper than the limit, with no cycle.
	/// </summary>
	/// <param name="glyph">The glyph.</param>
	/// <returns>Whether it can.</returns>
	public bool IsUsable(ushort glyph)
	{
		if (glyph >= this.GlyphCount)
		{
			return false;
		}

		int height = this.Measure(glyph, new HashSet<ushort>());

		if (height == TrueTypeGlyphs.TooDeep)
		{
			// Nested deeper than the limit from here, so this glyph can't be used; the glyphs below it may be
			Volatile.Write(ref this.heights[glyph], TrueTypeGlyphs.Bad);

			return false;
		}

		return height >= 0;
	}

	/// <summary>
	/// Checks a simple glyph's points against its data: its contours' ends, its instructions, its flags with their
	/// repeats, and its coordinates, each a byte, a word or the same as the last.
	/// </summary>
	/// <param name="data">The glyph's data.</param>
	/// <returns>Whether they fit.</returns>
	private static bool FitsSimple(FontTable data)
	{
		try
		{
			int contours = data.Int16(0);

			if (contours == 0)
			{
				return true;
			}

			long at = 10 + ((long)contours * 2);
			int points = data.UInt16(at - 2) + 1;
			at += 2 + data.UInt16(at);
			long xBytes = 0;
			long yBytes = 0;

			for (int point = 0; point < points;)
			{
				byte flag = data.UInt8(at++);
				int repeats = 1;

				if ((flag & 0x08) != 0)
				{
					repeats += data.UInt8(at++);
				}

				xBytes += repeats * ((flag & 0x02) != 0 ? 1 : (flag & 0x10) != 0 ? 0 : 2);
				yBytes += repeats * ((flag & 0x04) != 0 ? 1 : (flag & 0x20) != 0 ? 0 : 2);
				point += repeats;
			}

			data.Require(at, xBytes + yBytes);

			return true;
		}
		catch (FontFormatException)
		{
			return false;
		}
	}

	/// <summary>
	/// Measures how deeply a glyph's components nest, checking each, and keeps the answer.
	/// </summary>
	/// <param name="glyph">The glyph.</param>
	/// <param name="path">The composite glyphs above it in this check, to find cycles.</param>
	/// <returns>Its nesting: 0 for a simple or empty glyph; <see cref="Bad"/> if it can't be used; or
	/// <see cref="TooDeep"/> if the check ran past the limit before reaching its end.</returns>
	private int Measure(ushort glyph, HashSet<ushort> path)
	{
		int known = Volatile.Read(ref this.heights[glyph]);

		if (known != 0)
		{
			return known > 0 ? known - 1 : TrueTypeGlyphs.Bad;
		}

		if (path.Count > FontLimits.MaxCompositeDepth)
		{
			return TrueTypeGlyphs.TooDeep;
		}

		int height = this.MeasureUnknown(glyph, path);

		if (height != TrueTypeGlyphs.TooDeep)
		{
			Volatile.Write(ref this.heights[glyph], height >= 0 ? height + 1 : TrueTypeGlyphs.Bad);
		}

		return height;
	}

	/// <summary>
	/// Measures a glyph not yet checked.
	/// </summary>
	/// <param name="glyph">The glyph.</param>
	/// <param name="path">The composite glyphs above it.</param>
	/// <returns>As <see cref="Measure"/>.</returns>
	private int MeasureUnknown(ushort glyph, HashSet<ushort> path)
	{
		FontTable data = this.GetGlyph(glyph);

		if (data.Length == 0)
		{
			return 0;
		}

		if (data.Length < 10)
		{
			return TrueTypeGlyphs.Bad;
		}

		if (data.Int16(0) >= 0)
		{
			return TrueTypeGlyphs.FitsSimple(data) ? 0 : TrueTypeGlyphs.Bad;
		}

		List<(int At, ushort Glyph)> components;

		try
		{
			components = TrueTypeGlyphs.ReadComponents(data);
		}
		catch (FontFormatException)
		{
			return TrueTypeGlyphs.Bad;
		}

		_ = path.Add(glyph);
		int deepest = 0;

		foreach ((_, ushort component) in components)
		{
			// A component that's the glyph itself, or one above it, is a cycle, which no renderer could draw
			if (component >= this.GlyphCount || path.Contains(component))
			{
				deepest = TrueTypeGlyphs.Bad;

				break;
			}

			int height = this.Measure(component, path);

			if (height < 0)
			{
				deepest = height;

				break;
			}

			deepest = Math.Max(deepest, height + 1);
		}

		_ = path.Remove(glyph);

		return deepest > FontLimits.MaxCompositeDepth ? TrueTypeGlyphs.Bad : deepest;
	}
}
