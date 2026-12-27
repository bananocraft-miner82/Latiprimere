using System.Buffers.Binary;
using System.Text;

namespace Latiprimere.Documents.Tests.Fonts;

/// <summary>
/// Builds small TrueType and OpenType files for the font reader's tests (ADR 0089, D13): a few glyphs, a character map,
/// metrics, names, an embedding licence and kerning, each table's shape chosen by the test, so every case the reader
/// handles can be made without a font file under someone else's licence.
/// </summary>
/// <remarks>
/// Glyph 0 is always the missing glyph. TrueType's simple glyphs are one point, enough for their header's bounds; CFF's
/// are rectangles, written by <see cref="TestCffBuilder"/>; CFF2 and bitmap tables are placeholders, as only which
/// outlines a font has is read from them.
/// </remarks>
internal sealed class TestFontBuilder
{
	/// <summary>Gets or sets the font's units per em.</summary>
	public int UnitsPerEm { get; set; } = 1000;

	/// <summary>Gets the glyphs after the missing glyph, which is 500 units wide and empty.</summary>
	public List<Glyph> Glyphs { get; } = new List<Glyph>();

	/// <summary>Gets which glyph shows each character, by code point.</summary>
	public Dictionary<int, int> Characters { get; } = new Dictionary<int, int>();

	/// <summary>Gets or sets which character map subtables are written.</summary>
	public CharacterMaps CharacterMap { get; set; } = CharacterMaps.Format4;

	/// <summary>Gets or sets how many glyphs have their own advance in <c>hmtx</c>; the rest share the last. All of
	/// them when <see langword="null"/>.</summary>
	public int? LongMetrics { get; set; }

	/// <summary>Gets how a CFF font's table is written.</summary>
	public TestCffBuilder Cff { get; } = new TestCffBuilder();

	/// <summary>Gets or sets whether <c>loca</c> holds 32-bit offsets.</summary>
	public bool LongLocations { get; set; }

	/// <summary>Gets or sets the outlines the font says it has.</summary>
	public Outlines OutlineKind { get; set; } = Outlines.TrueType;

	/// <summary>Gets or sets <c>head</c>'s style bits.</summary>
	public ushort MacStyle { get; set; }

	/// <summary>Gets or sets <c>hhea</c>'s ascender.</summary>
	public short HheaAscender { get; set; } = 900;

	/// <summary>Gets or sets <c>hhea</c>'s descender.</summary>
	public short HheaDescender { get; set; } = -250;

	/// <summary>Gets or sets OS/2's version, or <see langword="null"/> for no OS/2 table.</summary>
	public int? Os2Version { get; set; } = 4;

	/// <summary>Gets or sets OS/2's length in bytes, cut short, or <see langword="null"/> for its version's.</summary>
	public int? Os2Length { get; set; }

	/// <summary>Gets or sets OS/2's embedding licence.</summary>
	public ushort FsType { get; set; }

	/// <summary>Gets or sets OS/2's style bits.</summary>
	public ushort FsSelection { get; set; }

	/// <summary>Gets or sets OS/2's weight.</summary>
	public ushort WeightClass { get; set; } = 400;

	/// <summary>Gets or sets OS/2's typographic ascender.</summary>
	public short TypoAscender { get; set; } = 800;

	/// <summary>Gets or sets OS/2's typographic descender.</summary>
	public short TypoDescender { get; set; } = -200;

	/// <summary>Gets or sets OS/2's x-height, from version 2.</summary>
	public short XHeight { get; set; } = 500;

	/// <summary>Gets or sets OS/2's cap height, from version 2.</summary>
	public short CapHeight { get; set; } = 700;

	/// <summary>Gets or sets whether the font has a <c>post</c> table.</summary>
	public bool HasPost { get; set; } = true;

	/// <summary>Gets or sets <c>post</c>'s italic angle.</summary>
	public double ItalicAngle { get; set; }

	/// <summary>Gets or sets <c>post</c>'s underline position, its top.</summary>
	public short UnderlinePosition { get; set; } = -50;

	/// <summary>Gets or sets <c>post</c>'s underline thickness.</summary>
	public short UnderlineThickness { get; set; } = 40;

	/// <summary>Gets or sets whether <c>post</c> says the font is fixed pitch.</summary>
	public bool IsFixedPitch { get; set; }

	/// <summary>Gets the names written on the Windows platform in US English, by name ID.</summary>
	public Dictionary<int, string> Names { get; } = new Dictionary<int, string>
	{
		[1] = "Test Sans",
		[2] = "Regular",
		[4] = "Test Sans Regular",
		[6] = "TestSans-Regular"
	};

	/// <summary>Gets the names written on the Macintosh platform, by name ID.</summary>
	public Dictionary<int, string> MacNames { get; } = new Dictionary<int, string>();

	/// <summary>Gets the GPOS kerning lookups, each of its subtables, under the <c>kern</c> feature.</summary>
	public List<List<PairSubtable>> KerningLookups { get; } = new List<List<PairSubtable>>();

	/// <summary>Gets or sets whether the kerning lookups are wrapped in extension lookups.</summary>
	public bool KerningThroughExtensions { get; set; }

	/// <summary>Gets or sets whether the <c>kern</c> feature is left out of the script list, so a reader finds it
	/// only in the feature list.</summary>
	public bool KerningWithoutScripts { get; set; }

	/// <summary>Gets or sets the script the <c>kern</c> feature is listed under.</summary>
	public string KerningScript { get; set; } = "DFLT";

	/// <summary>Gets the <c>kern</c> table's pairs, or none for no table.</summary>
	public List<(ushort First, ushort Second, short Value)> KernTablePairs { get; } = new List<(ushort First, ushort Second, short Value)>();

	/// <summary>Gets tables added as they are, such as <c>fvar</c>, or replacing one built.</summary>
	public Dictionary<string, byte[]> ExtraTables { get; } = new Dictionary<string, byte[]>(StringComparer.Ordinal);

	/// <summary>Gets the tags of tables left out.</summary>
	public HashSet<string> Omitted { get; } = new HashSet<string>(StringComparer.Ordinal);

	/// <summary>Which character map subtables are written.</summary>
	[Flags]
	internal enum CharacterMaps
	{
		/// <summary>None.</summary>
		None = 0,

		/// <summary>Format 4, Windows BMP Unicode (3, 1), for the Basic Multilingual Plane's characters.</summary>
		Format4 = 1,

		/// <summary>Format 12, Windows full Unicode (3, 10), for every character.</summary>
		Format12 = 2,

		/// <summary>Format 4, Windows symbol (3, 0), each character at U+F000 above it.</summary>
		Symbol = 4,

		/// <summary>Format 4, Unicode platform (0, 3).</summary>
		UnicodePlatform = 8
	}

	/// <summary>The outlines a font says it has.</summary>
	internal enum Outlines
	{
		/// <summary>TrueType: <c>glyf</c> and <c>loca</c>.</summary>
		TrueType,

		/// <summary>CFF, with the signature <c>OTTO</c>.</summary>
		Cff,

		/// <summary>CFF2, with the signature <c>OTTO</c>.</summary>
		Cff2,

		/// <summary>Bitmaps only, <c>EBDT</c> and <c>EBLC</c>.</summary>
		BitmapOnly
	}

	/// <summary>
	/// Adds a glyph for a character.
	/// </summary>
	/// <param name="character">The character's code point.</param>
	/// <param name="advance">Its advance width.</param>
	/// <param name="top">The top of its outline, or <see langword="null"/> for none, as a space has.</param>
	/// <returns>The glyph's index.</returns>
	public ushort Add(int character, ushort advance, short? top = 600)
	{
		this.Glyphs.Add(new Glyph(advance, top));
		ushort glyph = (ushort)this.Glyphs.Count;
		this.Characters[character] = glyph;

		return glyph;
	}

	/// <summary>
	/// Adds a composite glyph, its components each at the origin, for a character or for none.
	/// </summary>
	/// <param name="character">The character's code point, or -1 for a glyph no character maps to.</param>
	/// <param name="advance">Its advance width.</param>
	/// <param name="components">Its components' glyphs, which may be added after it.</param>
	/// <returns>The glyph's index.</returns>
	public ushort AddComposite(int character, ushort advance, params ushort[] components)
	{
		this.Glyphs.Add(new Glyph(advance, 600, components));
		ushort glyph = (ushort)this.Glyphs.Count;

		if (character >= 0)
		{
			this.Characters[character] = glyph;
		}

		return glyph;
	}

	/// <summary>
	/// Adds a glyph of given bytes, for damaged glyphs.
	/// </summary>
	/// <param name="character">The character's code point.</param>
	/// <param name="advance">Its advance width.</param>
	/// <param name="data">Its data in <c>glyf</c>.</param>
	/// <returns>The glyph's index.</returns>
	public ushort AddRaw(int character, ushort advance, byte[] data)
	{
		this.Glyphs.Add(new Glyph(advance, 600, Data: data));
		ushort glyph = (ushort)this.Glyphs.Count;
		this.Characters[character] = glyph;

		return glyph;
	}

	/// <summary>
	/// Builds the font file.
	/// </summary>
	/// <returns>Its bytes.</returns>
	public byte[] Build()
	{
		return TestFontBuilder.WriteFont(this.Signature, this.BuildTables());
	}

	/// <summary>
	/// Builds a collection of fonts.
	/// </summary>
	/// <param name="fonts">The fonts, in order.</param>
	/// <returns>The collection's bytes.</returns>
	public static byte[] BuildCollection(params TestFontBuilder[] fonts)
	{
		List<(uint Signature, List<(string Tag, byte[] Data)> Tables)> faces = fonts.Select(font => (font.Signature, font.BuildTables())).ToList();
		int directories = 12 + (4 * faces.Count);
		int[] directoryOffsets = new int[faces.Count];
		int position = directories;

		for (int face = 0; face < faces.Count; face++)
		{
			directoryOffsets[face] = position;
			position += 12 + (16 * faces[face].Tables.Count);
		}

		Writer file = new Writer();
		file.Tag("ttcf");
		file.UInt32(0x00010000);
		file.UInt32((uint)faces.Count);

		foreach (int offset in directoryOffsets)
		{
			file.UInt32((uint)offset);
		}

		List<byte[]> data = new List<byte[]>();

		foreach ((uint signature, List<(string Tag, byte[] Data)> tables) in faces)
		{
			position = TestFontBuilder.WriteDirectory(file, signature, tables, position, data);
		}

		foreach (byte[] table in data)
		{
			file.Bytes(table);
			file.Pad(4);
		}

		return file.ToArray();
	}

	/// <summary>
	/// Builds each table.
	/// </summary>
	/// <returns>The tables, by tag.</returns>
	public List<(string Tag, byte[] Data)> BuildTables()
	{
		Dictionary<string, byte[]> tables = new Dictionary<string, byte[]>(StringComparer.Ordinal)
		{
			["head"] = this.BuildHead(),
			["hhea"] = this.BuildHhea(),
			["maxp"] = this.BuildMaxp(),
			["hmtx"] = this.BuildHmtx(),
			["cmap"] = this.BuildCmap(),
			["name"] = this.BuildName()
		};

		if (this.Os2Version is not null)
		{
			tables["OS/2"] = this.BuildOs2();
		}

		if (this.HasPost)
		{
			tables["post"] = this.BuildPost();
		}

		switch (this.OutlineKind)
		{
			case Outlines.TrueType:
				(byte[] glyf, byte[] loca) = this.BuildGlyphs();
				tables["glyf"] = glyf;
				tables["loca"] = loca;
				break;
			case Outlines.Cff:
				tables["CFF "] = this.Cff.Build([(500, null), .. this.Glyphs.Select(glyph => (glyph.Advance, glyph.Top))]);
				break;
			case Outlines.Cff2:
				tables["CFF2"] = Encoding.ASCII.GetBytes("CFF2 placeholder");
				break;
			default:
				tables["EBDT"] = new byte[8];
				tables["EBLC"] = new byte[8];
				break;
		}

		if (this.KerningLookups.Count > 0)
		{
			tables["GPOS"] = this.BuildGpos();
		}

		if (this.KernTablePairs.Count > 0)
		{
			tables["kern"] = this.BuildKern();
		}

		foreach ((string tag, byte[] data) in this.ExtraTables)
		{
			tables[tag] = data;
		}

		return tables.Where(table => !this.Omitted.Contains(table.Key)).Select(table => (table.Key, table.Value)).ToList();
	}

	/// <summary>Gets the font's sfnt version.</summary>
	private uint Signature
	{
		get
		{
			return this.OutlineKind is Outlines.Cff or Outlines.Cff2 ? 0x4F54544Fu : 0x00010000u;
		}
	}

	/// <summary>Gets how many glyphs there are, the missing glyph included.</summary>
	private int GlyphCount
	{
		get
		{
			return this.Glyphs.Count + 1;
		}
	}

	/// <summary>
	/// Writes a single font file.
	/// </summary>
	/// <param name="signature">Its sfnt version.</param>
	/// <param name="tables">Its tables.</param>
	/// <returns>Its bytes.</returns>
	public static byte[] WriteFont(uint signature, List<(string Tag, byte[] Data)> tables)
	{
		Writer file = new Writer();
		List<byte[]> data = new List<byte[]>();
		_ = TestFontBuilder.WriteDirectory(file, signature, tables, 12 + (16 * tables.Count), data);

		foreach (byte[] table in data)
		{
			file.Bytes(table);
			file.Pad(4);
		}

		return file.ToArray();
	}

	/// <summary>
	/// Writes an offset table and its records, the tables sorted by tag, each placed from a position.
	/// </summary>
	/// <param name="file">Where it goes.</param>
	/// <param name="signature">The sfnt version.</param>
	/// <param name="tables">The tables.</param>
	/// <param name="position">Where the first table's data will be.</param>
	/// <param name="data">Where the tables' data is added, in order.</param>
	/// <returns>Where the data after them will be.</returns>
	private static int WriteDirectory(Writer file, uint signature, List<(string Tag, byte[] Data)> tables, int position, List<byte[]> data)
	{
		List<(string Tag, byte[] Data)> sorted = tables.OrderBy(table => table.Tag, StringComparer.Ordinal).ToList();
		int power = 1;
		int exponent = 0;

		while (power * 2 <= sorted.Count)
		{
			power *= 2;
			exponent++;
		}

		file.UInt32(signature);
		file.UInt16((ushort)sorted.Count);
		file.UInt16((ushort)(power * 16));
		file.UInt16((ushort)exponent);
		file.UInt16((ushort)((sorted.Count * 16) - (power * 16)));

		foreach ((string tag, byte[] table) in sorted)
		{
			uint checksum = 0;

			for (int index = 0; index < table.Length; index += 4)
			{
				byte[] word = new byte[4];
				Array.Copy(table, index, word, 0, Math.Min(4, table.Length - index));
				checksum += BinaryPrimitives.ReadUInt32BigEndian(word);
			}

			file.Tag(tag);
			file.UInt32(checksum);
			file.UInt32((uint)position);
			file.UInt32((uint)table.Length);
			data.Add(table);
			position += (table.Length + 3) & ~3;
		}

		return position;
	}

	/// <summary>Builds <c>head</c>.</summary>
	/// <returns>The table.</returns>
	private byte[] BuildHead()
	{
		Writer head = new Writer();
		head.UInt32(0x00010000);
		head.UInt32(0x00010000);
		head.UInt32(0);
		head.UInt32(0x5F0F3CF5);
		head.UInt16(0x000B);
		head.UInt16((ushort)this.UnitsPerEm);
		head.Zeros(16);
		head.Int16(-50);
		head.Int16(-250);
		head.Int16(1000);
		head.Int16(900);
		head.UInt16(this.MacStyle);
		head.UInt16(8);
		head.Int16(2);
		head.Int16((short)(this.LongLocations ? 1 : 0));
		head.Int16(0);

		return head.ToArray();
	}

	/// <summary>Builds <c>hhea</c>.</summary>
	/// <returns>The table.</returns>
	private byte[] BuildHhea()
	{
		Writer hhea = new Writer();
		hhea.UInt32(0x00010000);
		hhea.Int16(this.HheaAscender);
		hhea.Int16(this.HheaDescender);
		hhea.Int16(0);
		hhea.UInt16(1000);
		hhea.Zeros(6);
		hhea.Int16(1);
		hhea.Int16(0);
		hhea.Zeros(12);
		hhea.UInt16((ushort)(this.LongMetrics ?? this.GlyphCount));

		return hhea.ToArray();
	}

	/// <summary>Builds <c>maxp</c>: version 0.5 for CFF, 1.0 for TrueType.</summary>
	/// <returns>The table.</returns>
	private byte[] BuildMaxp()
	{
		Writer maxp = new Writer();
		bool trueType = this.OutlineKind == Outlines.TrueType;
		maxp.UInt32(trueType ? 0x00010000u : 0x00005000u);
		maxp.UInt16((ushort)this.GlyphCount);

		if (trueType)
		{
			maxp.Zeros(26);
		}

		return maxp.ToArray();
	}

	/// <summary>Builds <c>hmtx</c>.</summary>
	/// <returns>The table.</returns>
	private byte[] BuildHmtx()
	{
		Writer hmtx = new Writer();
		int longMetrics = this.LongMetrics ?? this.GlyphCount;
		List<ushort> advances = [500, .. this.Glyphs.Select(glyph => glyph.Advance)];

		for (int glyph = 0; glyph < this.GlyphCount; glyph++)
		{
			if (glyph < longMetrics)
			{
				hmtx.UInt16(advances[glyph]);
			}

			hmtx.Int16(0);
		}

		return hmtx.ToArray();
	}

	/// <summary>Builds <c>cmap</c> with the subtables chosen.</summary>
	/// <returns>The table.</returns>
	private byte[] BuildCmap()
	{
		List<(ushort Platform, ushort Encoding, byte[] Subtable)> subtables = new List<(ushort Platform, ushort Encoding, byte[] Subtable)>();
		Dictionary<int, int> basic = this.Characters.Where(pair => pair.Key <= 0xFFFF).ToDictionary(pair => pair.Key, pair => pair.Value);

		if (this.CharacterMap.HasFlag(CharacterMaps.UnicodePlatform))
		{
			subtables.Add((0, 3, TestFontBuilder.BuildFormat4(basic)));
		}

		if (this.CharacterMap.HasFlag(CharacterMaps.Symbol))
		{
			subtables.Add((3, 0, TestFontBuilder.BuildFormat4(basic.Where(pair => pair.Key < 0x100).ToDictionary(pair => pair.Key + 0xF000, pair => pair.Value))));
		}

		if (this.CharacterMap.HasFlag(CharacterMaps.Format4))
		{
			subtables.Add((3, 1, TestFontBuilder.BuildFormat4(basic)));
		}

		if (this.CharacterMap.HasFlag(CharacterMaps.Format12))
		{
			subtables.Add((3, 10, this.BuildFormat12()));
		}

		Writer cmap = new Writer();
		cmap.UInt16(0);
		cmap.UInt16((ushort)subtables.Count);
		int offset = 4 + (8 * subtables.Count);

		foreach ((ushort platform, ushort encoding, byte[] subtable) in subtables)
		{
			cmap.UInt16(platform);
			cmap.UInt16(encoding);
			cmap.UInt32((uint)offset);
			offset += subtable.Length;
		}

		foreach ((_, _, byte[] subtable) in subtables)
		{
			cmap.Bytes(subtable);
		}

		return cmap.ToArray();
	}

	/// <summary>
	/// Builds a format 4 subtable: a segment for each run of consecutive characters, mapped by a delta where their
	/// glyphs are consecutive too, and through the glyph array where they aren't, then the closing 0xFFFF.
	/// </summary>
	/// <param name="characters">The characters and their glyphs.</param>
	/// <returns>The subtable.</returns>
	private static byte[] BuildFormat4(Dictionary<int, int> characters)
	{
		List<int> codes = characters.Keys.Where(code => code < 0xFFFF).Order().ToList();
		List<(int Start, int End)> segments = new List<(int Start, int End)>();

		foreach (int code in codes)
		{
			if (segments.Count > 0 && segments[^1].End == code - 1)
			{
				segments[^1] = (segments[^1].Start, code);
			}
			else
			{
				segments.Add((code, code));
			}
		}

		segments.Add((0xFFFF, 0xFFFF));
		int count = segments.Count;
		List<ushort> glyphArray = new List<ushort>();
		ushort[] deltas = new ushort[count];
		ushort[] rangeOffsets = new ushort[count];

		for (int segment = 0; segment < count - 1; segment++)
		{
			(int start, int end) = segments[segment];
			bool consecutive = Enumerable.Range(start, end - start + 1).All(code => characters[code] - characters[start] == code - start);

			if (consecutive)
			{
				deltas[segment] = (ushort)((characters[start] - start) & 0xFFFF);
			}
			else
			{
				// From this segment's idRangeOffset entry to its first glyph in the array after all the entries
				rangeOffsets[segment] = (ushort)(((count - segment) * 2) + (glyphArray.Count * 2));
				glyphArray.AddRange(Enumerable.Range(start, end - start + 1).Select(code => (ushort)characters[code]));
			}
		}

		deltas[count - 1] = 1;
		Writer table = new Writer();
		table.UInt16(4);
		table.UInt16((ushort)(16 + (count * 8) + (glyphArray.Count * 2)));
		table.UInt16(0);
		table.UInt16((ushort)(count * 2));
		table.Zeros(6);
		segments.ForEach(segment => table.UInt16((ushort)segment.End));
		table.UInt16(0);
		segments.ForEach(segment => table.UInt16((ushort)segment.Start));
		deltas.ToList().ForEach(table.UInt16);
		rangeOffsets.ToList().ForEach(table.UInt16);
		glyphArray.ForEach(table.UInt16);

		return table.ToArray();
	}

	/// <summary>Builds a format 12 subtable: a group for each run of consecutive characters and glyphs.</summary>
	/// <returns>The subtable.</returns>
	private byte[] BuildFormat12()
	{
		List<(int Start, int End, int Glyph)> groups = new List<(int Start, int End, int Glyph)>();

		foreach ((int code, int glyph) in this.Characters.OrderBy(pair => pair.Key))
		{
			if (groups.Count > 0 && groups[^1].End == code - 1 && groups[^1].Glyph + (code - groups[^1].Start) == glyph)
			{
				groups[^1] = (groups[^1].Start, code, groups[^1].Glyph);
			}
			else
			{
				groups.Add((code, code, glyph));
			}
		}

		Writer table = new Writer();
		table.UInt16(12);
		table.UInt16(0);
		table.UInt32((uint)(16 + (groups.Count * 12)));
		table.UInt32(0);
		table.UInt32((uint)groups.Count);

		foreach ((int start, int end, int glyph) in groups)
		{
			table.UInt32((uint)start);
			table.UInt32((uint)end);
			table.UInt32((uint)glyph);
		}

		return table.ToArray();
	}

	/// <summary>Builds <c>name</c>, Windows names then Macintosh ones.</summary>
	/// <returns>The table.</returns>
	private byte[] BuildName()
	{
		List<(ushort Platform, ushort Encoding, ushort Language, ushort Id, byte[] Value)> records =
		[
			.. this.MacNames.Select(pair => ((ushort)1, (ushort)0, (ushort)0, (ushort)pair.Key, Encoding.ASCII.GetBytes(pair.Value))),
			.. this.Names.Select(pair => ((ushort)3, (ushort)1, (ushort)0x0409, (ushort)pair.Key, Encoding.BigEndianUnicode.GetBytes(pair.Value)))
		];

		Writer name = new Writer();
		name.UInt16(0);
		name.UInt16((ushort)records.Count);
		name.UInt16((ushort)(6 + (12 * records.Count)));
		int offset = 0;

		foreach ((ushort platform, ushort encoding, ushort language, ushort id, byte[] value) in records)
		{
			name.UInt16(platform);
			name.UInt16(encoding);
			name.UInt16(language);
			name.UInt16(id);
			name.UInt16((ushort)value.Length);
			name.UInt16((ushort)offset);
			offset += value.Length;
		}

		records.ForEach(record => name.Bytes(record.Value));

		return name.ToArray();
	}

	/// <summary>Builds OS/2 at its version's length, or cut short.</summary>
	/// <returns>The table.</returns>
	private byte[] BuildOs2()
	{
		Writer os2 = new Writer();
		os2.UInt16((ushort)this.Os2Version!.Value);
		os2.Int16(500);
		os2.UInt16(this.WeightClass);
		os2.UInt16(5);
		os2.UInt16(this.FsType);
		os2.Zeros(52);
		os2.UInt16(this.FsSelection);
		os2.UInt16(0x20);
		os2.UInt16(0xFFFF);
		os2.Int16(this.TypoAscender);
		os2.Int16(this.TypoDescender);
		os2.Int16(0);
		os2.UInt16(950);
		os2.UInt16(270);

		if (this.Os2Version >= 1)
		{
			os2.Zeros(8);
		}

		if (this.Os2Version >= 2)
		{
			os2.Int16(this.XHeight);
			os2.Int16(this.CapHeight);
			os2.Zeros(6);
		}

		byte[] table = os2.ToArray();

		return this.Os2Length is int length ? table[..length] : table;
	}

	/// <summary>Builds <c>post</c>, version 3, with no glyph names.</summary>
	/// <returns>The table.</returns>
	private byte[] BuildPost()
	{
		Writer post = new Writer();
		post.UInt32(0x00030000);
		post.UInt32((uint)(int)Math.Round(this.ItalicAngle * 65536));
		post.Int16(this.UnderlinePosition);
		post.Int16(this.UnderlineThickness);
		post.UInt32(this.IsFixedPitch ? 1u : 0u);
		post.Zeros(16);

		return post.ToArray();
	}

	/// <summary>Builds <c>glyf</c> and <c>loca</c>: each glyph one point at its top, the missing glyph empty.</summary>
	/// <returns>The tables.</returns>
	private (byte[] Glyf, byte[] Loca) BuildGlyphs()
	{
		Writer glyf = new Writer();
		Writer loca = new Writer();
		List<Glyph> glyphs = [new Glyph(500, null), .. this.Glyphs];

		void location(int at)
		{
			if (this.LongLocations)
			{
				loca.UInt32((uint)at);
			}
			else
			{
				loca.UInt16((ushort)(at / 2));
			}
		}

		foreach (Glyph glyph in glyphs)
		{
			location(glyf.Length);

			if (glyph.Data is not null)
			{
				glyf.Bytes(glyph.Data);
				glyf.Pad(this.LongLocations ? 4 : 2);
			}
			else if (glyph.Components is not null)
			{
				// numberOfContours -1, its bounds, then each component: flags (words, x and y values, and more to
				// come but for the last), its glyph, and an offset of 0, 0
				glyf.Int16(-1);
				glyf.Int16(0);
				glyf.Int16(0);
				glyf.Int16((short)glyph.Advance);
				glyf.Int16(glyph.Top ?? 0);

				for (int index = 0; index < glyph.Components.Count; index++)
				{
					glyf.UInt16((ushort)(0x0003 | (index + 1 < glyph.Components.Count ? 0x0020 : 0)));
					glyf.UInt16(glyph.Components[index]);
					glyf.Int16(0);
					glyf.Int16(0);
				}

				glyf.Pad(this.LongLocations ? 4 : 2);
			}
			else if (glyph.Top is short top)
			{
				// numberOfContours 1, its bounds, endPtsOfContours [0], no instructions, one on-curve point in words
				glyf.Int16(1);
				glyf.Int16(0);
				glyf.Int16(0);
				glyf.Int16((short)glyph.Advance);
				glyf.Int16(top);
				glyf.UInt16(0);
				glyf.UInt16(0);
				glyf.Bytes([0x01]);
				glyf.Int16(0);
				glyf.Int16(top);
				glyf.Pad(this.LongLocations ? 4 : 2);
			}
		}

		location(glyf.Length);

		return (glyf.ToArray(), loca.ToArray());
	}

	/// <summary>Builds GPOS: one script, one <c>kern</c> feature, and the kerning lookups.</summary>
	/// <returns>The table.</returns>
	private byte[] BuildGpos()
	{
		Writer scripts = new Writer();

		if (this.KerningWithoutScripts)
		{
			scripts.UInt16(0);
		}
		else
		{
			// One script record, its Script table with a default LangSys straight after, listing feature 0
			scripts.UInt16(1);
			scripts.Tag(this.KerningScript);
			scripts.UInt16(8);
			scripts.UInt16(4);
			scripts.UInt16(0);
			scripts.UInt16(0);
			scripts.UInt16(0xFFFF);
			scripts.UInt16(1);
			scripts.UInt16(0);
		}

		int lookupCount = this.KerningLookups.Count;
		Writer features = new Writer();
		features.UInt16(1);
		features.Tag("kern");
		features.UInt16(8);
		features.UInt16(0);
		features.UInt16((ushort)lookupCount);

		for (int lookup = 0; lookup < lookupCount; lookup++)
		{
			features.UInt16((ushort)lookup);
		}

		List<byte[]> lookups = this.KerningLookups.Select(this.BuildLookup).ToList();
		Writer lookupList = new Writer();
		lookupList.UInt16((ushort)lookupCount);
		int offset = 2 + (2 * lookupCount);

		foreach (byte[] lookup in lookups)
		{
			lookupList.UInt16((ushort)offset);
			offset += lookup.Length;
		}

		lookups.ForEach(lookupList.Bytes);
		byte[] scriptBytes = scripts.ToArray();
		byte[] featureBytes = features.ToArray();
		Writer gpos = new Writer();
		gpos.UInt16(1);
		gpos.UInt16(0);
		gpos.UInt16(10);
		gpos.UInt16((ushort)(10 + scriptBytes.Length));
		gpos.UInt16((ushort)(10 + scriptBytes.Length + featureBytes.Length));
		gpos.Bytes(scriptBytes);
		gpos.Bytes(featureBytes);
		gpos.Bytes(lookupList.ToArray());

		return gpos.ToArray();
	}

	/// <summary>
	/// Builds a pair adjustment lookup, or an extension lookup around each of its subtables.
	/// </summary>
	/// <param name="subtables">Its subtables.</param>
	/// <returns>The lookup.</returns>
	private byte[] BuildLookup(List<PairSubtable> subtables)
	{
		List<byte[]> built = subtables.Select(subtable => subtable.Build()).ToList();

		if (this.KerningThroughExtensions)
		{
			built = built.Select(subtable =>
			{
				Writer extension = new Writer();
				extension.UInt16(1);
				extension.UInt16(2);
				extension.UInt32(8);
				extension.Bytes(subtable);

				return extension.ToArray();
			}).ToList();
		}

		Writer lookup = new Writer();
		lookup.UInt16((ushort)(this.KerningThroughExtensions ? 9 : 2));
		lookup.UInt16(0);
		lookup.UInt16((ushort)built.Count);
		int offset = 6 + (2 * built.Count);

		foreach (byte[] subtable in built)
		{
			lookup.UInt16((ushort)offset);
			offset += subtable.Length;
		}

		built.ForEach(lookup.Bytes);

		return lookup.ToArray();
	}

	/// <summary>Builds <c>kern</c>: the Windows version, one horizontal format 0 subtable.</summary>
	/// <returns>The table.</returns>
	private byte[] BuildKern()
	{
		List<(ushort First, ushort Second, short Value)> pairs = this.KernTablePairs.OrderBy(pair => ((uint)pair.First << 16) | pair.Second).ToList();
		Writer kern = new Writer();
		kern.UInt16(0);
		kern.UInt16(1);
		kern.UInt16(0);
		kern.UInt16((ushort)(14 + (pairs.Count * 6)));
		kern.UInt16(0x0001);
		kern.UInt16((ushort)pairs.Count);
		kern.Zeros(6);

		foreach ((ushort first, ushort second, short value) in pairs)
		{
			kern.UInt16(first);
			kern.UInt16(second);
			kern.Int16(value);
		}

		return kern.ToArray();
	}

	/// <summary>
	/// A glyph: its advance, and the top of its one-point outline, or none; or a composite of other glyphs; or bytes
	/// given.
	/// </summary>
	/// <param name="Advance">Its advance width.</param>
	/// <param name="Top">The top of its outline, or <see langword="null"/> for an empty glyph.</param>
	/// <param name="Components">A composite glyph's components, or <see langword="null"/>.</param>
	/// <param name="Data">Its data, given whole, or <see langword="null"/>.</param>
	internal sealed record Glyph(ushort Advance, short? Top, IReadOnlyList<ushort>? Components = null, byte[]? Data = null);

	/// <summary>
	/// A pair adjustment subtable: format 1, pairs by glyph, or format 2, pairs by class.
	/// </summary>
	internal sealed class PairSubtable
	{
		/// <summary>Gets format 1's pairs: the first and second glyphs and the first's XAdvance adjustment.</summary>
		public List<(ushort First, ushort Second, short Value)> Pairs { get; } = new List<(ushort First, ushort Second, short Value)>();

		/// <summary>Gets format 2's classes of first glyphs; those listed are covered.</summary>
		public Dictionary<ushort, int> FirstClasses { get; } = new Dictionary<ushort, int>();

		/// <summary>Gets format 2's classes of second glyphs.</summary>
		public Dictionary<ushort, int> SecondClasses { get; } = new Dictionary<ushort, int>();

		/// <summary>Gets format 2's adjustments, by first class and second class.</summary>
		public Dictionary<(int First, int Second), short> ClassValues { get; } = new Dictionary<(int First, int Second), short>();

		/// <summary>Gets or sets whether it's format 2.</summary>
		public bool IsClassBased { get; set; }

		/// <summary>Gets or sets the first value record's format: XAdvance by default; XPlacement and XAdvance to
		/// check XAdvance is found after another field.</summary>
		public ushort ValueFormat1 { get; set; } = 0x0004;

		/// <summary>Gets or sets the second value record's format, written as zeros.</summary>
		public ushort ValueFormat2 { get; set; }

		/// <summary>
		/// Builds the subtable.
		/// </summary>
		/// <returns>Its bytes.</returns>
		public byte[] Build()
		{
			return this.IsClassBased ? this.BuildFormat2() : this.BuildFormat1();
		}

		/// <summary>Writes a value record: XAdvance where the format has it, zeros for its other fields.</summary>
		/// <param name="writer">Where it goes.</param>
		/// <param name="format">Its format.</param>
		/// <param name="xAdvance">Its XAdvance.</param>
		private static void WriteValue(Writer writer, ushort format, short xAdvance)
		{
			for (int bit = 0; bit < 8; bit++)
			{
				if ((format & (1 << bit)) != 0)
				{
					writer.Int16(bit == 2 ? xAdvance : (short)0);
				}
			}
		}

		/// <summary>Writes a coverage table of format 1.</summary>
		/// <param name="glyphs">Its glyphs, sorted.</param>
		/// <returns>Its bytes.</returns>
		private static byte[] Coverage(List<ushort> glyphs)
		{
			Writer coverage = new Writer();
			coverage.UInt16(1);
			coverage.UInt16((ushort)glyphs.Count);

			foreach (ushort glyph in glyphs)
			{
				coverage.UInt16(glyph);
			}

			return coverage.ToArray();
		}

		/// <summary>Builds format 1: a pair set for each first glyph, in coverage order.</summary>
		/// <returns>Its bytes.</returns>
		private byte[] BuildFormat1()
		{
			List<IGrouping<ushort, (ushort First, ushort Second, short Value)>> sets = this.Pairs.GroupBy(pair => pair.First).OrderBy(set => set.Key).ToList();

			List<byte[]> pairSets = sets.Select(set =>
			{
				Writer pairSet = new Writer();
				pairSet.UInt16((ushort)set.Count());

				foreach ((_, ushort second, short value) in set.OrderBy(pair => pair.Second))
				{
					pairSet.UInt16(second);
					PairSubtable.WriteValue(pairSet, this.ValueFormat1, value);
					PairSubtable.WriteValue(pairSet, this.ValueFormat2, 0);
				}

				return pairSet.ToArray();
			}).ToList();

			byte[] coverage = PairSubtable.Coverage(sets.Select(set => set.Key).ToList());
			int header = 10 + (2 * sets.Count);
			Writer table = new Writer();
			table.UInt16(1);
			table.UInt16((ushort)(header + pairSets.Sum(set => set.Length)));
			table.UInt16(this.ValueFormat1);
			table.UInt16(this.ValueFormat2);
			table.UInt16((ushort)sets.Count);
			int offset = header;

			foreach (byte[] pairSet in pairSets)
			{
				table.UInt16((ushort)offset);
				offset += pairSet.Length;
			}

			pairSets.ForEach(table.Bytes);
			table.Bytes(coverage);

			return table.ToArray();
		}

		/// <summary>Builds format 2: the first classes as ranges, the second as an array.</summary>
		/// <returns>Its bytes.</returns>
		private byte[] BuildFormat2()
		{
			int class1Count = this.FirstClasses.Values.DefaultIfEmpty(0).Max() + 1;
			int class2Count = this.SecondClasses.Values.DefaultIfEmpty(0).Max() + 1;
			Writer records = new Writer();

			for (int first = 0; first < class1Count; first++)
			{
				for (int second = 0; second < class2Count; second++)
				{
					PairSubtable.WriteValue(records, this.ValueFormat1, this.ClassValues.GetValueOrDefault((first, second)));
					PairSubtable.WriteValue(records, this.ValueFormat2, 0);
				}
			}

			// ClassDef format 2 for the first glyphs, one range each; format 1 for the second, from the lowest glyph
			Writer classes1 = new Writer();
			classes1.UInt16(2);
			classes1.UInt16((ushort)this.FirstClasses.Count);

			foreach ((ushort glyph, int value) in this.FirstClasses.OrderBy(pair => pair.Key))
			{
				classes1.UInt16(glyph);
				classes1.UInt16(glyph);
				classes1.UInt16((ushort)value);
			}

			Writer classes2 = new Writer();
			ushort start = this.SecondClasses.Keys.DefaultIfEmpty((ushort)0).Min();
			ushort last = this.SecondClasses.Keys.DefaultIfEmpty((ushort)0).Max();
			classes2.UInt16(1);
			classes2.UInt16(start);
			classes2.UInt16((ushort)(this.SecondClasses.Count == 0 ? 0 : last - start + 1));

			for (int glyph = start; this.SecondClasses.Count > 0 && glyph <= last; glyph++)
			{
				classes2.UInt16((ushort)this.SecondClasses.GetValueOrDefault((ushort)glyph));
			}

			byte[] recordBytes = records.ToArray();
			byte[] class1Bytes = classes1.ToArray();
			byte[] class2Bytes = classes2.ToArray();
			byte[] coverage = PairSubtable.Coverage(this.FirstClasses.Keys.Order().ToList());
			int at = 16 + recordBytes.Length;
			Writer table = new Writer();
			table.UInt16(2);
			table.UInt16((ushort)(at + class1Bytes.Length + class2Bytes.Length));
			table.UInt16(this.ValueFormat1);
			table.UInt16(this.ValueFormat2);
			table.UInt16((ushort)at);
			table.UInt16((ushort)(at + class1Bytes.Length));
			table.UInt16((ushort)class1Count);
			table.UInt16((ushort)class2Count);
			table.Bytes(recordBytes);
			table.Bytes(class1Bytes);
			table.Bytes(class2Bytes);
			table.Bytes(coverage);

			return table.ToArray();
		}
	}

	/// <summary>
	/// Writes big-endian numbers, as font files hold them.
	/// </summary>
	internal sealed class Writer
	{
		private readonly List<byte> bytes = new List<byte>();

		/// <summary>Gets how many bytes have been written.</summary>
		public int Length
		{
			get
			{
				return this.bytes.Count;
			}
		}

		/// <summary>Writes an unsigned 16-bit number.</summary>
		/// <param name="value">It.</param>
		public void UInt16(ushort value)
		{
			this.bytes.Add((byte)(value >> 8));
			this.bytes.Add((byte)value);
		}

		/// <summary>Writes a signed 16-bit number.</summary>
		/// <param name="value">It.</param>
		public void Int16(short value)
		{
			this.UInt16((ushort)value);
		}

		/// <summary>Writes an unsigned 32-bit number.</summary>
		/// <param name="value">It.</param>
		public void UInt32(uint value)
		{
			this.UInt16((ushort)(value >> 16));
			this.UInt16((ushort)value);
		}

		/// <summary>Writes a four-letter tag.</summary>
		/// <param name="tag">It.</param>
		public void Tag(string tag)
		{
			this.bytes.AddRange(Encoding.ASCII.GetBytes(tag));
		}

		/// <summary>Writes bytes.</summary>
		/// <param name="value">They.</param>
		public void Bytes(byte[] value)
		{
			this.bytes.AddRange(value);
		}

		/// <summary>Writes zeros.</summary>
		/// <param name="count">How many.</param>
		public void Zeros(int count)
		{
			this.bytes.AddRange(new byte[count]);
		}

		/// <summary>Writes zeros to a multiple of a size.</summary>
		/// <param name="size">The size.</param>
		public void Pad(int size)
		{
			while (this.bytes.Count % size != 0)
			{
				this.bytes.Add(0);
			}
		}

		/// <summary>Gets what's been written.</summary>
		/// <returns>The bytes.</returns>
		public byte[] ToArray()
		{
			return this.bytes.ToArray();
		}
	}
}
