using System.Buffers.Binary;
using System.Text;

namespace Latiprimere.Documents.Fonts;

/// <summary>
/// Makes a CFF font's program for a PDF (ADR 0089, D4): a CID-keyed CFF, as a <c>CIDFontType0</c>'s
/// <c>FontFile3</c> holds it, with the glyphs a document used, their font dictionaries, and the subroutines they call.
/// </summary>
/// <remarks>
/// <para>
/// A name-keyed font is made CID-keyed, with one font dictionary, its Private DICT; a CID-keyed font keeps the font
/// dictionaries its glyphs use, each with its Private DICT. The ROS is <c>Adobe-Identity-0</c>, and each glyph's CID is
/// the code the PDF shows it by.
/// </para>
/// <para>
/// A subroutine no glyph kept calls is left as a lone <c>return</c>, a byte, so every subroutine keeps its number, and
/// the charstrings, which call subroutines by number, are copied as the font has them, never rewritten.
/// </para>
/// </remarks>
internal static class CffSubsetter
{
	private const int StandardStrings = 391;  // The SIDs of CFF's standard strings, before the font's own
	private static readonly byte[] Return = [11];
	private static readonly byte[] EndChar = [14];

	/// <summary>
	/// Makes a subset: the glyphs used, glyph <c>n</c> of the subset being CID <c>n</c>.
	/// </summary>
	/// <param name="cff">The font's CFF table, read.</param>
	/// <param name="glyphs">The glyphs used, in the order of their codes; the first is glyph 0.</param>
	/// <returns>The CFF.</returns>
	public static byte[] Write(CffFont cff, IReadOnlyList<ushort> glyphs)
	{
		ArgumentNullException.ThrowIfNull(cff);
		ArgumentNullException.ThrowIfNull(glyphs);

		ushort[] cids = Enumerable.Range(0, glyphs.Count).Select(cid => (ushort)cid).ToArray();

		return CffSubsetter.Write(cff, glyphs, cids, keepEverything: false);
	}

	/// <summary>
	/// Makes the whole font, for one whose licence forbids subsetting it: every glyph, in the font's order, and every
	/// subroutine; the glyphs used have their codes as CIDs, and the rest the CIDs after them.
	/// </summary>
	/// <param name="cff">The font's CFF table, read.</param>
	/// <param name="glyphs">The glyphs used, in the order of their codes; the first is glyph 0.</param>
	/// <returns>The CFF.</returns>
	public static byte[] WriteWhole(CffFont cff, IReadOnlyList<ushort> glyphs)
	{
		ArgumentNullException.ThrowIfNull(cff);
		ArgumentNullException.ThrowIfNull(glyphs);

		ushort[] cids = new ushort[cff.GlyphCount];
		bool[] isUsed = new bool[cff.GlyphCount];

		for (int code = 0; code < glyphs.Count; code++)
		{
			if (glyphs[code] < cff.GlyphCount)
			{
				cids[glyphs[code]] = (ushort)code;
				isUsed[glyphs[code]] = true;
			}
		}

		int next = glyphs.Count;

		for (int glyph = 0; glyph < cff.GlyphCount; glyph++)
		{
			if (!isUsed[glyph])
			{
				cids[glyph] = (ushort)Math.Min(next++, ushort.MaxValue);
			}
		}

		List<ushort> order = Enumerable.Range(0, cff.GlyphCount).Select(glyph => (ushort)glyph).ToList();

		return CffSubsetter.Write(cff, order, cids, keepEverything: true);
	}

	/// <summary>
	/// Writes a CID-keyed CFF.
	/// </summary>
	/// <param name="cff">The font's CFF table.</param>
	/// <param name="order">Its glyphs, in the font's numbering, in the order the CFF holds them.</param>
	/// <param name="cids">Each of those glyphs' CID.</param>
	/// <param name="keepEverything">Whether every subroutine is kept, rather than those the glyphs call.</param>
	/// <returns>The CFF.</returns>
	private static byte[] Write(CffFont cff, IReadOnlyList<ushort> order, ushort[] cids, bool keepEverything)
	{
		// Each glyph's font dictionary, renumbered in the order first used; and the subroutines the glyphs call
		List<int> dictionaries = new List<int>();
		byte[] selected = new byte[order.Count];
		HashSet<int> globals = new HashSet<int>();
		Dictionary<int, HashSet<int>> locals = new Dictionary<int, HashSet<int>>();
		List<byte[]> charStrings = new List<byte[]>(order.Count);

		for (int index = 0; index < order.Count; index++)
		{
			ushort glyph = order[index];
			int dictionary = cff.GetFontDictionary(glyph);
			bool isUsable = cff.IsUsable(glyph);

			if (dictionary < 0)
			{
				dictionary = cff.GetFontDictionary(0) >= 0 ? cff.GetFontDictionary(0) : 0;
			}

			if (!dictionaries.Contains(dictionary))
			{
				dictionaries.Add(dictionary);
				locals[dictionary] = new HashSet<int>();
			}

			selected[index] = (byte)dictionaries.IndexOf(dictionary);

			// A glyph that can't be drawn is written empty, so no reader runs its charstring
			charStrings.Add(isUsable ? cff.CharStrings.Get(glyph).Span.ToArray() : CffSubsetter.EndChar);

			if (isUsable && !keepEverything)
			{
				cff.CollectSubroutines(glyph, globals, locals[dictionary]);
			}
		}

		byte[] globalIndex = CffSubsetter.WriteSubroutines(cff.GlobalSubroutines, keepEverything ? null : globals);

		// Strings: the font's own, which its Font DICTs may name, then the ROS's registry and ordering
		List<byte[]> strings = Enumerable.Range(0, cff.Strings.Count).Select(index => cff.Strings.Get(index).Span.ToArray()).ToList();
		int adobe = CffSubsetter.StandardStrings + strings.Count;
		strings.Add(Encoding.ASCII.GetBytes("Adobe"));
		strings.Add(Encoding.ASCII.GetBytes("Identity"));
		byte[] stringIndex = CffSubsetter.WriteIndex(strings);
		byte[] nameIndex = CffSubsetter.WriteIndex([cff.Name.Span.ToArray()]);
		byte[] charset = CffSubsetter.WriteCharset(cids, order.Count);
		byte[] fontSelect = CffSubsetter.WriteFontSelect(selected);
		byte[] charStringIndex = CffSubsetter.WriteIndex(charStrings);
		int cidCount = order.Count == 0 ? 1 : cids.Take(order.Count).Max() + 1;

		// The private dictionaries, each followed by its local subroutines, whose offset is from the DICT's start
		List<(byte[] Dictionary, byte[] Subroutines)> privates = new List<(byte[] Dictionary, byte[] Subroutines)>();

		foreach (int dictionary in dictionaries)
		{
			CffFont.FontDictionary font = cff.FontDictionaries[dictionary];
			byte[]? subroutines = font.Subroutines is null ? null : CffSubsetter.WriteSubroutines(font.Subroutines, keepEverything ? null : locals[dictionary]);
			privates.Add(CffSubsetter.WritePrivate(font.Private, subroutines));
		}

		// Offsets are written in five bytes, so the Top DICT's size is known before them
		byte[] topDictionary = CffSubsetter.WriteTop(cff.Top, adobe, cidCount, 0, 0, 0, 0);
		int afterTop = 4 + nameIndex.Length + CffSubsetter.WriteIndex([topDictionary]).Length + stringIndex.Length + globalIndex.Length;
		int charsetAt = afterTop;
		int fontSelectAt = charsetAt + charset.Length;
		int charStringsAt = fontSelectAt + fontSelect.Length;
		int fontArrayAt = charStringsAt + charStringIndex.Length;
		int privateAt = fontArrayAt + CffSubsetter.WriteIndex(CffSubsetter.WriteFontDictionaries(cff, dictionaries, privates, 0)).Length;
		byte[] fontArray = CffSubsetter.WriteIndex(CffSubsetter.WriteFontDictionaries(cff, dictionaries, privates, privateAt));
		topDictionary = CffSubsetter.WriteTop(cff.Top, adobe, cidCount, charsetAt, fontSelectAt, charStringsAt, fontArrayAt);

		using MemoryStream output = new MemoryStream();
		output.Write([1, 0, 4, 4]);
		output.Write(nameIndex);
		output.Write(CffSubsetter.WriteIndex([topDictionary]));
		output.Write(stringIndex);
		output.Write(globalIndex);
		output.Write(charset);
		output.Write(fontSelect);
		output.Write(charStringIndex);
		output.Write(fontArray);

		foreach ((byte[] dictionary, byte[] subroutines) in privates)
		{
			output.Write(dictionary);
			output.Write(subroutines);
		}

		return output.ToArray();
	}

	/// <summary>
	/// Writes the Top DICT: the ROS first, as a CID-keyed font's must be; the CID count; the font's matrix and bounding
	/// box, as it has them; and the offsets.
	/// </summary>
	/// <param name="top">The font's Top DICT.</param>
	/// <param name="adobe">The SID of <c>Adobe</c>; <c>Identity</c>'s is the next.</param>
	/// <param name="cidCount">How many CIDs there are.</param>
	/// <param name="charset">Where the charset is.</param>
	/// <param name="fontSelect">Where FDSelect is.</param>
	/// <param name="charStrings">Where the CharStrings INDEX is.</param>
	/// <param name="fontArray">Where the FDArray INDEX is.</param>
	/// <returns>The DICT.</returns>
	private static byte[] WriteTop(CffDict top, int adobe, int cidCount, int charset, int fontSelect, int charStrings, int fontArray)
	{
		using MemoryStream dictionary = new MemoryStream();
		CffSubsetter.WriteInteger(dictionary, adobe);
		CffSubsetter.WriteInteger(dictionary, adobe + 1);
		CffSubsetter.WriteInteger(dictionary, 0);
		dictionary.Write([12, 30]);
		CffSubsetter.WriteInteger(dictionary, cidCount);
		dictionary.Write([12, 34]);

		// FontMatrix and FontBBox, copied as the font writes them
		foreach (CffDict.Entry entry in top.Entries.Where(entry => entry.Operation is 1207 or 5))
		{
			dictionary.Write(entry.Bytes.Span);
		}

		CffSubsetter.WriteOffset(dictionary, charset);
		dictionary.WriteByte(15);
		CffSubsetter.WriteOffset(dictionary, fontSelect);
		dictionary.Write([12, 37]);
		CffSubsetter.WriteOffset(dictionary, fontArray);
		dictionary.Write([12, 36]);
		CffSubsetter.WriteOffset(dictionary, charStrings);
		dictionary.WriteByte(17);

		return dictionary.ToArray();
	}

	/// <summary>
	/// Writes the Font DICTs: a CID-keyed font's own, without their Private operator, or none for a name-keyed font;
	/// each then given its Private DICT's size and offset.
	/// </summary>
	/// <param name="cff">The font's CFF table.</param>
	/// <param name="dictionaries">The font dictionaries kept, in their new order.</param>
	/// <param name="privates">Their Private DICTs, each with its subroutines after it.</param>
	/// <param name="privateAt">Where the first Private DICT is.</param>
	/// <returns>The Font DICTs.</returns>
	private static List<byte[]> WriteFontDictionaries(CffFont cff, List<int> dictionaries, List<(byte[] Dictionary, byte[] Subroutines)> privates, int privateAt)
	{
		List<byte[]> fonts = new List<byte[]>();
		int at = privateAt;

		for (int index = 0; index < dictionaries.Count; index++)
		{
			using MemoryStream font = new MemoryStream();
			CffDict? original = cff.FontDictionaries[dictionaries[index]].Font;

			foreach (CffDict.Entry entry in original?.Entries.Where(entry => entry.Operation != 18) ?? [])
			{
				font.Write(entry.Bytes.Span);
			}

			CffSubsetter.WriteOffset(font, privates[index].Dictionary.Length);
			CffSubsetter.WriteOffset(font, at);
			font.WriteByte(18);
			fonts.Add(font.ToArray());
			at += privates[index].Dictionary.Length + privates[index].Subroutines.Length;
		}

		return fonts;
	}

	/// <summary>
	/// Writes a Private DICT, its own Subrs offset, if it has subroutines, pointing just after it, and the subroutines.
	/// </summary>
	/// <param name="original">The font's Private DICT.</param>
	/// <param name="subroutines">The subroutines' INDEX, or <see langword="null"/>.</param>
	/// <returns>The DICT, and the subroutines, empty if there are none.</returns>
	private static (byte[] Dictionary, byte[] Subroutines) WritePrivate(CffDict original, byte[]? subroutines)
	{
		using MemoryStream dictionary = new MemoryStream();

		foreach (CffDict.Entry entry in original.Entries.Where(entry => entry.Operation != 19))
		{
			dictionary.Write(entry.Bytes.Span);
		}

		if (subroutines is not null)
		{
			// Its own length, the six bytes of this entry included
			CffSubsetter.WriteOffset(dictionary, (int)dictionary.Length + 6);
			dictionary.WriteByte(19);
		}

		return (dictionary.ToArray(), subroutines ?? []);
	}

	/// <summary>
	/// Writes subroutines: those called as the font has them, the rest as a lone <c>return</c>.
	/// </summary>
	/// <param name="subroutines">The font's subroutines.</param>
	/// <param name="used">The ones called, or <see langword="null"/> to keep every one.</param>
	/// <returns>Their INDEX.</returns>
	private static byte[] WriteSubroutines(CffIndex subroutines, HashSet<int>? used)
	{
		List<byte[]> items = new List<byte[]>(subroutines.Count);

		for (int index = 0; index < subroutines.Count; index++)
		{
			items.Add(used is null || used.Contains(index) ? subroutines.Get(index).Span.ToArray() : CffSubsetter.Return);
		}

		return CffSubsetter.WriteIndex(items);
	}

	/// <summary>
	/// Writes the charset, format 2: each run of glyphs with consecutive CIDs, after glyph 0's, which is always 0.
	/// </summary>
	/// <param name="cids">Each glyph's CID.</param>
	/// <param name="glyphCount">How many glyphs there are.</param>
	/// <returns>The charset.</returns>
	private static byte[] WriteCharset(ushort[] cids, int glyphCount)
	{
		using MemoryStream charset = new MemoryStream();
		charset.WriteByte(2);
		int glyph = 1;

		while (glyph < glyphCount)
		{
			int run = 0;

			while (glyph + run + 1 < glyphCount && run < ushort.MaxValue && cids[glyph + run + 1] == cids[glyph + run] + 1)
			{
				run++;
			}

			CffSubsetter.WriteCard16(charset, cids[glyph]);
			CffSubsetter.WriteCard16(charset, run);
			glyph += run + 1;
		}

		return charset.ToArray();
	}

	/// <summary>
	/// Writes FDSelect, format 3: each run of glyphs with the same font dictionary, then the glyph count.
	/// </summary>
	/// <param name="selected">Each glyph's font dictionary.</param>
	/// <returns>The FDSelect.</returns>
	private static byte[] WriteFontSelect(byte[] selected)
	{
		List<(int First, byte Dictionary)> ranges = new List<(int First, byte Dictionary)>();

		for (int glyph = 0; glyph < selected.Length; glyph++)
		{
			if (glyph == 0 || selected[glyph] != selected[glyph - 1])
			{
				ranges.Add((glyph, selected[glyph]));
			}
		}

		using MemoryStream fontSelect = new MemoryStream();
		fontSelect.WriteByte(3);
		CffSubsetter.WriteCard16(fontSelect, ranges.Count);

		foreach ((int first, byte dictionary) in ranges)
		{
			CffSubsetter.WriteCard16(fontSelect, first);
			fontSelect.WriteByte(dictionary);
		}

		CffSubsetter.WriteCard16(fontSelect, selected.Length);

		return fontSelect.ToArray();
	}

	/// <summary>
	/// Writes an INDEX, its offsets as short as its data allows.
	/// </summary>
	/// <param name="items">Its items.</param>
	/// <returns>The INDEX.</returns>
	private static byte[] WriteIndex(List<byte[]> items)
	{
		using MemoryStream index = new MemoryStream();
		CffSubsetter.WriteCard16(index, items.Count);

		if (items.Count == 0)
		{
			return index.ToArray();
		}

		long last = 1 + items.Sum(item => (long)item.Length);
		int size = last <= 0xFF ? 1 : last <= 0xFFFF ? 2 : last <= 0xFFFFFF ? 3 : 4;
		index.WriteByte((byte)size);
		long offset = 1;

		for (int item = 0; item <= items.Count; item++)
		{
			for (int part = size - 1; part >= 0; part--)
			{
				index.WriteByte((byte)(offset >> (8 * part)));
			}

			offset += item < items.Count ? items[item].Length : 0;
		}

		foreach (byte[] item in items)
		{
			index.Write(item);
		}

		return index.ToArray();
	}

	/// <summary>
	/// Writes a DICT integer operand in its shortest form.
	/// </summary>
	/// <param name="output">Where to.</param>
	/// <param name="value">The integer.</param>
	private static void WriteInteger(MemoryStream output, int value)
	{
		if (value is >= -107 and <= 107)
		{
			output.WriteByte((byte)(value + 139));
		}
		else if (value is >= -32768 and <= 32767)
		{
			output.WriteByte(28);
			CffSubsetter.WriteCard16(output, (ushort)(short)value);
		}
		else
		{
			CffSubsetter.WriteOffset(output, value);
		}
	}

	/// <summary>
	/// Writes a DICT integer operand in five bytes, as offsets are, so their size doesn't depend on their value.
	/// </summary>
	/// <param name="output">Where to.</param>
	/// <param name="value">The integer.</param>
	private static void WriteOffset(MemoryStream output, int value)
	{
		Span<byte> bytes = stackalloc byte[5];
		bytes[0] = 29;
		BinaryPrimitives.WriteInt32BigEndian(bytes[1..], value);
		output.Write(bytes);
	}

	/// <summary>
	/// Writes a two-byte number.
	/// </summary>
	/// <param name="output">Where to.</param>
	/// <param name="value">The number.</param>
	private static void WriteCard16(MemoryStream output, int value)
	{
		output.WriteByte((byte)(value >> 8));
		output.WriteByte((byte)value);
	}
}
