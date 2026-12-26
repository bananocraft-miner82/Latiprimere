namespace Latiprimere.Documents.Fonts;

/// <summary>
/// A CFF INDEX: a count, then offsets, then the data of each item (Adobe's technical note 5176, 5). Its offsets are
/// checked when it's read: each within the table, none before the one before.
/// </summary>
internal sealed class CffIndex
{
	private readonly FontTable data;  // The items' data; offset 1 is its start
	private readonly int[] offsets;   // Each item's start, from 0, and the end of the last

	/// <summary>
	/// Initialises a new instance of the <see cref="CffIndex"/> class.
	/// </summary>
	/// <param name="data">The items' data.</param>
	/// <param name="offsets">Each item's start, and the last's end.</param>
	/// <param name="end">Where the INDEX ends in its table.</param>
	private CffIndex(FontTable data, int[] offsets, long end)
	{
		this.data = data;
		this.offsets = offsets;
		this.End = end;
	}

	/// <summary>Gets how many items it holds.</summary>
	public int Count
	{
		get
		{
			return this.offsets.Length - 1;
		}
	}

	/// <summary>Gets where it ends in its table, where what follows it starts.</summary>
	public long End { get; }

	/// <summary>
	/// Reads an INDEX.
	/// </summary>
	/// <param name="table">The CFF table.</param>
	/// <param name="at">Where the INDEX starts.</param>
	/// <returns>The INDEX.</returns>
	/// <exception cref="FontFormatException">It's damaged.</exception>
	public static CffIndex Read(FontTable table, long at)
	{
		// count, offSize, then count + 1 offsets of offSize bytes, from 1; an empty INDEX is its count alone
		int count = table.UInt16(at);

		if (count == 0)
		{
			return new CffIndex(table.Slice(at + 2, 0), [0], at + 2);
		}

		int size = table.UInt8(at + 2);

		if (size is < 1 or > 4)
		{
			throw FontFormatException.Damaged(table.Tag);
		}

		long offsetsAt = at + 3;
		table.Require(offsetsAt, (long)(count + 1) * size);
		long dataAt = offsetsAt + ((long)(count + 1) * size);
		int[] offsets = new int[count + 1];
		long previous = 1;

		for (int index = 0; index <= count; index++)
		{
			long offset = 0;

			for (int part = 0; part < size; part++)
			{
				offset = (offset << 8) | table.UInt8(offsetsAt + ((long)index * size) + part);
			}

			if ((index == 0 && offset != 1) || offset < previous || dataAt + offset - 1 > table.Length)
			{
				throw FontFormatException.Damaged(table.Tag);
			}

			offsets[index] = (int)(offset - 1);
			previous = offset;
		}

		return new CffIndex(table.Slice(dataAt, offsets[count]), offsets, dataAt + offsets[count]);
	}

	/// <summary>
	/// Gets an item.
	/// </summary>
	/// <param name="index">Its index.</param>
	/// <returns>Its data.</returns>
	/// <exception cref="ArgumentOutOfRangeException">It hasn't got one.</exception>
	public FontTable Get(int index)
	{
		ArgumentOutOfRangeException.ThrowIfNegative(index);
		ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, this.Count);

		return this.data.Slice(this.offsets[index], this.offsets[index + 1] - this.offsets[index]);
	}
}
