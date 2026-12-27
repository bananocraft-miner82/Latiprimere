using System.Buffers.Binary;
using System.Text;
using Latiprimere.Documents.Fonts;
using Xunit;

namespace Latiprimere.Documents.Tests.Fonts;

/// <summary>
/// TrueType subsets (ADR 0089, D4): the glyphs used and their components, renumbered, with the tables a CID font
/// needs, read back by the reader; and composite glyphs checked (D12).
/// </summary>
public sealed class TrueTypeSubsetterTests
{
	[Fact]
	public void GivenGlyphsUsedWhenSubsetThenEachReadsBackWithItsWidthAndOutline()
	{
		// Arrange
		OpenTypeFont font = TestFonts.NotoSans;
		ushort[] glyphs = [0, .. "Helo".Select(character => font.GetGlyph(new Rune(character)))];

		// Act
		OpenTypeFont subset = OpenTypeFont.Read(TrueTypeSubsetter.Write(font, glyphs), 0, "subset");

		// Assert — simple glyphs, so no components are added
		Assert.Equal(glyphs.Length, subset.GlyphCount);

		for (ushort index = 0; index < glyphs.Length; index++)
		{
			Assert.Equal(font.GetAdvanceUnits(glyphs[index]), subset.GetAdvanceUnits(index));
			Assert.Equal(font.Glyphs!.GetGlyph(glyphs[index]).Span.ToArray(), subset.Glyphs!.GetGlyph(index).Span.ToArray());
		}
	}

	[Fact]
	public void GivenASubsetWhenItsChecksumsAreAddedUpThenEachTableAndTheWholeFileAreRight()
	{
		// Arrange
		OpenTypeFont font = TestFonts.NotoSans;
		ushort[] glyphs = [0, .. "Checksum".Select(character => font.GetGlyph(new Rune(character))).Distinct()];

		// Act
		byte[] subset = TrueTypeSubsetter.Write(font, glyphs);

		// Assert — each record's checksum is its table's, head's counted with its adjustment as 0; and the whole file
		// sums to the magic number
		int tableCount = BinaryPrimitives.ReadUInt16BigEndian(subset.AsSpan(4));

		for (int record = 12; record < 12 + (16 * tableCount); record += 16)
		{
			string tag = Encoding.ASCII.GetString(subset, record, 4);
			int offset = (int)BinaryPrimitives.ReadUInt32BigEndian(subset.AsSpan(record + 8));
			int length = (int)BinaryPrimitives.ReadUInt32BigEndian(subset.AsSpan(record + 12));
			byte[] table = subset.AsSpan(offset, (length + 3) & ~3).ToArray();

			if (tag == "head")
			{
				table.AsSpan(8, 4).Clear();
			}

			Assert.Equal(BinaryPrimitives.ReadUInt32BigEndian(subset.AsSpan(record + 4)), SfntWriter.Checksum(table));
		}

		Assert.Equal(0xB1B0AFBA, SfntWriter.Checksum(subset));
	}

	[Fact]
	public void GivenAHintedFontWhenSubsetThenItsHintsAreKeptAndTheTablesACidFontDoesntNeedLeftOut()
	{
		// Arrange
		OpenTypeFont font = TestFonts.NotoSans;

		// Act
		FontDirectory subset = FontDirectory.Read(TrueTypeSubsetter.Write(font, [0, font.GetGlyph(new Rune('H'))]), 0, "subset");

		// Assert
		Assert.Equal(["cmap", "cvt ", "fpgm", "glyf", "head", "hhea", "hmtx", "loca", "maxp", "name", "post", "prep"], subset.Tags.Order(StringComparer.Ordinal));
		Assert.Equal(0x00030000u, subset.Get("post").UInt32(0));
	}

	[Fact]
	public void GivenAccentedLettersWhenSubsetThenTheirComponentsFollowTheGlyphsUsedRenumbered()
	{
		// Arrange — é is e and an acute accent; e is used too, and comes first
		OpenTypeFont font = TestFonts.NotoSans;
		ushort e = font.GetGlyph(new Rune('e'));
		ushort eAcute = font.GetGlyph(new Rune('é'));
		ushort acute = TrueTypeGlyphs.ReadComponents(font.Glyphs!.GetGlyph(eAcute)).Single(component => component.Glyph != e).Glyph;

		// Act
		OpenTypeFont subset = OpenTypeFont.Read(TrueTypeSubsetter.Write(font, [0, e, eAcute]), 0, "subset");

		// Assert — the accent is added after the glyphs used, and é's components point at the subset's glyphs
		Assert.Equal(4, subset.GlyphCount);
		Assert.Equal([(ushort)1, (ushort)3], TrueTypeGlyphs.ReadComponents(subset.Glyphs!.GetGlyph(2)).Select(component => component.Glyph).Order());
		Assert.Equal(font.GetAdvanceUnits(acute), subset.GetAdvanceUnits(3));
		Assert.True(subset.Glyphs.IsUsable(2));
	}

	[Fact]
	public void GivenCompositesOfCompositesWhenSubsetThenEveryLevelsComponentsAreAdded()
	{
		// Arrange — C is made of B, which is made of A
		TestFontBuilder builder = new TestFontBuilder();
		ushort a = builder.Add('A', 600);
		ushort b = builder.AddComposite('B', 600, a);
		ushort c = builder.AddComposite('C', 600, b);
		OpenTypeFont font = OpenTypeFont.Read(builder.Build(), 0, "test");

		// Act
		OpenTypeFont subset = OpenTypeFont.Read(TrueTypeSubsetter.Write(font, [0, c]), 0, "subset");

		// Assert — C, then B, then A
		Assert.Equal(4, subset.GlyphCount);
		Assert.Equal((ushort)2, TrueTypeGlyphs.ReadComponents(subset.Glyphs!.GetGlyph(1)).Single().Glyph);
		Assert.Equal((ushort)3, TrueTypeGlyphs.ReadComponents(subset.Glyphs.GetGlyph(2)).Single().Glyph);
		Assert.Empty(TrueTypeGlyphs.ReadComponents(subset.Glyphs.GetGlyph(3)));
	}

	[Fact]
	public void GivenMoreGlyphsThanShortLocationsReachWhenSubsetThenLocationsAreLong()
	{
		// Arrange — all of Noto Sans's glyphs, far more than 128 KB of outlines
		OpenTypeFont font = TestFonts.NotoSans;
		ushort[] glyphs = Enumerable.Range(0, font.GlyphCount).Select(glyph => (ushort)glyph).ToArray();

		// Act
		OpenTypeFont subset = OpenTypeFont.Read(TrueTypeSubsetter.Write(font, glyphs), 0, "subset");
		OpenTypeFont small = OpenTypeFont.Read(TrueTypeSubsetter.Write(font, [0, font.GetGlyph(new Rune('H'))]), 0, "subset");

		// Assert
		Assert.Equal(1, subset.Directory.Get("head").Int16(50));
		Assert.Equal(0, small.Directory.Get("head").Int16(50));
		Assert.Equal(font.GlyphCount, subset.GlyphCount);
		Assert.Equal(font.Glyphs!.GetGlyph(3000).Span.ToArray(), subset.Glyphs!.GetGlyph(3000).Span.ToArray());
	}

	[Fact]
	public void GivenAFontThatMayNotBeSubsetWhenItsProgramIsMadeThenTheWholeFaceIsEmbedded()
	{
		// Arrange — the second face of a collection, its licence forbidding subsetting
		TestFontBuilder first = new TestFontBuilder();
		first.Add('A', 600);
		TestFontBuilder second = new TestFontBuilder { FsType = 0x0100 };
		second.Add('A', 650);
		second.Add('B', 700);
		OpenTypeFont font = OpenTypeFont.Read(TestFontBuilder.BuildCollection(first, second), 1, "test");

		// Act
		PdfFontProgram program = font.CreateProgram([0, font.GetGlyph(new Rune('B'))]);

		// Assert — a font of its own, every glyph and its character map with it
		Assert.False(program.IsSubset);
		OpenTypeFont whole = OpenTypeFont.Read(program.Data, 0, "whole");
		Assert.Equal(font.GlyphCount, whole.GlyphCount);
		Assert.Equal(650, whole.GetAdvance(whole.GetGlyph(new Rune('A'))));
		Assert.Equal(1, whole.FaceCount);
	}

	[Fact]
	public void GivenAFontThatMayBeSubsetWhenItsProgramIsMadeThenItIsASubset()
	{
		// Act
		PdfFontProgram program = TestFonts.NotoSans.CreateProgram([0, TestFonts.NotoSans.GetGlyph(new Rune('H'))]);

		// Assert
		Assert.True(program.IsSubset);
		Assert.True(program.Data.Length < 10_000);
	}

	[Fact]
	public void GivenACompositeThatContainsItselfWhenEncodedThenItsCharacterIsOneTheFontCantShow()
	{
		// Arrange — B is made of itself; C of B; D of a glyph the font hasn't got
		TestFontBuilder builder = new TestFontBuilder();
		ushort a = builder.Add('A', 600);
		ushort b = (ushort)(builder.Glyphs.Count + 1);
		builder.AddComposite('B', 600, a, b);
		builder.AddComposite('C', 600, b);
		builder.AddComposite('D', 600, 999);
		OpenTypeFont font = OpenTypeFont.Read(builder.Build(), 0, "test");

		// Act and assert
		Assert.True(font.TryEncode(new Rune('A'), out _));
		Assert.False(font.TryEncode(new Rune('B'), out _));
		Assert.False(font.TryEncode(new Rune('C'), out _));
		Assert.False(font.TryEncode(new Rune('D'), out _));
	}

	[Theory]
	[InlineData(16, true)]
	[InlineData(17, false)]
	public void GivenCompositesNestedDeeplyWhenEncodedThenOnlyThoseWithinTheLimitCanBeShown(int depth, bool isShown)
	{
		// Arrange — a chain of composites, each made of the one before, the first of a simple glyph
		TestFontBuilder builder = new TestFontBuilder();
		ushort glyph = builder.Add('A', 600);

		for (int level = 1; level <= depth; level++)
		{
			glyph = builder.AddComposite(level == depth ? 'Z' : -1, 600, glyph);
		}

		OpenTypeFont font = OpenTypeFont.Read(builder.Build(), 0, "test");

		// Act and assert — the glyphs below the deepest stay usable
		Assert.Equal(isShown, font.TryEncode(new Rune('Z'), out _));
		Assert.True(font.Glyphs!.IsUsable((ushort)(glyph - 1)));
	}

	[Theory]
	[InlineData(new byte[] { 0x00, 0x01, 0x00, 0x00 })]
	[InlineData(new byte[] { 0x00, 0x01, 0x00, 0x00, 0x00, 0x00, 0x02, 0x00, 0x02, 0x00, 0x00, 0x05, 0x00, 0x00 })]
	[InlineData(new byte[] { 0xFF, 0xFF, 0x00, 0x00, 0x00, 0x00, 0x02, 0x00, 0x02, 0x00, 0x00, 0x21, 0x00, 0x01 })]
	public void GivenADamagedGlyphWhenEncodedThenItsCharacterIsOneTheFontCantShow(byte[] data)
	{
		// Arrange — too short for its header; points past its data; a composite cut off after its first component
		TestFontBuilder builder = new TestFontBuilder();
		builder.Add('A', 600);
		builder.AddRaw('B', 600, data);
		OpenTypeFont font = OpenTypeFont.Read(builder.Build(), 0, "test");

		// Act and assert
		Assert.True(font.TryEncode(new Rune('A'), out _));
		Assert.False(font.TryEncode(new Rune('B'), out _));
	}
}
