using System.Text;
using Latiprimere.Documents.Fonts;
using Xunit;

namespace Latiprimere.Documents.Tests.Fonts;

/// <summary>
/// A TrueType or OpenType face read for embedding (ADR 0089, D1, D2 and D5): its characters, widths, metrics, names
/// and licence, the formats it refuses and why, and collections. Each font is built by <see cref="TestFontBuilder"/>.
/// </summary>
public sealed class OpenTypeFontTests
{
	[Fact]
	public void GivenAFontWhenReadThenEachCharacterHasItsGlyphAndWidthInThousandthsOfTheSize()
	{
		// Arrange — 2048 units per em, as many TrueType fonts have
		TestFontBuilder builder = new TestFontBuilder { UnitsPerEm = 2048 };
		ushort a = builder.Add('A', 1366);
		ushort space = builder.Add(' ', 512, top: null);

		// Act
		OpenTypeFont font = OpenTypeFont.Read(builder.Build(), 0, "test.ttf");

		// Assert
		Assert.True(font.TryEncode(new Rune('A'), out ushort codeA));
		Assert.True(font.TryEncode(new Rune(' '), out ushort codeSpace));
		Assert.Equal(a, codeA);
		Assert.Equal(space, codeSpace);
		Assert.Equal(1366 * 1000.0 / 2048, font.GetAdvance(codeA), 6);
		Assert.Equal(250, font.GetAdvance(codeSpace), 6);
		Assert.Equal(FontOutlines.TrueType, font.Outlines);
		Assert.Equal(3, font.GlyphCount);
	}

	[Fact]
	public void GivenACharacterTheFontLacksWhenEncodedThenItIsNot()
	{
		// Arrange
		TestFontBuilder builder = new TestFontBuilder();
		builder.Add('A', 600);
		OpenTypeFont font = OpenTypeFont.Read(builder.Build(), 0, "test.ttf");

		// Act
		bool encoded = font.TryEncode(new Rune('B'), out ushort code);

		// Assert
		Assert.False(encoded);
		Assert.Equal(0, code);
	}

	[Fact]
	public void GivenCharactersWhoseGlyphsAreNotConsecutiveWhenReadThenFormat4sGlyphArrayFindsEach()
	{
		// Arrange — A, B and C in one segment, mapped to glyphs out of order, so through the glyph array
		TestFontBuilder builder = new TestFontBuilder();
		ushort c = builder.Add('C', 300);
		ushort a = builder.Add('A', 100);
		ushort b = builder.Add('B', 200);
		OpenTypeFont font = OpenTypeFont.Read(builder.Build(), 0, "test.ttf");

		// Act
		ushort[] glyphs = ['A', 'B', 'C'];
		glyphs = glyphs.Select(character => font.GetGlyph(new Rune(character))).ToArray();

		// Assert
		Assert.Equal([a, b, c], glyphs);
		Assert.Equal(200, font.GetAdvance(b));
	}

	[Fact]
	public void GivenACharacterPastTheBasicPlaneWhenReadFromFormat12ThenItIsEncodedWhole()
	{
		// Arrange — a CJK Extension B ideograph, a surrogate pair in UTF-16
		TestFontBuilder builder = new TestFontBuilder { CharacterMap = TestFontBuilder.CharacterMaps.Format4 | TestFontBuilder.CharacterMaps.Format12 };
		builder.Add('A', 600);
		ushort ideograph = builder.Add(0x20000, 1000);
		OpenTypeFont font = OpenTypeFont.Read(builder.Build(), 0, "test.ttf");

		// Act
		bool encoded = font.TryEncode(new Rune(0x20000), out ushort code);

		// Assert
		Assert.True(encoded);
		Assert.Equal(ideograph, code);
		Assert.Equal(1000, font.GetAdvance(code));
	}

	[Fact]
	public void GivenFormat4AndFormat12WhenReadThenFormat12IsChosen()
	{
		// Arrange
		TestFontBuilder builder = new TestFontBuilder { CharacterMap = TestFontBuilder.CharacterMaps.Format4 | TestFontBuilder.CharacterMaps.Format12 };
		builder.Add('A', 600);

		// Act
		OpenTypeFont font = OpenTypeFont.Read(builder.Build(), 0, "test.ttf");

		// Assert
		Assert.True(font.TryEncode(new Rune('A'), out _));
		Assert.Equal(12, CharacterMap.Read(font.Directory.Get("cmap"), font.GlyphCount)!.Format);
	}

	[Fact]
	public void GivenOnlyTheUnicodePlatformsSubtableWhenReadThenItIsUsed()
	{
		// Arrange
		TestFontBuilder builder = new TestFontBuilder { CharacterMap = TestFontBuilder.CharacterMaps.UnicodePlatform };
		ushort a = builder.Add('A', 600);

		// Act
		OpenTypeFont font = OpenTypeFont.Read(builder.Build(), 0, "test.ttf");

		// Assert
		Assert.Equal(a, font.GetGlyph(new Rune('A')));
	}

	[Fact]
	public void GivenOnlyASymbolCharacterMapWhenReadThenThrowsArgumentExceptionSayingItHasNoUnicodeMap()
	{
		// Arrange — as Wingdings has
		TestFontBuilder builder = new TestFontBuilder { CharacterMap = TestFontBuilder.CharacterMaps.Symbol };
		builder.Add('A', 600);
		byte[] data = builder.Build();

		// Act
		Action read = () => OpenTypeFont.Read(data, 0, "wingdings.ttf");

		// Assert
		ArgumentException exception = Assert.Throws<ArgumentException>(read);
		Assert.Contains("wingdings.ttf", exception.Message, StringComparison.Ordinal);
		Assert.Contains("no Unicode character map", exception.Message, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenACharacterMappedPastTheFontsGlyphsWhenEncodedThenItIsNot()
	{
		// Arrange — B mapped to glyph 9 of a font of 2
		TestFontBuilder builder = new TestFontBuilder();
		builder.Add('A', 600);
		builder.Characters['B'] = 9;
		OpenTypeFont font = OpenTypeFont.Read(builder.Build(), 0, "test.ttf");

		// Act
		bool encoded = font.TryEncode(new Rune('B'), out _);

		// Assert
		Assert.False(encoded);
	}

	[Fact]
	public void GivenFewerLongMetricsThanGlyphsWhenReadThenTheRestTakeTheLastAdvance()
	{
		// Arrange — the missing glyph and A have their own advances; B and C share A's, as a monospaced font's do
		TestFontBuilder builder = new TestFontBuilder { LongMetrics = 2 };
		builder.Add('A', 600);
		ushort b = builder.Add('B', 999);
		ushort c = builder.Add('C', 999);

		// Act
		OpenTypeFont font = OpenTypeFont.Read(builder.Build(), 0, "test.ttf");

		// Assert
		Assert.Equal(600, font.GetAdvance(b));
		Assert.Equal(600, font.GetAdvance(c));
		Assert.Equal(0, font.GetAdvance(99));
	}

	[Fact]
	public void GivenOs2VersionFourWhenReadThenItsTypographicMetricsAndHeightsAreUsed()
	{
		// Arrange
		TestFontBuilder builder = new TestFontBuilder { UnitsPerEm = 2000, TypoAscender = 1600, TypoDescender = -400, XHeight = 1000, CapHeight = 1400 };
		builder.Add('A', 600);

		// Act
		OpenTypeFont font = OpenTypeFont.Read(builder.Build(), 0, "test.ttf");

		// Assert
		Assert.Equal(800, font.Ascender, 6);
		Assert.Equal(-200, font.Descender, 6);
		Assert.Equal(500, font.XHeight, 6);
		Assert.Equal(700, font.CapHeight, 6);
	}

	[Fact]
	public void GivenOs2VersionOneWhenReadThenTheHeightsComeFromHAndXOutlines()
	{
		// Arrange — no sxHeight or sCapHeight before version 2
		TestFontBuilder builder = new TestFontBuilder { Os2Version = 1 };
		builder.Add('H', 700, top: 720);
		builder.Add('x', 500, top: 530);

		// Act
		OpenTypeFont font = OpenTypeFont.Read(builder.Build(), 0, "test.ttf");

		// Assert
		Assert.Equal(720, font.CapHeight);
		Assert.Equal(530, font.XHeight);
	}

	[Fact]
	public void GivenNoOs2WhenReadThenTheMetricsAreHheasAndTheFontIsInstallable()
	{
		// Arrange
		TestFontBuilder builder = new TestFontBuilder { Os2Version = null, HheaAscender = 950, HheaDescender = -230 };
		builder.Add('A', 600);

		// Act
		OpenTypeFont font = OpenTypeFont.Read(builder.Build(), 0, "test.ttf");

		// Assert
		Assert.Equal(950, font.Ascender);
		Assert.Equal(-230, font.Descender);
		Assert.Equal(FontEmbeddingUsage.Installable, font.Embedding.Usage);
		Assert.Null(font.GetEmbeddingRefusal());
	}

	[Fact]
	public void GivenAnEarlyAppleOs2WithoutTypographicMetricsWhenReadThenHheasAreUsed()
	{
		// Arrange — 68 bytes, ending before sTypoAscender
		TestFontBuilder builder = new TestFontBuilder { Os2Version = 0, Os2Length = 68, HheaAscender = 940 };
		builder.Add('A', 600);

		// Act
		OpenTypeFont font = OpenTypeFont.Read(builder.Build(), 0, "test.ttf");

		// Assert
		Assert.Equal(940, font.Ascender);
	}

	[Fact]
	public void GivenAPostTableWhenReadThenTheUnderlinesCentreIsBelowItsTop()
	{
		// Arrange — post gives the underline's top, -50, and its thickness, 40
		TestFontBuilder builder = new TestFontBuilder { ItalicAngle = -12.5, IsFixedPitch = true };
		builder.Add('A', 600);

		// Act
		OpenTypeFont font = OpenTypeFont.Read(builder.Build(), 0, "test.ttf");

		// Assert
		Assert.Equal(-70, font.UnderlinePosition, 6);
		Assert.Equal(40, font.UnderlineThickness, 6);
		Assert.Equal(-12.5, font.ItalicAngle, 6);
		Assert.True(font.IsFixedPitch);
	}

	[Fact]
	public void GivenNoPostTableWhenReadThenTheUnderlineIsHelveticas()
	{
		// Arrange
		TestFontBuilder builder = new TestFontBuilder { HasPost = false };
		builder.Add('A', 600);

		// Act
		OpenTypeFont font = OpenTypeFont.Read(builder.Build(), 0, "test.ttf");

		// Assert
		Assert.Equal(-100, font.UnderlinePosition);
		Assert.Equal(50, font.UnderlineThickness);
	}

	[Fact]
	public void GivenBoldItalicStyleBitsWhenReadThenTheFaceIsBoldAndItalic()
	{
		// Arrange — OS/2's fsSelection: italic 0x01, bold 0x20
		TestFontBuilder builder = new TestFontBuilder { FsSelection = 0x0021, WeightClass = 700 };
		builder.Add('A', 600);

		// Act
		OpenTypeFont font = OpenTypeFont.Read(builder.Build(), 0, "test.ttf");

		// Assert
		Assert.True(font.IsBold);
		Assert.True(font.IsItalic);
		Assert.Equal(700, font.Weight);
	}

	[Theory]
	[InlineData((ushort)0x0000, nameof(FontEmbeddingUsage.Installable), false, false)]
	[InlineData((ushort)0x0002, nameof(FontEmbeddingUsage.Restricted), false, false)]
	[InlineData((ushort)0x0004, nameof(FontEmbeddingUsage.PreviewAndPrint), false, false)]
	[InlineData((ushort)0x0008, nameof(FontEmbeddingUsage.Editable), false, false)]
	[InlineData((ushort)0x0006, nameof(FontEmbeddingUsage.PreviewAndPrint), false, false)]
	[InlineData((ushort)0x000E, nameof(FontEmbeddingUsage.Editable), false, false)]
	[InlineData((ushort)0x0104, nameof(FontEmbeddingUsage.PreviewAndPrint), true, false)]
	[InlineData((ushort)0x0200, nameof(FontEmbeddingUsage.Installable), false, true)]
	public void GivenAnFsTypeWhenReadThenItsLicenceIsTheLeastRestrictiveItSets(ushort fsType, string usage, bool noSubsetting, bool bitmapOnly)
	{
		// Arrange (provided by InlineData above)
		TestFontBuilder builder = new TestFontBuilder { FsType = fsType };
		builder.Add('A', 600);

		// Act
		OpenTypeFont font = OpenTypeFont.Read(builder.Build(), 0, "test.ttf");

		// Assert
		Assert.Equal(Enum.Parse<FontEmbeddingUsage>(usage), font.Embedding.Usage);
		Assert.Equal(noSubsetting, font.Embedding.NoSubsetting);
		Assert.Equal(bitmapOnly, font.Embedding.BitmapOnly);
	}

	[Theory]
	[InlineData((ushort)0x0002, "restricted licence")]
	[InlineData((ushort)0x0204, "only its bitmaps")]
	public void GivenALicenceThatForbidsEmbeddingWhenReadThenItIsReadAndItsRefusalNamesTheFontAndWhy(ushort fsType, string reason)
	{
		// Arrange (provided by InlineData above)
		TestFontBuilder builder = new TestFontBuilder { FsType = fsType };
		builder.Add('A', 600);

		// Act
		OpenTypeFont font = OpenTypeFont.Read(builder.Build(), 0, "test.ttf");
		string? refusal = font.GetEmbeddingRefusal();

		// Assert
		Assert.False(font.Embedding.IsAllowed);
		Assert.NotNull(refusal);
		Assert.Contains("Test Sans Regular", refusal, StringComparison.Ordinal);
		Assert.Contains(reason, refusal, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenWindowsNamesWhenReadThenEachIsFound()
	{
		// Arrange
		TestFontBuilder builder = new TestFontBuilder();
		builder.Names[16] = "Test Sans Display";
		builder.Names[17] = "Condensed Bold";
		builder.Add('A', 600);

		// Act
		OpenTypeFont font = OpenTypeFont.Read(builder.Build(), 0, "test.ttf");

		// Assert
		Assert.Equal("Test Sans Regular", font.Name);
		Assert.Equal("Test Sans", font.Names.Family);
		Assert.Equal("Regular", font.Names.Subfamily);
		Assert.Equal("TestSans-Regular", font.Names.PostScriptName);
		Assert.Equal("Test Sans Display", font.Names.TypographicFamily);
		Assert.Equal("Condensed Bold", font.Names.TypographicSubfamily);
	}

	[Fact]
	public void GivenMacintoshAndWindowsNamesWhenReadThenWindowssArePreferred()
	{
		// Arrange
		TestFontBuilder builder = new TestFontBuilder();
		builder.MacNames[4] = "Mac Name";
		builder.MacNames[6] = "MacOnly-PostScript";
		builder.Names.Remove(6);
		builder.Add('A', 600);

		// Act
		OpenTypeFont font = OpenTypeFont.Read(builder.Build(), 0, "test.ttf");

		// Assert
		Assert.Equal("Test Sans Regular", font.Names.FullName);
		Assert.Equal("MacOnly-PostScript", font.Names.PostScriptName);
	}

	[Fact]
	public void GivenNoNameTableWhenReadThenTheFontIsCalledByItsSource()
	{
		// Arrange
		TestFontBuilder builder = new TestFontBuilder();
		builder.Omitted.Add("name");
		builder.Add('A', 600);

		// Act
		OpenTypeFont font = OpenTypeFont.Read(builder.Build(), 0, "unnamed.ttf");

		// Assert
		Assert.Equal("unnamed.ttf", font.Name);
		Assert.Null(font.Names.FullName);
	}

	[Fact]
	public void GivenAnOpenTypeFontWithCffOutlinesWhenReadThenItsOutlinesAreCff()
	{
		// Arrange
		TestFontBuilder builder = new TestFontBuilder { OutlineKind = TestFontBuilder.Outlines.Cff, Os2Version = 4 };
		builder.Add('A', 600);

		// Act
		OpenTypeFont font = OpenTypeFont.Read(builder.Build(), 0, "test.otf");

		// Assert
		Assert.Equal(FontOutlines.Cff, font.Outlines);
		Assert.Null(font.Glyphs);
		Assert.Equal(600, font.GetAdvance(font.GetGlyph(new Rune('A'))));
	}

	[Fact]
	public void GivenAVariableFontWhenReadThenItIsReadAsItsDefaultInstance()
	{
		// Arrange — fvar's contents aren't read; its presence marks the font variable
		TestFontBuilder builder = new TestFontBuilder();
		builder.ExtraTables["fvar"] = new byte[16];
		builder.Add('A', 600);

		// Act
		OpenTypeFont font = OpenTypeFont.Read(builder.Build(), 0, "variable.ttf");

		// Assert
		Assert.True(font.IsVariable);
		Assert.Equal(600, font.GetAdvance(font.GetGlyph(new Rune('A'))));
	}

	[Theory]
	[InlineData(nameof(TestFontBuilder.Outlines.Cff2), "CFF2")]
	[InlineData(nameof(TestFontBuilder.Outlines.BitmapOnly), "no outlines")]
	public void GivenOutlinesThatCantBeEmbeddedWhenReadThenThrowsArgumentExceptionSayingSo(string outlines, string reason)
	{
		// Arrange (provided by InlineData above)
		TestFontBuilder builder = new TestFontBuilder { OutlineKind = Enum.Parse<TestFontBuilder.Outlines>(outlines) };
		builder.Add('A', 600);
		byte[] data = builder.Build();

		// Act
		Action read = () => OpenTypeFont.Read(data, 0, "refused.otf");

		// Assert
		ArgumentException exception = Assert.Throws<ArgumentException>(read);
		Assert.Contains("refused.otf", exception.Message, StringComparison.Ordinal);
		Assert.Contains(reason, exception.Message, StringComparison.Ordinal);
	}

	[Theory]
	[InlineData("wOFF", "WOFF")]
	[InlineData("wOF2", "WOFF")]
	[InlineData("typ1", "Type 1")]
	[InlineData("%!PS-AdobeFont-1.0", "Type 1")]
	[InlineData("<html>", "isn't a TrueType or OpenType font")]
	public void GivenAFileOfAnotherFormatWhenReadThenThrowsArgumentExceptionNamingIt(string start, string reason)
	{
		// Arrange (provided by InlineData above)
		byte[] data = [.. Encoding.ASCII.GetBytes(start), .. new byte[64]];

		// Act
		Action read = () => OpenTypeFont.Read(data, 0, "other.bin");

		// Assert
		ArgumentException exception = Assert.Throws<ArgumentException>(read);
		Assert.Contains("other.bin", exception.Message, StringComparison.Ordinal);
		Assert.Contains(reason, exception.Message, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenAPfbType1FontWhenReadThenThrowsArgumentExceptionSayingSo()
	{
		// Arrange — a PFB file's first segment marker
		byte[] data = [0x80, 0x01, .. new byte[64]];

		// Act
		Action read = () => OpenTypeFont.Read(data, 0, "font.pfb");

		// Assert
		ArgumentException exception = Assert.Throws<ArgumentException>(read);
		Assert.Contains("Type 1", exception.Message, StringComparison.Ordinal);
	}

	[Theory]
	[InlineData("head")]
	[InlineData("hhea")]
	[InlineData("hmtx")]
	[InlineData("maxp")]
	[InlineData("cmap")]
	[InlineData("loca")]
	public void GivenATableEveryFontNeedsMissingWhenReadThenThrowsArgumentExceptionNamingIt(string tag)
	{
		// Arrange (provided by InlineData above)
		TestFontBuilder builder = new TestFontBuilder();
		builder.Omitted.Add(tag);
		builder.Add('A', 600);
		byte[] data = builder.Build();

		// Act
		Action read = () => OpenTypeFont.Read(data, 0, "missing.ttf");

		// Assert
		ArgumentException exception = Assert.Throws<ArgumentException>(read);
		Assert.Contains("missing.ttf", exception.Message, StringComparison.Ordinal);
		Assert.Contains($"'{tag}'", exception.Message, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenAHeadWithoutItsMagicNumberWhenReadThenThrowsArgumentExceptionNamingTheTable()
	{
		// Arrange
		TestFontBuilder builder = new TestFontBuilder();
		builder.Add('A', 600);
		byte[] head = builder.BuildTables().Single(table => table.Tag == "head").Data;
		head[12] = 0;
		builder.ExtraTables["head"] = head;
		byte[] data = builder.Build();

		// Act
		Action read = () => OpenTypeFont.Read(data, 0, "bad.ttf");

		// Assert
		ArgumentException exception = Assert.Throws<ArgumentException>(read);
		Assert.Contains("'head' table is damaged", exception.Message, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenAFileLargerThanTheLimitWhenReadThenThrowsArgumentExceptionGivingBothSizes()
	{
		// Arrange
		byte[] data = new byte[FontLimits.MaxFileLength + 1];

		// Act
		Action read = () => OpenTypeFont.Read(data, 0, "huge.ttf");

		// Assert
		ArgumentException exception = Assert.Throws<ArgumentException>(read);
		Assert.Contains("huge.ttf", exception.Message, StringComparison.Ordinal);
		Assert.Contains("larger than the most", exception.Message, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenACollectionWhenEachFaceIsReadThenEachIsItsOwn()
	{
		// Arrange
		TestFontBuilder regular = new TestFontBuilder();
		regular.Add('A', 600);
		TestFontBuilder bold = new TestFontBuilder { OutlineKind = TestFontBuilder.Outlines.Cff };
		bold.Names[4] = "Test Sans Bold";
		bold.Add('A', 650);
		byte[] collection = TestFontBuilder.BuildCollection(regular, bold);

		// Act
		OpenTypeFont first = OpenTypeFont.Read(collection, 0, "test.ttc");
		OpenTypeFont second = OpenTypeFont.Read(collection, 1, "test.ttc");

		// Assert
		Assert.Equal(2, first.FaceCount);
		Assert.Equal("Test Sans Regular", first.Name);
		Assert.Equal("Test Sans Bold", second.Name);
		Assert.Equal(600, first.GetAdvance(first.GetGlyph(new Rune('A'))));
		Assert.Equal(650, second.GetAdvance(second.GetGlyph(new Rune('A'))));
		Assert.Equal(FontOutlines.Cff, second.Outlines);
	}

	[Theory]
	[InlineData(2)]
	[InlineData(-1)]
	public void GivenACollectionWhenAFaceItHasntGotIsReadThenThrowsArgumentOutOfRangeException(int index)
	{
		// Arrange (provided by InlineData above)
		TestFontBuilder builder = new TestFontBuilder();
		builder.Add('A', 600);
		byte[] collection = TestFontBuilder.BuildCollection(builder, builder);

		// Act
		Action read = () => OpenTypeFont.Read(collection, index, "test.ttc");

		// Assert
		ArgumentOutOfRangeException exception = Assert.Throws<ArgumentOutOfRangeException>(read);
		Assert.Equal("index", exception.ParamName);
		Assert.Contains("collection of 2 fonts", exception.Message, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenASingleFontWhenAFaceOtherThanZeroIsReadThenThrowsArgumentOutOfRangeException()
	{
		// Arrange
		TestFontBuilder builder = new TestFontBuilder();
		builder.Add('A', 600);
		byte[] data = builder.Build();

		// Act
		Action read = () => OpenTypeFont.Read(data, 1, "test.ttf");

		// Assert
		ArgumentOutOfRangeException exception = Assert.Throws<ArgumentOutOfRangeException>(read);
		Assert.Contains("not a collection", exception.Message, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenLongLocationsWhenReadThenGlyphBoundsAreFound()
	{
		// Arrange
		TestFontBuilder builder = new TestFontBuilder { LongLocations = true, Os2Version = 1 };
		ushort h = builder.Add('H', 700, top: 710);
		ushort space = builder.Add(' ', 250, top: null);

		// Act
		OpenTypeFont font = OpenTypeFont.Read(builder.Build(), 0, "test.ttf");

		// Assert
		Assert.Equal((short)710, font.Glyphs!.GetBounds(h)!.Value.YMax);
		Assert.Null(font.Glyphs.GetBounds(space));
		Assert.Equal(710, font.CapHeight);
	}
}
