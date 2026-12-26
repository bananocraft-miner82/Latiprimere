using System.Text;
using Latiprimere.Documents.Fonts;
using Xunit;

namespace Latiprimere.Documents.Tests.Fonts;

/// <summary>
/// CFF subsets (ADR 0089, D4): CID-keyed, with the glyphs used, their font dictionaries, and the subroutines they call,
/// read back by the reader.
/// </summary>
public sealed class CffSubsetterTests
{
	[Fact]
	public void GivenNotoSansScGlyphsWhenSubsetThenEachReadsBackWithItsCharStringAndBounds()
	{
		// Arrange
		OpenTypeFont font = TestFonts.NotoSansSC;
		ushort[] glyphs = CffSubsetterTests.Encode(font, TestFonts.CjkText);

		// Act
		CffFont subset = CffSubsetterTests.Read(CffSubsetter.Write(font.Cff!, glyphs));

		// Assert
		Assert.True(subset.IsCidKeyed);
		Assert.Equal(glyphs.Length, subset.GlyphCount);

		for (ushort index = 0; index < glyphs.Length; index++)
		{
			Assert.Equal(font.Cff!.CharStrings.Get(glyphs[index]).Span.ToArray(), subset.CharStrings.Get(index).Span.ToArray());
			Assert.True(subset.IsUsable(index), $"glyph {index}");
			Assert.Equal(font.Cff.GetBounds(glyphs[index]), subset.GetBounds(index));
		}
	}

	[Fact]
	public void GivenASubsetWhenItsTopDictIsReadThenItIsAdobeIdentityWithEachGlyphItsOwnCid()
	{
		// Arrange
		OpenTypeFont font = TestFonts.NotoSansSC;
		ushort[] glyphs = CffSubsetterTests.Encode(font, "你好世界");

		// Act
		CffFont subset = CffSubsetterTests.Read(CffSubsetter.Write(font.Cff!, glyphs));
		double[] ros = subset.Top.Get(1230)!;

		// Assert — the ROS first, as a CID-keyed font's must be; its strings the subset's own; and glyph n CID n
		Assert.Equal(1230, subset.Top.Entries[0].Operation);
		Assert.Equal("Adobe", CffSubsetterTests.ReadString(subset, (int)ros[0]));
		Assert.Equal("Identity", CffSubsetterTests.ReadString(subset, (int)ros[1]));
		Assert.Equal(0, ros[2]);
		Assert.Equal(glyphs.Length, subset.Top.Get(1234)![0]);
		Assert.Equal(Enumerable.Range(0, glyphs.Length), CffSubsetterTests.ReadCharset(CffSubsetter.Write(font.Cff!, glyphs), subset));
	}

	[Fact]
	public void GivenASubsetWhenItsSubroutinesAreReadThenOnlyThoseCalledAreKeptAndTheRestReturn()
	{
		// Arrange
		OpenTypeFont font = TestFonts.NotoSansSC;
		ushort[] glyphs = CffSubsetterTests.Encode(font, "你");
		HashSet<int> globals = new HashSet<int>();
		HashSet<int> locals = new HashSet<int>();
		font.Cff!.CollectSubroutines(glyphs[1], globals, locals);

		// Act
		CffFont subset = CffSubsetterTests.Read(CffSubsetter.Write(font.Cff, glyphs));

		// Assert — every global subroutine keeps its number, so the charstrings call the same ones
		Assert.Equal(font.Cff.GlobalSubroutines.Count, subset.GlobalSubroutines.Count);
		Assert.NotEmpty(globals);

		for (int index = 0; index < subset.GlobalSubroutines.Count; index++)
		{
			byte[] expected = globals.Contains(index) ? font.Cff.GlobalSubroutines.Get(index).Span.ToArray() : [11];
			Assert.Equal(expected, subset.GlobalSubroutines.Get(index).Span.ToArray());
		}
	}

	[Fact]
	public void GivenGlyphsFromFewFontDictionariesWhenSubsetThenOnlyThoseAreKept()
	{
		// Arrange — Latin letters and one ideograph, from two of the seven font dictionaries
		OpenTypeFont font = TestFonts.NotoSansSC;
		ushort[] glyphs = CffSubsetterTests.Encode(font, "Ab你");
		int expected = glyphs.Skip(1).Select(glyph => font.Cff!.GetFontDictionary(glyph)).Append(font.Cff!.GetFontDictionary(0)).Distinct().Count();

		// Act
		CffFont subset = CffSubsetterTests.Read(CffSubsetter.Write(font.Cff!, glyphs));

		// Assert
		Assert.Equal(expected, subset.FontDictionaries.Count);
		Assert.True(expected < font.Cff!.FontDictionaries.Count);

		for (ushort index = 0; index < glyphs.Length; index++)
		{
			CffFont.FontDictionary original = font.Cff.FontDictionaries[font.Cff.GetFontDictionary(glyphs[index])];
			CffFont.FontDictionary kept = subset.FontDictionaries[subset.GetFontDictionary(index)];
			Assert.Equal(original.Subroutines?.Count, kept.Subroutines?.Count);
			Assert.Equal(original.Private.Get(20), kept.Private.Get(20));
			Assert.Equal(original.Private.Get(21), kept.Private.Get(21));
		}
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public void GivenATestFontWhenSubsetThenItIsCidKeyedAndItsGlyphsKeepTheirLocalSubroutines(bool isCidKeyed)
	{
		// Arrange
		TestFontBuilder builder = new TestFontBuilder { OutlineKind = TestFontBuilder.Outlines.Cff };
		builder.Cff.IsCidKeyed = isCidKeyed;
		builder.Add('A', 600, top: 700);
		builder.Add('B', 640, top: 650);
		builder.Add('C', 680, top: 600);
		OpenTypeFont font = OpenTypeFont.Read(builder.Build(), 0, "test.otf");
		ushort[] glyphs = CffSubsetterTests.Encode(font, "CA");

		// Act
		CffFont subset = CffSubsetterTests.Read(CffSubsetter.Write(font.Cff!, glyphs));

		// Assert — a name-keyed font becomes CID-keyed with one font dictionary
		Assert.True(subset.IsCidKeyed);
		Assert.Equal((0, 0, 680, 600), subset.GetBounds(1));
		Assert.Equal((0, 0, 600, 700), subset.GetBounds(2));
		Assert.Equal(isCidKeyed ? 2 : 1, subset.FontDictionaries.Count);
	}

	[Fact]
	public void GivenAGlyphThatCannotBeDrawnWhenSubsetThenItIsWrittenEmpty()
	{
		// Arrange
		TestFontBuilder builder = new TestFontBuilder { OutlineKind = TestFontBuilder.Outlines.Cff };
		builder.Add('A', 600, top: 700);
		builder.Add('B', 600, top: 700);
		builder.Cff.CharStrings[2] = TestCffBuilder.Code(0, 0, 65, 66, "endchar");
		OpenTypeFont font = OpenTypeFont.Read(builder.Build(), 0, "test.otf");

		// Act — a writer given glyph 2 regardless
		CffFont subset = CffSubsetterTests.Read(CffSubsetter.Write(font.Cff!, [0, 1, 2]));

		// Assert
		Assert.Equal([14], subset.CharStrings.Get(2).Span.ToArray());
		Assert.True(subset.IsUsable(2));
	}

	[Fact]
	public void GivenAFontThatMayNotBeSubsetWhenWrittenWholeThenEveryGlyphIsKeptAndTheUsedOnesHaveTheirCodes()
	{
		// Arrange
		OpenTypeFont font = TestFonts.NotoSansSC;
		ushort[] glyphs = CffSubsetterTests.Encode(font, "世界");

		// Act
		byte[] whole = CffSubsetter.WriteWhole(font.Cff!, glyphs);
		CffFont read = CffSubsetterTests.Read(whole);
		List<int> cids = CffSubsetterTests.ReadCharset(whole, read);

		// Assert — every glyph in the font's order, every subroutine as the font has it
		Assert.Equal(font.Cff!.GlyphCount, read.GlyphCount);
		Assert.Equal(font.Cff.FontDictionaries.Count, read.FontDictionaries.Count);

		for (int code = 1; code < glyphs.Length; code++)
		{
			Assert.Equal(code, cids[glyphs[code]]);
		}

		Assert.Equal(cids.Count, cids.Distinct().Count());

		for (int index = 0; index < read.GlobalSubroutines.Count; index++)
		{
			Assert.Equal(font.Cff.GlobalSubroutines.Get(index).Span.ToArray(), read.GlobalSubroutines.Get(index).Span.ToArray());
		}
	}

	[Fact]
	public void GivenTheSameGlyphsWhenSubsetTwiceThenTheSubsetsAreIdentical()
	{
		// Arrange
		OpenTypeFont font = TestFonts.NotoSansSC;
		ushort[] glyphs = CffSubsetterTests.Encode(font, TestFonts.CjkText);

		// Act and Assert
		Assert.Equal(CffSubsetter.Write(font.Cff!, glyphs), CffSubsetter.Write(font.Cff!, glyphs));
	}

	/// <summary>
	/// Encodes text's characters as a PDF would: glyph 0 first, then each glyph once, in order.
	/// </summary>
	/// <param name="font">The font.</param>
	/// <param name="text">The text.</param>
	/// <returns>The glyphs.</returns>
	private static ushort[] Encode(OpenTypeFont font, string text)
	{
		List<ushort> glyphs = [0];

		foreach (Rune character in text.EnumerateRunes())
		{
			Assert.True(font.TryEncode(character, out ushort glyph), character.ToString());

			if (!glyphs.Contains(glyph))
			{
				glyphs.Add(glyph);
			}
		}

		return glyphs.ToArray();
	}

	/// <summary>
	/// Reads a bare CFF, as a PDF holds it.
	/// </summary>
	/// <param name="cff">The CFF.</param>
	/// <returns>It, read.</returns>
	private static CffFont Read(byte[] cff)
	{
		return CffFont.Read(new FontTable("CFF ", cff, 0, cff.Length), ushort.MaxValue);
	}

	/// <summary>
	/// Reads a string by its SID, which numbers the font's own after CFF's 391 standard strings.
	/// </summary>
	/// <param name="cff">The CFF.</param>
	/// <param name="sid">The SID.</param>
	/// <returns>The string.</returns>
	private static string ReadString(CffFont cff, int sid)
	{
		return Encoding.ASCII.GetString(cff.Strings.Get(sid - 391).Span);
	}

	/// <summary>
	/// Reads a CID-keyed CFF's charset: each glyph's CID, glyph 0's always 0.
	/// </summary>
	/// <param name="data">The CFF.</param>
	/// <param name="cff">It, read.</param>
	/// <returns>Each glyph's CID.</returns>
	private static List<int> ReadCharset(byte[] data, CffFont cff)
	{
		int at = cff.Top.GetInteger(15, 1, 0, data.Length)!.Value;
		List<int> cids = [0];
		Assert.Equal(2, data[at]);
		at++;

		while (cids.Count < cff.GlyphCount)
		{
			int first = (data[at] << 8) | data[at + 1];
			int more = (data[at + 2] << 8) | data[at + 3];
			cids.AddRange(Enumerable.Range(first, more + 1));
			at += 4;
		}

		return cids;
	}
}
