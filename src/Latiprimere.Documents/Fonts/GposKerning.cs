namespace Latiprimere.Documents.Fonts;

/// <summary>
/// Kerning from a font's GPOS table (ADR 0089, D5): the pair adjustment lookups (type 2, formats 1 and 2, directly or
/// through extension lookups, type 9) of its <c>kern</c> feature, the first glyph's horizontal advance adjusted.
/// </summary>
/// <remarks>
/// <para>
/// The <c>kern</c> features of every script's default language system are taken together, as no script is told apart
/// from the text: a pair lookup only kerns the glyphs it lists, so a Latin lookup leaves Cyrillic alone. A font whose
/// scripts list none falls back to every <c>kern</c> feature it has.
/// </para>
/// <para>
/// Lookups apply in the order the font lists them, their adjustments added up. Within a lookup the first subtable that
/// kerns the pair applies; a class-based subtable whose value for the pair is 0 lets the next try, as fonts split
/// large class kerning over several. Each subtable's offsets and arrays are checked when the font is read, and a
/// damaged one is left out, so a damaged GPOS costs only kerning, not the font.
/// </para>
/// <para>
/// A lookup that several indexes name is read once, as is a subtable listed twice in one lookup. A font with more
/// kerning subtables or pair sets than <see cref="FontLimits"/> allows has no kerning at all, so its offsets can't
/// make reading it, or kerning each pair, take billions of steps.
/// </para>
/// </remarks>
internal sealed class GposKerning : IFontKerning
{
	private const ushort PairAdjustment = 2;
	private const ushort Extension = 9;
	private const ushort XAdvanceBit = 0x0004;

	private readonly List<PairSubtable[]> lookups;

	/// <summary>
	/// Initialises a new instance of the <see cref="GposKerning"/> class.
	/// </summary>
	/// <param name="lookups">Each kerning lookup's subtables, in order.</param>
	private GposKerning(List<PairSubtable[]> lookups)
	{
		this.lookups = lookups;
	}

	/// <summary>
	/// Reads a GPOS table's kerning.
	/// </summary>
	/// <param name="gpos">The table.</param>
	/// <returns>Its kerning, or <see langword="null"/> if it has no pair adjustments under <c>kern</c>, or its
	/// lists are damaged.</returns>
	public static GposKerning? TryRead(FontTable gpos)
	{
		try
		{
			// Header: majorVersion 1, minorVersion, then the script, feature and lookup lists' offsets
			if (gpos.UInt16(0) != 1)
			{
				return null;
			}

			FontTable scripts = gpos.Slice(gpos.UInt16(4));
			FontTable features = gpos.Slice(gpos.UInt16(6));
			FontTable lookupList = gpos.Slice(gpos.UInt16(8));
			Budget budget = new Budget();
			SortedSet<int> lookupIndexes = GposKerning.FindKerningLookups(scripts, features, budget);
			ushort lookupCount = lookupList.UInt16(0);
			List<PairSubtable[]> lookups = new List<PairSubtable[]>();
			HashSet<int> seen = new HashSet<int>();

			if (budget.IsSpent)
			{
				return null;
			}

			foreach (int index in lookupIndexes.Where(index => index < lookupCount))
			{
				FontTable lookup = lookupList.Slice(lookupList.UInt16(2 + ((long)index * 2)));

				// Several indexes may name one lookup; it's read, and applied, once
				if (!seen.Add(lookup.FileOffset))
				{
					continue;
				}

				PairSubtable[] subtables = GposKerning.ReadLookup(lookup, budget);

				if (budget.IsSpent)
				{
					return null;
				}

				if (subtables.Length > 0)
				{
					lookups.Add(subtables);
				}
			}

			return lookups.Count > 0 ? new GposKerning(lookups) : null;
		}
		catch (FontFormatException)
		{
			return null;
		}
	}

	/// <inheritdoc/>
	public int GetAdjustment(ushort first, ushort second)
	{
		int total = 0;

		try
		{
			foreach (PairSubtable[] subtables in this.lookups)
			{
				foreach (PairSubtable subtable in subtables)
				{
					int? value = subtable.Find(first, second);

					if (value is not null)
					{
						total += value.Value;

						break;
					}
				}
			}
		}
		catch (FontFormatException)
		{
			// Every range a lookup reads was checked when the font was read; this is only a guard
		}

		return total;
	}

	/// <summary>
	/// Finds the lookups of the <c>kern</c> features.
	/// </summary>
	/// <param name="scripts">The script list.</param>
	/// <param name="features">The feature list.</param>
	/// <param name="budget">The list entries still to be read, spent if the lists give more than the limit allows.</param>
	/// <returns>Their lookups' indexes, in order; none once the budget is spent.</returns>
	private static SortedSet<int> FindKerningLookups(FontTable scripts, FontTable features, Budget budget)
	{
		ushort featureCount = features.UInt16(0);
		features.Require(2, (long)featureCount * 6);
		HashSet<int> chosen = new HashSet<int>();
		HashSet<int> languages = new HashSet<int>();

		// Each script's default language system, and its required feature
		ushort scriptCount = scripts.UInt16(0);
		scripts.Require(2, (long)scriptCount * 6);

		for (int script = 0; script < scriptCount; script++)
		{
			FontTable table = scripts.Slice(scripts.UInt16(2 + ((long)script * 6) + 4));
			ushort defaultLanguage = table.UInt16(0);

			if (defaultLanguage == 0)
			{
				continue;
			}

			// LangSys: lookupOrderOffset, requiredFeatureIndex, featureIndexCount, featureIndices; one that several
			// scripts share is read once
			FontTable language = table.Slice(defaultLanguage);

			if (!languages.Add(language.FileOffset))
			{
				continue;
			}

			ushort required = language.UInt16(2);
			ushort count = language.UInt16(4);
			language.Require(6, (long)count * 2);

			if (!budget.TakeEntries(count))
			{
				return [];
			}

			if (required != 0xFFFF)
			{
				_ = chosen.Add(required);
			}

			for (int feature = 0; feature < count; feature++)
			{
				_ = chosen.Add(language.UInt16(6 + ((long)feature * 2)));
			}
		}

		bool isKern(int feature)
		{
			return feature < featureCount && features.Tag4(2 + ((long)feature * 6)) == "kern";
		}

		IEnumerable<int> kerning = chosen.Where(isKern);

		if (!kerning.Any())
		{
			kerning = Enumerable.Range(0, featureCount).Where(isKern);
		}

		SortedSet<int> lookups = new SortedSet<int>();

		foreach (int feature in kerning.ToList())
		{
			// Feature: featureParamsOffset, lookupIndexCount, lookupListIndices
			FontTable table = features.Slice(features.UInt16(2 + ((long)feature * 6) + 4));
			ushort count = table.UInt16(2);
			table.Require(4, (long)count * 2);

			if (!budget.TakeEntries(count))
			{
				return [];
			}

			for (int lookup = 0; lookup < count; lookup++)
			{
				_ = lookups.Add(table.UInt16(4 + ((long)lookup * 2)));
			}
		}

		return lookups;
	}

	/// <summary>
	/// Reads a lookup's pair adjustment subtables, leaving out damaged ones and those of other types.
	/// </summary>
	/// <param name="lookup">The lookup.</param>
	/// <param name="budget">The subtables and pair sets still to be read, spent if the font has more than its limits
	/// allow.</param>
	/// <returns>Its subtables.</returns>
	private static PairSubtable[] ReadLookup(FontTable lookup, Budget budget)
	{
		// Lookup: lookupType, lookupFlag, subTableCount, subtableOffsets
		ushort type = lookup.UInt16(0);

		if (type is not (GposKerning.PairAdjustment or GposKerning.Extension))
		{
			return [];
		}

		ushort count = lookup.UInt16(4);
		lookup.Require(6, (long)count * 2);
		List<PairSubtable> subtables = new List<PairSubtable>();
		HashSet<ushort> offsets = new HashSet<ushort>();

		for (int index = 0; index < count && !budget.IsSpent; index++)
		{
			// A subtable listed again in the same lookup would never apply, as the first one that kerns a pair does
			ushort offset = lookup.UInt16(6 + ((long)index * 2));

			if (!offsets.Add(offset) || !budget.TakeSubtable())
			{
				continue;
			}

			try
			{
				FontTable subtable = lookup.Slice(offset);

				if (type == GposKerning.Extension)
				{
					// ExtensionPosFormat1: posFormat 1, extensionLookupType, a 32-bit offset from itself
					if (subtable.UInt16(0) != 1 || subtable.UInt16(2) != GposKerning.PairAdjustment)
					{
						continue;
					}

					subtable = subtable.Slice(subtable.UInt32(4));
				}

				PairSubtable? pairs = PairSubtable.Read(subtable, budget);

				if (pairs is not null)
				{
					subtables.Add(pairs);
				}
			}
			catch (FontFormatException)
			{
				// A damaged subtable is left out, and the rest kept
			}
		}

		return subtables.ToArray();
	}

	/// <summary>
	/// Finds a glyph's index in a coverage table.
	/// </summary>
	/// <param name="coverage">The table, of format 1 or 2, checked when read.</param>
	/// <param name="glyph">The glyph.</param>
	/// <returns>Its index, or -1 if it isn't covered.</returns>
	private static int FindCoverage(FontTable coverage, ushort glyph)
	{
		ushort format = coverage.UInt16(0);
		int count = coverage.UInt16(2);
		int low = 0;
		int high = count - 1;

		while (low <= high)
		{
			int middle = low + ((high - low) / 2);

			if (format == 1)
			{
				ushort found = coverage.UInt16(4 + ((long)middle * 2));

				if (found == glyph)
				{
					return middle;
				}

				(low, high) = found < glyph ? (middle + 1, high) : (low, middle - 1);
			}
			else
			{
				// RangeRecord: startGlyphID, endGlyphID, startCoverageIndex
				long record = 4 + ((long)middle * 6);
				ushort start = coverage.UInt16(record);
				ushort end = coverage.UInt16(record + 2);

				if (glyph < start)
				{
					high = middle - 1;
				}
				else if (glyph > end)
				{
					low = middle + 1;
				}
				else
				{
					return coverage.UInt16(record + 4) + (glyph - start);
				}
			}
		}

		return -1;
	}

	/// <summary>
	/// Finds a glyph's class in a class definition table.
	/// </summary>
	/// <param name="classes">The table, of format 1 or 2, checked when read.</param>
	/// <param name="glyph">The glyph.</param>
	/// <returns>Its class, 0 for a glyph it doesn't list.</returns>
	private static int FindClass(FontTable classes, ushort glyph)
	{
		ushort format = classes.UInt16(0);

		if (format == 1)
		{
			// startGlyphID, glyphCount, classValueArray
			ushort start = classes.UInt16(2);
			ushort count = classes.UInt16(4);

			return glyph >= start && glyph - start < count ? classes.UInt16(6 + ((long)(glyph - start) * 2)) : 0;
		}

		// classRangeCount, then ClassRangeRecords of startGlyphID, endGlyphID and class
		int low = 0;
		int high = classes.UInt16(2) - 1;

		while (low <= high)
		{
			int middle = low + ((high - low) / 2);
			long record = 4 + ((long)middle * 6);

			if (glyph < classes.UInt16(record))
			{
				high = middle - 1;
			}
			else if (glyph > classes.UInt16(record + 2))
			{
				low = middle + 1;
			}
			else
			{
				return classes.UInt16(record + 4);
			}
		}

		return 0;
	}

	/// <summary>
	/// Checks a coverage table's or class definition's arrays against its bounds.
	/// </summary>
	/// <param name="table">The table.</param>
	/// <param name="isClassDefinition">Whether it's a class definition, rather than coverage.</param>
	/// <returns>The table.</returns>
	/// <exception cref="FontFormatException">It's damaged, or of a format that doesn't exist.</exception>
	private static FontTable CheckGlyphTable(FontTable table, bool isClassDefinition)
	{
		ushort format = table.UInt16(0);

		switch (format)
		{
			case 1 when isClassDefinition:
				table.Require(6, (long)table.UInt16(4) * 2);
				break;
			case 1:
				table.Require(4, (long)table.UInt16(2) * 2);
				break;
			case 2:
				table.Require(4, (long)table.UInt16(2) * 6);
				break;
			default:
				throw FontFormatException.Damaged(table.Tag);
		}

		return table;
	}

	/// <summary>
	/// What's left of the limits on a GPOS table's kerning while it's read (<see cref="FontLimits.MaxKerningListEntries"/>,
	/// <see cref="FontLimits.MaxKerningSubtables"/> and <see cref="FontLimits.MaxKerningPairSets"/>), so a font whose offsets point at the same few bytes over and
	/// over can't make reading it take billions of steps.
	/// </summary>
	private sealed class Budget
	{
		private int subtables = FontLimits.MaxKerningSubtables;
		private int pairSets = FontLimits.MaxKerningPairSets;
		private int entries = FontLimits.MaxKerningListEntries;

		/// <summary>
		/// Gets a value indicating whether a limit has been passed, so the font has no kerning.
		/// </summary>
		public bool IsSpent { get; private set; }

		/// <summary>
		/// Takes a script's feature indexes, or a feature's lookup indexes.
		/// </summary>
		/// <param name="count">How many it has.</param>
		/// <returns>Whether they were within the limit.</returns>
		public bool TakeEntries(int count)
		{
			return this.Take(ref this.entries, count);
		}

		/// <summary>
		/// Takes one subtable.
		/// </summary>
		/// <returns>Whether it was within the limit.</returns>
		public bool TakeSubtable()
		{
			return this.Take(ref this.subtables, 1);
		}

		/// <summary>
		/// Takes a subtable's pair sets.
		/// </summary>
		/// <param name="count">How many it has.</param>
		/// <returns>Whether they were within the limit.</returns>
		public bool TakePairSets(int count)
		{
			return this.Take(ref this.pairSets, count);
		}

		/// <summary>
		/// Takes from one of the limits.
		/// </summary>
		/// <param name="left">What's left of it.</param>
		/// <param name="count">How much to take.</param>
		/// <returns>Whether it was within the limit.</returns>
		private bool Take(ref int left, int count)
		{
			if (this.IsSpent || count > left)
			{
				this.IsSpent = true;

				return false;
			}

			left -= count;

			return true;
		}
	}

	/// <summary>
	/// One pair adjustment subtable, its arrays checked against its bounds when read.
	/// </summary>
	private sealed class PairSubtable
	{
		private readonly FontTable table;      // The subtable
		private readonly FontTable coverage;   // Its first glyphs
		private readonly int format;           // 1, pairs by glyph; 2, pairs by class
		private readonly int recordSize;       // The bytes of one pair's two value records
		private readonly int xAdvanceAt;       // Where the first value record's XAdvance is, or -1 if it has none
		private readonly FontTable classes1;   // Format 2: the first glyph's classes
		private readonly FontTable classes2;   // Format 2: the second glyph's
		private readonly int class1Count;      // Format 2: how many classes of each
		private readonly int class2Count;

		/// <summary>
		/// Initialises a new instance of the <see cref="PairSubtable"/> class.
		/// </summary>
		/// <param name="table">The subtable.</param>
		/// <param name="coverage">Its coverage.</param>
		/// <param name="format">Its format.</param>
		/// <param name="recordSize">The size of both value records.</param>
		/// <param name="xAdvanceAt">Where the first's XAdvance is, or -1.</param>
		/// <param name="classes1">Format 2's first class definition.</param>
		/// <param name="classes2">Its second.</param>
		/// <param name="class1Count">Its first classes.</param>
		/// <param name="class2Count">Its second classes.</param>
		private PairSubtable(FontTable table, FontTable coverage, int format, int recordSize, int xAdvanceAt, FontTable classes1, FontTable classes2, int class1Count, int class2Count)
		{
			this.table = table;
			this.coverage = coverage;
			this.format = format;
			this.recordSize = recordSize;
			this.xAdvanceAt = xAdvanceAt;
			this.classes1 = classes1;
			this.classes2 = classes2;
			this.class1Count = class1Count;
			this.class2Count = class2Count;
		}

		/// <summary>
		/// Reads a pair adjustment subtable, checking every array it holds.
		/// </summary>
		/// <param name="table">The subtable.</param>
		/// <param name="budget">The pair sets still to be checked, spent if this subtable has more.</param>
		/// <returns>It, or <see langword="null"/> if it has no XAdvance for the first glyph, so kerns nothing.</returns>
		/// <exception cref="FontFormatException">It's damaged, or has more pair sets than are left.</exception>
		public static PairSubtable? Read(FontTable table, Budget budget)
		{
			// posFormat, coverageOffset, valueFormat1, valueFormat2, then the format's own fields
			ushort format = table.UInt16(0);
			FontTable coverage = GposKerning.CheckGlyphTable(table.Slice(table.UInt16(2)), isClassDefinition: false);
			ushort valueFormat1 = table.UInt16(4);
			ushort valueFormat2 = table.UInt16(6);
			int size1 = PairSubtable.ValueRecordSize(valueFormat1);
			int recordSize = size1 + PairSubtable.ValueRecordSize(valueFormat2);
			int xAdvanceAt = (valueFormat1 & GposKerning.XAdvanceBit) != 0 ? PairSubtable.ValueRecordSize((ushort)(valueFormat1 & 0x0003)) : -1;

			if (format == 1)
			{
				// pairSetCount, pairSetOffsets; each PairSet a count, then records of secondGlyph and two values
				ushort pairSets = table.UInt16(8);
				table.Require(10, (long)pairSets * 2);

				if (!budget.TakePairSets(pairSets))
				{
					throw FontFormatException.Damaged(table.Tag);
				}

				for (int set = 0; set < pairSets; set++)
				{
					FontTable pairSet = table.Slice(table.UInt16(10 + ((long)set * 2)));
					pairSet.Require(2, (long)pairSet.UInt16(0) * (2 + recordSize));
				}

				return xAdvanceAt < 0 ? null : new PairSubtable(table, coverage, 1, recordSize, xAdvanceAt, default, default, 0, 0);
			}

			if (format == 2)
			{
				// classDef1Offset, classDef2Offset, class1Count, class2Count, then the class records
				FontTable classes1 = GposKerning.CheckGlyphTable(table.Slice(table.UInt16(8)), isClassDefinition: true);
				FontTable classes2 = GposKerning.CheckGlyphTable(table.Slice(table.UInt16(10)), isClassDefinition: true);
				ushort class1Count = table.UInt16(12);
				ushort class2Count = table.UInt16(14);
				table.Require(16, (long)class1Count * class2Count * recordSize);

				return xAdvanceAt < 0 ? null : new PairSubtable(table, coverage, 2, recordSize, xAdvanceAt, classes1, classes2, class1Count, class2Count);
			}

			throw FontFormatException.Damaged(table.Tag);
		}

		/// <summary>
		/// Finds a pair's adjustment.
		/// </summary>
		/// <param name="first">The first glyph.</param>
		/// <param name="second">The second.</param>
		/// <returns>The first glyph's XAdvance adjustment, or <see langword="null"/> if this subtable doesn't kern
		/// the pair and the next should be tried.</returns>
		public int? Find(ushort first, ushort second)
		{
			int index = GposKerning.FindCoverage(this.coverage, first);

			if (index < 0)
			{
				return null;
			}

			if (this.format == 1)
			{
				if (index >= this.table.UInt16(8))
				{
					return null;
				}

				FontTable pairSet = this.table.Slice(this.table.UInt16(10 + ((long)index * 2)));
				int low = 0;
				int high = pairSet.UInt16(0) - 1;
				int stride = 2 + this.recordSize;

				while (low <= high)
				{
					int middle = low + ((high - low) / 2);
					long record = 2 + ((long)middle * stride);
					ushort found = pairSet.UInt16(record);

					if (found == second)
					{
						return pairSet.Int16(record + 2 + this.xAdvanceAt);
					}

					(low, high) = found < second ? (middle + 1, high) : (low, middle - 1);
				}

				return null;
			}

			int class1 = GposKerning.FindClass(this.classes1, first);
			int class2 = GposKerning.FindClass(this.classes2, second);

			if (class1 >= this.class1Count || class2 >= this.class2Count)
			{
				return null;
			}

			long at = 16 + ((((long)class1 * this.class2Count) + class2) * this.recordSize) + this.xAdvanceAt;
			short value = this.table.Int16(at);

			return value == 0 ? null : value;
		}

		/// <summary>
		/// Gets a value record's size: two bytes for each field its format has.
		/// </summary>
		/// <param name="valueFormat">Its format.</param>
		/// <returns>Its size, in bytes.</returns>
		private static int ValueRecordSize(ushort valueFormat)
		{
			return System.Numerics.BitOperations.PopCount((uint)(valueFormat & 0x00FF)) * 2;
		}
	}
}
