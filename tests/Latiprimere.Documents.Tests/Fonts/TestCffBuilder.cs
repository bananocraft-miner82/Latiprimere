using System.Buffers.Binary;
using System.Text;

namespace Latiprimere.Documents.Tests.Fonts;

/// <summary>
/// Writes CFF tables for the tests' fonts (Adobe's technical note 5176): name-keyed, or CID-keyed with two font
/// dictionaries, even glyphs in the first and odd in the second; each glyph a rectangle its advance wide and its top
/// high, drawn through a global subroutine and a local one of its own, or a charstring given.
/// </summary>
internal sealed class TestCffBuilder
{
	/// <summary>Gets or sets a value indicating whether the font is CID-keyed, with two font dictionaries.</summary>
	public bool IsCidKeyed { get; set; }

	/// <summary>Gets or sets a value indicating whether glyphs are drawn through subroutines, rather than directly.</summary>
	public bool UsesSubroutines { get; set; } = true;

	/// <summary>
	/// Gets or sets a CID-keyed font's FDSelect as format 3: each range's first glyph and font dictionary, then the
	/// sentinel; or <see langword="null"/> for format 0, even glyphs in the first dictionary and odd in the second.
	/// </summary>
	public (IReadOnlyList<(ushort First, byte Dictionary)> Ranges, ushort Sentinel)? FontSelectRanges { get; set; }

	/// <summary>Gets charstrings given for glyphs, by glyph, in place of their rectangles.</summary>
	public Dictionary<int, byte[]> CharStrings { get; } = new Dictionary<int, byte[]>();

	/// <summary>Gets global subroutines added after the builder's own, numbered from 1 as stored.</summary>
	public List<byte[]> ExtraGlobalSubroutines { get; } = new List<byte[]>();

	/// <summary>
	/// Encodes a charstring number.
	/// </summary>
	/// <param name="value">The number.</param>
	/// <returns>Its bytes.</returns>
	public static byte[] Number(int value)
	{
		return value switch
		{
			>= -107 and <= 107    => [(byte)(value + 139)],
			>= 108 and <= 1131    => [(byte)(((value - 108) >> 8) + 247), (byte)((value - 108) & 0xFF)],
			>= -1131 and <= -108  => [(byte)(((-value - 108) >> 8) + 251), (byte)((-value - 108) & 0xFF)],
			_                     => [28, (byte)(value >> 8), (byte)value]
		};
	}

	/// <summary>
	/// Encodes a charstring of numbers and operators: an <see cref="int"/> is a number, a <see cref="string"/> an
	/// operator by its Type 2 name.
	/// </summary>
	/// <param name="parts">The numbers and operators.</param>
	/// <returns>The charstring.</returns>
	public static byte[] Code(params object[] parts)
	{
		List<byte> code = new List<byte>();

		foreach (object part in parts)
		{
			code.AddRange(part switch
			{
				int number => TestCffBuilder.Number(number),
				string name => TestCffBuilder.Operator(name),
				_ => throw new ArgumentException(null, nameof(parts))
			});
		}

		return code.ToArray();
	}

	/// <summary>
	/// Writes the table.
	/// </summary>
	/// <param name="glyphs">The glyphs, the missing glyph first: each one's advance and top, or no top for an empty
	/// glyph.</param>
	/// <returns>The CFF table.</returns>
	public byte[] Build(IReadOnlyList<(ushort Advance, short? Top)> glyphs)
	{
		// Global subroutine 0 starts every outline at the origin; local subroutine n draws glyph n's rectangle. Both
		// lists stay under 1240, so their bias is 107
		List<byte[]> globals = [TestCffBuilder.Code(0, 0, "rmoveto", "return"), .. this.ExtraGlobalSubroutines];

		List<byte[]> locals = glyphs
			.Select(glyph => glyph.Top is short top ? TestCffBuilder.Code((int)glyph.Advance, 0, "rlineto", 0, (int)top, "rlineto", -glyph.Advance, 0, "rlineto", "return") : TestCffBuilder.Code("return"))
			.ToList();

		List<byte[]> charStrings = new List<byte[]>();

		for (int glyph = 0; glyph < glyphs.Count; glyph++)
		{
			if (this.CharStrings.TryGetValue(glyph, out byte[]? given))
			{
				charStrings.Add(given);
			}
			else if (glyphs[glyph].Top is not short top)
			{
				charStrings.Add(TestCffBuilder.Code("endchar"));
			}
			else if (this.UsesSubroutines)
			{
				charStrings.Add(TestCffBuilder.Code(-107, "callgsubr", glyph - 107, "callsubr", "endchar"));
			}
			else
			{
				charStrings.Add(TestCffBuilder.Code(0, 0, "rmoveto", (int)glyphs[glyph].Advance, 0, "rlineto", 0, (int)top, "rlineto", -glyphs[glyph].Advance, 0, "rlineto", "endchar"));
			}
		}

		byte[] names = TestCffBuilder.Index([Encoding.ASCII.GetBytes("TestFont")]);
		byte[] strings = TestCffBuilder.Index(this.IsCidKeyed ? [Encoding.ASCII.GetBytes("Adobe"), Encoding.ASCII.GetBytes("Identity")] : []);
		byte[] globalIndex = TestCffBuilder.Index(globals);
		byte[] charStringIndex = TestCffBuilder.Index(charStrings);
		byte[] localIndex = TestCffBuilder.Index(locals);

		// Private DICT: defaultWidthX 0, nominalWidthX 0, then Subrs, just after it
		byte[] widths = [.. TestCffBuilder.Number(0), 20, .. TestCffBuilder.Number(0), 21];
		byte[] privateDictionary = [.. widths, .. TestCffBuilder.Offset(widths.Length + 6), 19];
		int dictionaries = this.IsCidKeyed ? 2 : 1;

		// Two passes: the Top DICT's offsets are five bytes, so its size is known first
		byte[] topDictionary = this.Top(0, 0, 0, 0, privateDictionary.Length);
		int charStringsAt = 4 + names.Length + TestCffBuilder.Index([topDictionary]).Length + strings.Length + globalIndex.Length;
		int privateAt = charStringsAt + charStringIndex.Length;
		int privateLength = privateDictionary.Length + localIndex.Length;
		int fontArrayAt = privateAt + (privateLength * dictionaries);
		byte[] fontArray = TestCffBuilder.Index(Enumerable.Range(0, dictionaries).Select(index => (byte[])[.. TestCffBuilder.Offset(privateDictionary.Length), .. TestCffBuilder.Offset(privateAt + (index * privateLength)), 18]).ToList());
		int fontSelectAt = fontArrayAt + fontArray.Length;
		topDictionary = this.Top(charStringsAt, privateAt, fontArrayAt, fontSelectAt, privateDictionary.Length);

		List<byte> table = [1, 0, 4, 4, .. names, .. TestCffBuilder.Index([topDictionary]), .. strings, .. globalIndex, .. charStringIndex];

		for (int index = 0; index < dictionaries; index++)
		{
			table.AddRange(privateDictionary);
			table.AddRange(localIndex);
		}

		if (this.IsCidKeyed)
		{
			table.AddRange(fontArray);

			if (this.FontSelectRanges is ({ } ranges, ushort sentinel))
			{
				// FDSelect, format 3: nRanges, the ranges, the sentinel
				table.Add(3);
				table.Add((byte)(ranges.Count >> 8));
				table.Add((byte)ranges.Count);

				foreach ((ushort first, byte dictionary) in ranges)
				{
					table.AddRange([(byte)(first >> 8), (byte)first, dictionary]);
				}

				table.AddRange([(byte)(sentinel >> 8), (byte)sentinel]);
			}
			else
			{
				// FDSelect, format 0: even glyphs in the first, odd in the second
				table.Add(0);
				table.AddRange(Enumerable.Range(0, glyphs.Count).Select(glyph => (byte)(glyph % 2)));
			}
		}

		return table.ToArray();
	}

	/// <summary>
	/// Encodes a DICT integer in five bytes.
	/// </summary>
	/// <param name="value">It.</param>
	/// <returns>Its bytes.</returns>
	private static byte[] Offset(int value)
	{
		byte[] bytes = new byte[5];
		bytes[0] = 29;
		BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(1), value);

		return bytes;
	}

	/// <summary>
	/// Writes an INDEX with four-byte offsets.
	/// </summary>
	/// <param name="items">Its items.</param>
	/// <returns>The INDEX.</returns>
	private static byte[] Index(List<byte[]> items)
	{
		List<byte> index = [(byte)(items.Count >> 8), (byte)items.Count];

		if (items.Count == 0)
		{
			return index.ToArray();
		}

		index.Add(4);
		int offset = 1;

		for (int item = 0; item <= items.Count; item++)
		{
			index.AddRange([(byte)(offset >> 24), (byte)(offset >> 16), (byte)(offset >> 8), (byte)offset]);
			offset += item < items.Count ? items[item].Length : 0;
		}

		foreach (byte[] item in items)
		{
			index.AddRange(item);
		}

		return index.ToArray();
	}

	/// <summary>
	/// Encodes a Type 2 operator.
	/// </summary>
	/// <param name="name">Its name.</param>
	/// <returns>Its bytes.</returns>
	private static byte[] Operator(string name)
	{
		return name switch
		{
			"hstem"     => [1],
			"vstem"     => [3],
			"vmoveto"   => [4],
			"rlineto"   => [5],
			"hlineto"   => [6],
			"vlineto"   => [7],
			"rrcurveto" => [8],
			"callsubr"  => [10],
			"return"    => [11],
			"endchar"   => [14],
			"blend"     => [16],
			"hstemhm"   => [18],
			"hintmask"  => [19],
			"rmoveto"   => [21],
			"hmoveto"   => [22],
			"callgsubr" => [29],
			"add"       => [12, 10],
			"sub"       => [12, 11],
			"div"       => [12, 12],
			"random"    => [12, 23],
			"reserved"  => [2],
			_           => throw new ArgumentException(name, nameof(name))
		};
	}

	/// <summary>
	/// Writes the Top DICT.
	/// </summary>
	/// <param name="charStrings">Where the CharStrings INDEX is.</param>
	/// <param name="privateAt">Where the first Private DICT is.</param>
	/// <param name="fontArray">Where the FDArray is, for a CID-keyed font.</param>
	/// <param name="fontSelect">Where FDSelect is, for a CID-keyed font.</param>
	/// <param name="privateLength">The Private DICT's length.</param>
	/// <returns>The DICT.</returns>
	private byte[] Top(int charStrings, int privateAt, int fontArray, int fontSelect, int privateLength)
	{
		List<byte> top = new List<byte>();

		if (this.IsCidKeyed)
		{
			// ROS: Adobe, Identity, 0, from the strings after the standard 391
			top.AddRange([.. TestCffBuilder.Number(391), .. TestCffBuilder.Number(392), .. TestCffBuilder.Number(0), 12, 30]);
			top.AddRange([.. TestCffBuilder.Offset(fontArray), 12, 36, .. TestCffBuilder.Offset(fontSelect), 12, 37]);
		}
		else
		{
			top.AddRange([.. TestCffBuilder.Offset(privateLength), .. TestCffBuilder.Offset(privateAt), 18]);
		}

		top.AddRange([.. TestCffBuilder.Offset(charStrings), 17]);

		return top.ToArray();
	}
}
