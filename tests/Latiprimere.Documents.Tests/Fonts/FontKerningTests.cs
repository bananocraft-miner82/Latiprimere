using System.Text;
using Latiprimere.Documents.Fonts;
using Xunit;

namespace Latiprimere.Documents.Tests.Fonts;

/// <summary>
/// Kerning from a font's GPOS pair adjustments and its <c>kern</c> table (ADR 0089, D5): pairs by glyph and by class,
/// through extension lookups, lookups added up, subtables tried in order, the <c>kern</c> table only where GPOS has
/// none, and damaged tables costing only the kerning.
/// </summary>
public sealed class FontKerningTests
{
	[Fact]
	public void GivenAPairInGposFormat1WhenKernedThenTheAdjustmentIsScaledToThousandths()
	{
		// Arrange — A then V, -80 of 2000 units
		TestFontBuilder builder = new TestFontBuilder { UnitsPerEm = 2000 };
		ushort a = builder.Add('A', 1200);
		ushort v = builder.Add('V', 1200);
		builder.KerningLookups.Add([FontKerningTests.Pairs((a, v, -80))]);

		// Act
		OpenTypeFont font = OpenTypeFont.Read(builder.Build(), 0, "test.ttf");

		// Assert
		Assert.Equal(-40, font.GetKerning(a, v), 6);
		Assert.Equal(0, font.GetKerning(v, a));
		Assert.Equal(0, font.GetKerning(a, a));
	}

	[Fact]
	public void GivenAValueFormatWithXPlacementFirstWhenKernedThenXAdvanceIsFoundAfterIt()
	{
		// Arrange — XPlacement and XAdvance, so XAdvance is the record's second field
		TestFontBuilder builder = new TestFontBuilder();
		ushort a = builder.Add('A', 600);
		ushort v = builder.Add('V', 600);
		TestFontBuilder.PairSubtable pairs = FontKerningTests.Pairs((a, v, -55));
		pairs.ValueFormat1 = 0x0005;
		pairs.ValueFormat2 = 0x0004;
		builder.KerningLookups.Add([pairs]);

		// Act
		OpenTypeFont font = OpenTypeFont.Read(builder.Build(), 0, "test.ttf");

		// Assert
		Assert.Equal(-55, font.GetKerning(a, v));
	}

	[Fact]
	public void GivenClassKerningInGposFormat2WhenKernedThenEveryGlyphOfTheClassesIsKerned()
	{
		// Arrange — A and À in class 1, V and W in class 1 of the second classes
		TestFontBuilder builder = new TestFontBuilder();
		ushort a = builder.Add('A', 600);
		ushort aGrave = builder.Add('\u00C0', 600);
		ushort v = builder.Add('V', 600);
		ushort w = builder.Add('W', 800);
		ushort o = builder.Add('o', 500);
		TestFontBuilder.PairSubtable classes = new TestFontBuilder.PairSubtable { IsClassBased = true };
		classes.FirstClasses[a] = 1;
		classes.FirstClasses[aGrave] = 1;
		classes.SecondClasses[v] = 1;
		classes.SecondClasses[w] = 1;
		classes.ClassValues[(1, 1)] = -70;
		builder.KerningLookups.Add([classes]);

		// Act
		OpenTypeFont font = OpenTypeFont.Read(builder.Build(), 0, "test.ttf");

		// Assert
		Assert.Equal(-70, font.GetKerning(a, v));
		Assert.Equal(-70, font.GetKerning(aGrave, w));
		Assert.Equal(0, font.GetKerning(a, o));
		Assert.Equal(0, font.GetKerning(o, v));
	}

	[Fact]
	public void GivenKerningThroughExtensionLookupsWhenKernedThenItIsFound()
	{
		// Arrange
		TestFontBuilder builder = new TestFontBuilder { KerningThroughExtensions = true };
		ushort t = builder.Add('T', 600);
		ushort o = builder.Add('o', 500);
		builder.KerningLookups.Add([FontKerningTests.Pairs((t, o, -90))]);

		// Act
		OpenTypeFont font = OpenTypeFont.Read(builder.Build(), 0, "test.ttf");

		// Assert
		Assert.Equal(-90, font.GetKerning(t, o));
	}

	[Fact]
	public void GivenAPairInTwoLookupsWhenKernedThenTheirAdjustmentsAreAdded()
	{
		// Arrange
		TestFontBuilder builder = new TestFontBuilder();
		ushort a = builder.Add('A', 600);
		ushort v = builder.Add('V', 600);
		builder.KerningLookups.Add([FontKerningTests.Pairs((a, v, -30))]);
		builder.KerningLookups.Add([FontKerningTests.Pairs((a, v, -20))]);

		// Act
		OpenTypeFont font = OpenTypeFont.Read(builder.Build(), 0, "test.ttf");

		// Assert
		Assert.Equal(-50, font.GetKerning(a, v));
	}

	[Fact]
	public void GivenAPairInTwoSubtablesOfOneLookupWhenKernedThenOnlyTheFirstApplies()
	{
		// Arrange
		TestFontBuilder builder = new TestFontBuilder();
		ushort a = builder.Add('A', 600);
		ushort v = builder.Add('V', 600);
		builder.KerningLookups.Add([FontKerningTests.Pairs((a, v, -30)), FontKerningTests.Pairs((a, v, -99))]);

		// Act
		OpenTypeFont font = OpenTypeFont.Read(builder.Build(), 0, "test.ttf");

		// Assert
		Assert.Equal(-30, font.GetKerning(a, v));
	}

	[Fact]
	public void GivenAClassSubtableWhoseValueIsZeroWhenKernedThenTheNextSubtableApplies()
	{
		// Arrange — the first subtable covers A, but has nothing for A then V; the second has the pair
		TestFontBuilder builder = new TestFontBuilder();
		ushort a = builder.Add('A', 600);
		ushort v = builder.Add('V', 600);
		ushort o = builder.Add('o', 500);
		TestFontBuilder.PairSubtable classes = new TestFontBuilder.PairSubtable { IsClassBased = true };
		classes.FirstClasses[a] = 1;
		classes.SecondClasses[o] = 1;
		classes.ClassValues[(1, 1)] = -15;
		builder.KerningLookups.Add([classes, FontKerningTests.Pairs((a, v, -60))]);

		// Act
		OpenTypeFont font = OpenTypeFont.Read(builder.Build(), 0, "test.ttf");

		// Assert
		Assert.Equal(-60, font.GetKerning(a, v));
		Assert.Equal(-15, font.GetKerning(a, o));
	}

	[Fact]
	public void GivenKerningUnderAScriptOtherThanDefaultWhenKernedThenItIsFound()
	{
		// Arrange
		TestFontBuilder builder = new TestFontBuilder { KerningScript = "cyrl" };
		ushort ge = builder.Add('\u0413', 600);
		ushort a = builder.Add('\u0430', 500);
		builder.KerningLookups.Add([FontKerningTests.Pairs((ge, a, -75))]);

		// Act
		OpenTypeFont font = OpenTypeFont.Read(builder.Build(), 0, "test.ttf");

		// Assert
		Assert.Equal(-75, font.GetKerning(ge, a));
	}

	[Fact]
	public void GivenAKernFeatureNoScriptListsWhenKernedThenTheFeatureListsKernIsUsed()
	{
		// Arrange
		TestFontBuilder builder = new TestFontBuilder { KerningWithoutScripts = true };
		ushort a = builder.Add('A', 600);
		ushort v = builder.Add('V', 600);
		builder.KerningLookups.Add([FontKerningTests.Pairs((a, v, -45))]);

		// Act
		OpenTypeFont font = OpenTypeFont.Read(builder.Build(), 0, "test.ttf");

		// Assert
		Assert.Equal(-45, font.GetKerning(a, v));
	}

	[Fact]
	public void GivenOnlyAKernTableWhenKernedThenItsPairsAreUsed()
	{
		// Arrange
		TestFontBuilder builder = new TestFontBuilder();
		ushort a = builder.Add('A', 600);
		ushort v = builder.Add('V', 600);
		ushort y = builder.Add('Y', 600);
		builder.KernTablePairs.Add((a, v, -65));
		builder.KernTablePairs.Add((a, y, -50));

		// Act
		OpenTypeFont font = OpenTypeFont.Read(builder.Build(), 0, "test.ttf");

		// Assert
		Assert.Equal(-65, font.GetKerning(a, v));
		Assert.Equal(-50, font.GetKerning(a, y));
		Assert.Equal(0, font.GetKerning(v, a));
	}

	[Fact]
	public void GivenGposKerningAndAKernTableWhenKernedThenOnlyGposIsUsed()
	{
		// Arrange
		TestFontBuilder builder = new TestFontBuilder();
		ushort a = builder.Add('A', 600);
		ushort v = builder.Add('V', 600);
		ushort y = builder.Add('Y', 600);
		builder.KerningLookups.Add([FontKerningTests.Pairs((a, v, -40))]);
		builder.KernTablePairs.Add((a, v, -999));
		builder.KernTablePairs.Add((a, y, -999));

		// Act
		OpenTypeFont font = OpenTypeFont.Read(builder.Build(), 0, "test.ttf");

		// Assert
		Assert.Equal(-40, font.GetKerning(a, v));
		Assert.Equal(0, font.GetKerning(a, y));
	}

	[Fact]
	public void GivenADamagedGposWhenReadThenTheFontIsReadWithoutKerning()
	{
		// Arrange — GPOS's lookup list offset pointing past its end
		TestFontBuilder builder = new TestFontBuilder();
		ushort a = builder.Add('A', 600);
		ushort v = builder.Add('V', 600);
		builder.KerningLookups.Add([FontKerningTests.Pairs((a, v, -40))]);
		byte[] gpos = builder.BuildTables().Single(table => table.Tag == "GPOS").Data;
		gpos[8] = 0x7F;
		builder.ExtraTables["GPOS"] = gpos;

		// Act
		OpenTypeFont font = OpenTypeFont.Read(builder.Build(), 0, "test.ttf");

		// Assert
		Assert.Equal(0, font.GetKerning(a, v));
		Assert.Equal(600, font.GetAdvance(font.GetGlyph(new Rune('A'))));
	}

	[Fact]
	public void GivenADamagedSubtableWhenKernedThenTheLookupsOtherSubtablesStillApply()
	{
		// Arrange — the first subtable's coverage of an unknown format
		TestFontBuilder builder = new TestFontBuilder();
		ushort a = builder.Add('A', 600);
		ushort v = builder.Add('V', 600);
		ushort t = builder.Add('T', 600);
		builder.KerningLookups.Add([FontKerningTests.Pairs((t, a, -10)), FontKerningTests.Pairs((a, v, -40))]);
		byte[] gpos = builder.BuildTables().Single(table => table.Tag == "GPOS").Data;
		int lookupList = (gpos[8] << 8) | gpos[9];
		int lookup = lookupList + ((gpos[lookupList + 2] << 8) | gpos[lookupList + 3]);
		int subtable = lookup + ((gpos[lookup + 6] << 8) | gpos[lookup + 7]);
		int coverage = subtable + ((gpos[subtable + 2] << 8) | gpos[subtable + 3]);
		gpos[coverage + 1] = 7;
		builder.ExtraTables["GPOS"] = gpos;

		// Act
		OpenTypeFont font = OpenTypeFont.Read(builder.Build(), 0, "test.ttf");

		// Assert
		Assert.Equal(0, font.GetKerning(t, a));
		Assert.Equal(-40, font.GetKerning(a, v));
	}

	[Fact]
	public void GivenGlyphsPastTheFontsWhenKernedThenThereIsNone()
	{
		// Arrange
		TestFontBuilder builder = new TestFontBuilder();
		ushort a = builder.Add('A', 600);
		builder.KernTablePairs.Add((a, 500, -40));

		// Act
		OpenTypeFont font = OpenTypeFont.Read(builder.Build(), 0, "test.ttf");

		// Assert
		Assert.Equal(0, font.GetKerning(a, 500));
	}

	[Fact]
	public void GivenOffsetsThatPointAtTheSameTablesOverAndOverWhenReadThenItIsQuickAndKerns()
	{
		// Arrange — 30,000 lookup indexes naming one lookup of 30,000 subtable offsets, all one subtable of 30,000
		// pair sets, all one pair set: read naively, about 2.7 × 10^13 steps
		TestFontBuilder builder = new TestFontBuilder();
		ushort a = builder.Add('A', 600);
		ushort v = builder.Add('V', 600);
		builder.ExtraTables["GPOS"] = FontKerningTests.RepeatedGpos(a, v, lookupIndexes: 30_000, subtableOffsets: 30_000, pairSets: [30_000]);
		System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();

		// Act
		OpenTypeFont font = OpenTypeFont.Read(builder.Build(), 0, "test.ttf");

		// Assert
		Assert.Equal(-40, font.GetKerning(a, v));
		Assert.True(watch.Elapsed < TimeSpan.FromSeconds(10), "Reading took " + watch.Elapsed);
	}

	[Theory]
	[InlineData(256, -40)]
	[InlineData(257, 0)]
	public void GivenGposSubtablesUpToAndPastTheLimitWhenKernedThenOnlyAFontWithinItKerns(int count, double expected)
	{
		// Arrange — distinct subtables in one lookup, the pair in the first
		TestFontBuilder builder = new TestFontBuilder();
		ushort a = builder.Add('A', 600);
		ushort v = builder.Add('V', 600);
		List<TestFontBuilder.PairSubtable> subtables = [FontKerningTests.Pairs((a, v, -40))];
		subtables.AddRange(Enumerable.Range(1, count - 1).Select(index => FontKerningTests.Pairs((v, a, (short)-index))));
		builder.KerningLookups.Add(subtables);

		// Act
		OpenTypeFont font = OpenTypeFont.Read(builder.Build(), 0, "test.ttf");

		// Assert
		Assert.Equal(256, FontLimits.MaxKerningSubtables);
		Assert.Equal(expected, font.GetKerning(a, v));
	}

	[Theory]
	[InlineData(22_144, -40)]
	[InlineData(22_145, 0)]
	public void GivenGposPairSetsUpToAndPastTheLimitWhenKernedThenOnlyAFontWithinItKerns(int last, double expected)
	{
		// Arrange — eight distinct subtables of 30,000 pair sets, the pair in the first, and one more: 262,144 in all
		// is the limit
		TestFontBuilder builder = new TestFontBuilder();
		ushort a = builder.Add('A', 600);
		ushort v = builder.Add('V', 600);
		builder.ExtraTables["GPOS"] = FontKerningTests.RepeatedGpos(a, v, pairSets: [.. Enumerable.Repeat(30_000, 8), last]);

		// Act
		OpenTypeFont font = OpenTypeFont.Read(builder.Build(), 0, "test.ttf");

		// Assert
		Assert.Equal(262_144, FontLimits.MaxKerningPairSets);
		Assert.Equal(expected, font.GetKerning(a, v));
	}

	[Theory]
	[InlineData(8, -40)]
	[InlineData(9, 0)]
	public void GivenScriptsGivingUpToAndPastTheLimitsEntriesWhenKernedThenOnlyAFontWithinItKerns(int scripts, double expected)
	{
		// Arrange — scripts each with their own default language system of 30,000 feature indexes, none of them kern,
		// so the feature list's kern feature is used: 8 give 240,001 entries with its one lookup, 9 give 270,001
		TestFontBuilder builder = new TestFontBuilder();
		ushort a = builder.Add('A', 600);
		ushort v = builder.Add('V', 600);
		builder.ExtraTables["GPOS"] = FontKerningTests.RepeatedGpos(a, v, scripts: scripts);

		// Act
		OpenTypeFont font = OpenTypeFont.Read(builder.Build(), 0, "test.ttf");

		// Assert
		Assert.Equal(262_144, FontLimits.MaxKerningListEntries);
		Assert.Equal(expected, font.GetKerning(a, v));
	}

	[Theory]
	[InlineData(256, -40)]
	[InlineData(257, 0)]
	public void GivenKernTableSubtablesUpToAndPastTheLimitWhenKernedThenOnlyAFontWithinItKerns(int count, double expected)
	{
		// Arrange — every subtable lists the pair, the first with -40 and the rest with 0, so their sum is -40
		TestFontBuilder builder = new TestFontBuilder();
		ushort a = builder.Add('A', 600);
		ushort v = builder.Add('V', 600);
		TestFontBuilder.Writer kern = new TestFontBuilder.Writer();
		kern.UInt16(0);
		kern.UInt16((ushort)count);

		for (int index = 0; index < count; index++)
		{
			kern.UInt16(0);
			kern.UInt16(20);
			kern.UInt16(0x0001);
			kern.UInt16(1);
			kern.Zeros(6);
			kern.UInt16(a);
			kern.UInt16(v);
			kern.Int16((short)(index == 0 ? -40 : 0));
		}

		builder.ExtraTables["kern"] = kern.ToArray();

		// Act
		OpenTypeFont font = OpenTypeFont.Read(builder.Build(), 0, "test.ttf");

		// Assert
		Assert.Equal(expected, font.GetKerning(a, v));
	}

	/// <summary>
	/// Builds a GPOS table of -40 for a pair, whose offsets may point at the same tables over and over.
	/// </summary>
	/// <remarks>
	/// The <c>kern</c> feature lists lookup 0 <paramref name="lookupIndexes"/> times, and the lookup list has as many
	/// entries, all naming one extension lookup. Its <paramref name="subtableOffsets"/> offsets name, in turn, one
	/// extension subtable for each of <paramref name="pairSets"/>, each pointing to its own format 1 subtable with that
	/// many pair set offsets, all naming one pair set; only the first subtable covers the pair. With
	/// <paramref name="scripts"/>, each script has its own default language system of 30,000 feature indexes that
	/// name no feature, the language systems overlapping in one run of bytes.
	/// </remarks>
	/// <param name="first">The pair's first glyph.</param>
	/// <param name="second">Its second.</param>
	/// <param name="lookupIndexes">How many lookup indexes the feature lists, and the lookup list holds.</param>
	/// <param name="subtableOffsets">How many subtable offsets the lookup holds; at least as many as subtables.</param>
	/// <param name="pairSets">Each distinct subtable's pair sets; one subtable of one, if not given.</param>
	/// <param name="scripts">How many scripts, 0 for none.</param>
	/// <returns>The table.</returns>
	private static byte[] RepeatedGpos(ushort first, ushort second, int lookupIndexes = 1, int subtableOffsets = 0, int[]? pairSets = null, int scripts = 0)
	{
		pairSets ??= [1];
		subtableOffsets = Math.Max(subtableOffsets, pairSets.Length);

		// The script list: records, script tables, then the run of language systems, every value in it 30,000
		TestFontBuilder.Writer scriptList = new TestFontBuilder.Writer();
		scriptList.UInt16((ushort)scripts);
		int tables = 2 + (6 * scripts);
		int run = tables + (4 * scripts);

		for (int script = 0; script < scripts; script++)
		{
			scriptList.Tag("s" + script.ToString("D3", System.Globalization.CultureInfo.InvariantCulture));
			scriptList.UInt16((ushort)(tables + (4 * script)));
		}

		for (int script = 0; script < scripts; script++)
		{
			// Its language system at the run's start, two bytes further on for each script
			scriptList.UInt16((ushort)(run + (2 * script) - (tables + (4 * script))));
			scriptList.UInt16(0);
		}

		for (int index = 0; index < (scripts == 0 ? 0 : scripts + 30_003); index++)
		{
			scriptList.UInt16(30_000);
		}

		// The feature list: one kern feature
		TestFontBuilder.Writer featureList = new TestFontBuilder.Writer();
		featureList.UInt16(1);
		featureList.Tag("kern");
		featureList.UInt16(8);
		featureList.UInt16(0);
		featureList.UInt16((ushort)lookupIndexes);
		featureList.Zeros(lookupIndexes * 2);

		// The lookup list, every entry naming the one lookup after it
		TestFontBuilder.Writer lookupList = new TestFontBuilder.Writer();
		lookupList.UInt16((ushort)lookupIndexes);

		for (int index = 0; index < lookupIndexes; index++)
		{
			lookupList.UInt16((ushort)(2 + (2 * lookupIndexes)));
		}

		// The lookup: type 9, its offsets naming the extension subtables in turn, each one's 32-bit offset naming its
		// pair subtable, laid out after all of them
		int extensions = 6 + (2 * subtableOffsets);
		lookupList.UInt16(9);
		lookupList.UInt16(0);
		lookupList.UInt16((ushort)subtableOffsets);

		for (int index = 0; index < subtableOffsets; index++)
		{
			lookupList.UInt16((ushort)(extensions + (8 * (index % pairSets.Length))));
		}

		List<byte[]> subtables = pairSets.Select((count, index) => FontKerningTests.RepeatedPairs(first, second, count, covers: index == 0)).ToList();
		long at = 8L * pairSets.Length;

		for (int index = 0; index < pairSets.Length; index++)
		{
			lookupList.UInt16(1);
			lookupList.UInt16(2);
			lookupList.UInt32((uint)(at - (8L * index)));
			at += subtables[index].Length;
		}

		subtables.ForEach(lookupList.Bytes);

		byte[] scriptBytes = scriptList.ToArray();
		byte[] featureBytes = featureList.ToArray();
		TestFontBuilder.Writer gpos = new TestFontBuilder.Writer();
		gpos.UInt16(1);
		gpos.UInt16(0);
		gpos.UInt16(10);
		gpos.UInt16((ushort)(10 + scriptBytes.Length));
		gpos.UInt16(checked((ushort)(10 + scriptBytes.Length + featureBytes.Length)));
		gpos.Bytes(scriptBytes);
		gpos.Bytes(featureBytes);
		gpos.Bytes(lookupList.ToArray());

		return gpos.ToArray();
	}

	/// <summary>
	/// Builds a format 1 pair subtable of -40 for a pair, with many pair set offsets all naming one pair set.
	/// </summary>
	/// <param name="first">The pair's first glyph.</param>
	/// <param name="second">Its second.</param>
	/// <param name="pairSets">How many pair set offsets.</param>
	/// <param name="covers">Whether it covers the first glyph, or a glyph the font hasn't.</param>
	/// <returns>The subtable.</returns>
	private static byte[] RepeatedPairs(ushort first, ushort second, int pairSets, bool covers)
	{
		// format 1, coverage, XAdvance, no second value record, the pair set offsets, a coverage of one glyph, and
		// the one pair set
		TestFontBuilder.Writer table = new TestFontBuilder.Writer();
		int coverage = 10 + (pairSets * 2);
		table.UInt16(1);
		table.UInt16(checked((ushort)coverage));
		table.UInt16(0x0004);
		table.UInt16(0);
		table.UInt16((ushort)pairSets);

		for (int set = 0; set < pairSets; set++)
		{
			table.UInt16((ushort)(coverage + 6));
		}

		table.UInt16(1);
		table.UInt16(1);
		table.UInt16(covers ? first : (ushort)0xFFFE);
		table.UInt16(1);
		table.UInt16(second);
		table.Int16(-40);

		return table.ToArray();
	}

	/// <summary>
	/// Makes a format 1 subtable of pairs.
	/// </summary>
	/// <param name="pairs">The first and second glyphs and the adjustment.</param>
	/// <returns>The subtable.</returns>
	private static TestFontBuilder.PairSubtable Pairs(params (ushort First, ushort Second, short Value)[] pairs)
	{
		TestFontBuilder.PairSubtable subtable = new TestFontBuilder.PairSubtable();
		subtable.Pairs.AddRange(pairs);

		return subtable;
	}
}
