using System.Text;

namespace Latiprimere.Documents.Fonts;

/// <summary>
/// A font's Unicode character map, its <c>cmap</c> subtable of format 4 or 12 (ADR 0089, D1): which glyph shows each
/// character.
/// </summary>
/// <remarks>
/// The fullest Unicode subtable is chosen: format 12, which reaches past the Basic Multilingual Plane, before format 4;
/// Windows's encodings before the Unicode platform's. Format 14's variation sequences, and symbol and Macintosh
/// encodings, aren't used. Lookups search the subtable as it is in the file, its arrays checked when it's read, so a
/// large CJK map costs nothing to load.
/// </remarks>
internal sealed class CharacterMap
{
	private readonly FontTable subtable;  // The chosen subtable, to the end of the cmap table
	private readonly int format;          // 4 or 12
	private readonly int count;           // Format 4's segments, or format 12's groups
	private readonly int glyphCount;      // The font's glyphs; a code past them is taken as missing

	/// <summary>
	/// Initialises a new instance of the <see cref="CharacterMap"/> class.
	/// </summary>
	/// <param name="subtable">The subtable.</param>
	/// <param name="format">Its format.</param>
	/// <param name="count">Its segments or groups.</param>
	/// <param name="glyphCount">The font's glyphs.</param>
	private CharacterMap(FontTable subtable, int format, int count, int glyphCount)
	{
		this.subtable = subtable;
		this.format = format;
		this.count = count;
		this.glyphCount = glyphCount;
	}

	/// <summary>Gets the subtable's format, 4 or 12.</summary>
	public int Format
	{
		get
		{
			return this.format;
		}
	}

	/// <summary>
	/// Reads a font's character map.
	/// </summary>
	/// <param name="cmap">Its <c>cmap</c> table.</param>
	/// <param name="glyphCount">How many glyphs it has.</param>
	/// <returns>The map, or <see langword="null"/> if it has no Unicode subtable of format 4 or 12.</returns>
	/// <exception cref="FontFormatException">The table is damaged.</exception>
	public static CharacterMap? Read(FontTable cmap, int glyphCount)
	{
		// Header: version, numTables, then records of platformID, encodingID and a 32-bit offset
		ushort tableCount = cmap.UInt16(2);
		cmap.Require(4, (long)tableCount * 8);
		CharacterMap? best = null;
		int bestRank = int.MaxValue;

		for (int record = 0; record < tableCount; record++)
		{
			long at = 4 + ((long)record * 8);
			ushort platform = cmap.UInt16(at);
			ushort encoding = cmap.UInt16(at + 2);
			uint offset = cmap.UInt32(at + 4);
			int platformRank = CharacterMap.RankEncoding(platform, encoding);

			if (platformRank < 0 || offset >= cmap.Length)
			{
				continue;
			}

			FontTable candidate = cmap.Slice(offset);
			ushort format = candidate.UInt16(0);

			if (format is not (4 or 12))
			{
				continue;
			}

			// Format 12 before format 4, then the encodings' own order
			int rank = ((format == 12 ? 0 : 1) * 10) + platformRank;

			if (rank < bestRank)
			{
				best = format == 12 ? CharacterMap.ReadFormat12(candidate, glyphCount) : CharacterMap.ReadFormat4(candidate, glyphCount);
				bestRank = rank;
			}
		}

		return best;
	}

	/// <summary>
	/// Finds the glyph that shows a character.
	/// </summary>
	/// <param name="character">The character.</param>
	/// <returns>The glyph, or 0, the missing glyph, if the font hasn't got one.</returns>
	public ushort Lookup(Rune character)
	{
		try
		{
			int glyph = this.format == 12 ? this.LookupFormat12(character.Value) : this.LookupFormat4(character.Value);

			return glyph > 0 && glyph < this.glyphCount ? (ushort)glyph : (ushort)0;
		}
		catch (FontFormatException)
		{
			// Format 4's glyph array is reached through offsets that can only be checked as they're used
			return 0;
		}
	}

	/// <summary>
	/// Ranks a subtable's platform and encoding: Windows's full and BMP Unicode first, then the Unicode platform's.
	/// </summary>
	/// <param name="platform">Its platform.</param>
	/// <param name="encoding">Its encoding.</param>
	/// <returns>The rank, lower first, or -1 for one that isn't Unicode.</returns>
	private static int RankEncoding(ushort platform, ushort encoding)
	{
		return (platform, encoding) switch
		{
			(3, 10)                => 0,
			(3, 1)                 => 1,
			(0, 4) or (0, 6)       => 2,
			(0, 3)                 => 3,
			(0, 0) or (0, 1) or (0, 2) => 4,
			_                      => -1
		};
	}

	/// <summary>
	/// Reads a format 4 subtable: segments of the Basic Multilingual Plane, each mapped by a delta or a glyph array.
	/// </summary>
	/// <param name="subtable">The subtable, to the end of the cmap table.</param>
	/// <param name="glyphCount">The font's glyphs.</param>
	/// <returns>The map.</returns>
	private static CharacterMap ReadFormat4(FontTable subtable, int glyphCount)
	{
		// format, length, language, segCountX2, searchRange, entrySelector, rangeShift, then endCode, a pad,
		// startCode, idDelta and idRangeOffset. Its 16-bit length overflows in large fonts, so the arrays are
		// checked against the cmap table's end instead, as other readers do
		int segments = subtable.UInt16(6) / 2;
		subtable.Require(14, ((long)segments * 8) + 2);

		return new CharacterMap(subtable, 4, segments, glyphCount);
	}

	/// <summary>
	/// Reads a format 12 subtable: groups of characters mapped to consecutive glyphs.
	/// </summary>
	/// <param name="subtable">The subtable, to the end of the cmap table.</param>
	/// <param name="glyphCount">The font's glyphs.</param>
	/// <returns>The map.</returns>
	private static CharacterMap ReadFormat12(FontTable subtable, int glyphCount)
	{
		// format, reserved, length, language, numGroups, then groups of startCharCode, endCharCode, startGlyphID
		uint groups = subtable.UInt32(12);
		subtable.Require(16, (long)groups * 12);

		return new CharacterMap(subtable, 12, (int)groups, glyphCount);
	}

	/// <summary>
	/// Looks a character up in a format 4 subtable.
	/// </summary>
	/// <param name="character">The character's code point.</param>
	/// <returns>Its glyph, or 0.</returns>
	private int LookupFormat4(int character)
	{
		if (character > 0xFFFF)
		{
			return 0;
		}

		int segments = this.count;
		long endCodes = 14;
		long startCodes = endCodes + (segments * 2) + 2;
		long deltas = startCodes + (segments * 2);
		long rangeOffsets = deltas + (segments * 2);

		// The first segment whose end is at or after the character
		int low = 0;
		int high = segments - 1;
		int found = -1;

		while (low <= high)
		{
			int middle = low + ((high - low) / 2);

			if (this.subtable.UInt16(endCodes + (middle * 2)) >= character)
			{
				found = middle;
				high = middle - 1;
			}
			else
			{
				low = middle + 1;
			}
		}

		if (found < 0)
		{
			return 0;
		}

		ushort start = this.subtable.UInt16(startCodes + (found * 2));

		if (start > character)
		{
			return 0;
		}

		short delta = this.subtable.Int16(deltas + (found * 2));
		long rangeOffsetAt = rangeOffsets + (found * 2);
		ushort rangeOffset = this.subtable.UInt16(rangeOffsetAt);

		if (rangeOffset == 0)
		{
			return (character + delta) & 0xFFFF;
		}

		// The glyph array is reached from the idRangeOffset entry itself
		ushort glyph = this.subtable.UInt16(rangeOffsetAt + rangeOffset + ((character - start) * 2));

		return glyph == 0 ? 0 : (glyph + delta) & 0xFFFF;
	}

	/// <summary>
	/// Looks a character up in a format 12 subtable.
	/// </summary>
	/// <param name="character">The character's code point.</param>
	/// <returns>Its glyph, or 0.</returns>
	private int LookupFormat12(int character)
	{
		int low = 0;
		int high = this.count - 1;

		while (low <= high)
		{
			int middle = low + ((high - low) / 2);
			long group = 16 + ((long)middle * 12);
			uint start = this.subtable.UInt32(group);
			uint end = this.subtable.UInt32(group + 4);

			if ((uint)character < start)
			{
				high = middle - 1;
			}
			else if ((uint)character > end)
			{
				low = middle + 1;
			}
			else
			{
				long glyph = this.subtable.UInt32(group + 8) + ((long)character - start);

				return glyph <= ushort.MaxValue ? (int)glyph : 0;
			}
		}

		return 0;
	}
}
