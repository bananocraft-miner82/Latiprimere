namespace Latiprimere.Documents.Fonts;

/// <summary>
/// Kerning from a font's <c>kern</c> table, used where it has none in GPOS (ADR 0089, D5): the Windows version's
/// horizontal format 0 subtables, their pairs sorted by glyph. Apple's version, and subtables of minimum, cross-stream
/// or other formats, are left out.
/// </summary>
internal sealed class KernTableKerning : IFontKerning
{
	private const ushort Horizontal = 0x0001;
	private const ushort Minimum = 0x0002;
	private const ushort CrossStream = 0x0004;
	private const ushort Override = 0x0008;

	private readonly List<(FontTable Pairs, int Count, bool Override)> subtables;

	/// <summary>
	/// Initialises a new instance of the <see cref="KernTableKerning"/> class.
	/// </summary>
	/// <param name="subtables">Each subtable's pairs, their count, and whether it replaces what came before.</param>
	private KernTableKerning(List<(FontTable Pairs, int Count, bool Override)> subtables)
	{
		this.subtables = subtables;
	}

	/// <summary>
	/// Reads a <c>kern</c> table.
	/// </summary>
	/// <param name="kern">The table.</param>
	/// <returns>Its kerning, or <see langword="null"/> if it has none that's used, is damaged, or has more subtables
	/// than <see cref="FontLimits.MaxKerningSubtables"/>: a damaged table costs only the kerning, not the font.</returns>
	public static KernTableKerning? TryRead(FontTable kern)
	{
		try
		{
			// The Windows version: version 0, nTables, then each subtable's version, length and coverage
			if (kern.UInt16(0) != 0)
			{
				return null;
			}

			ushort tableCount = kern.UInt16(2);
			List<(FontTable Pairs, int Count, bool Override)> subtables = new List<(FontTable Pairs, int Count, bool Override)>();
			long at = 4;

			for (int table = 0; table < tableCount && at < kern.Length; table++)
			{
				ushort length = kern.UInt16(at + 2);
				ushort coverage = kern.UInt16(at + 4);
				int format = coverage >> 8;

				if (format == 0 && (coverage & (KernTableKerning.Horizontal | KernTableKerning.Minimum | KernTableKerning.CrossStream)) == KernTableKerning.Horizontal)
				{
					// nPairs, searchRange, entrySelector, rangeShift, then 6-byte pairs. A subtable's 16-bit length
					// overflows when it has more than 10,920 pairs, so its pairs are counted, not its length
					ushort count = kern.UInt16(at + 6);
					FontTable pairs = kern.Slice(at + 14, (long)count * 6);
					subtables.Add((pairs, count, (coverage & KernTableKerning.Override) != 0));

					// Each pair of glyphs tries every subtable, so a font with more than the limit has no kerning
					if (subtables.Count > FontLimits.MaxKerningSubtables)
					{
						return null;
					}

					at += 14 + ((long)count * 6);
				}
				else
				{
					at += Math.Max(length, (ushort)6);
				}
			}

			return subtables.Count > 0 ? new KernTableKerning(subtables) : null;
		}
		catch (FontFormatException)
		{
			return null;
		}
	}

	/// <inheritdoc/>
	public int GetAdjustment(ushort first, ushort second)
	{
		uint key = ((uint)first << 16) | second;
		int total = 0;

		foreach ((FontTable pairs, int count, bool replaces) in this.subtables)
		{
			int low = 0;
			int high = count - 1;

			while (low <= high)
			{
				int middle = low + ((high - low) / 2);
				uint found = pairs.UInt32((long)middle * 6);

				if (found < key)
				{
					low = middle + 1;
				}
				else if (found > key)
				{
					high = middle - 1;
				}
				else
				{
					int value = pairs.Int16(((long)middle * 6) + 4);
					total = replaces ? value : total + value;

					break;
				}
			}
		}

		return total;
	}
}
