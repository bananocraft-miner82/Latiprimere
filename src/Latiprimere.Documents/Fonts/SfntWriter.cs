using System.Buffers.Binary;
using System.Text;

namespace Latiprimere.Documents.Fonts;

/// <summary>
/// Writes an sfnt, a TrueType or OpenType font file, from its tables: the table directory, each table padded to four
/// bytes, their checksums, and <c>head</c>'s <c>checkSumAdjustment</c>, as the OpenType specification has them.
/// </summary>
internal static class SfntWriter
{
	/// <summary>
	/// Writes a font.
	/// </summary>
	/// <param name="signature">Its sfnt version: <c>0x00010000</c> for TrueType, <c>OTTO</c> for CFF.</param>
	/// <param name="tables">Its tables, by tag; <c>head</c>'s <c>checkSumAdjustment</c> is set here.</param>
	/// <returns>The file.</returns>
	public static byte[] Write(uint signature, IReadOnlyDictionary<string, byte[]> tables)
	{
		List<string> tags = tables.Keys.Order(StringComparer.Ordinal).ToList();
		int entrySelector = 0;

		while (2 << entrySelector <= tags.Count)
		{
			entrySelector++;
		}

		int searchRange = 16 << entrySelector;
		int directoryLength = 12 + (16 * tags.Count);
		long length = directoryLength + tags.Sum(tag => (long)SfntWriter.Padded(tables[tag].Length));
		byte[] file = new byte[length];
		Span<byte> span = file;

		BinaryPrimitives.WriteUInt32BigEndian(span, signature);
		BinaryPrimitives.WriteUInt16BigEndian(span[4..], (ushort)tags.Count);
		BinaryPrimitives.WriteUInt16BigEndian(span[6..], (ushort)searchRange);
		BinaryPrimitives.WriteUInt16BigEndian(span[8..], (ushort)entrySelector);
		BinaryPrimitives.WriteUInt16BigEndian(span[10..], (ushort)((16 * tags.Count) - searchRange));

		int offset = directoryLength;
		int headOffset = -1;

		for (int index = 0; index < tags.Count; index++)
		{
			string tag = tags[index];
			byte[] table = tables[tag];
			table.CopyTo(span[offset..]);

			if (tag == "head")
			{
				// Zero while the checksums are worked out
				BinaryPrimitives.WriteUInt32BigEndian(span[(offset + 8)..], 0);
				headOffset = offset;
			}

			Span<byte> record = span.Slice(12 + (16 * index), 16);
			Encoding.ASCII.GetBytes(tag, record);
			BinaryPrimitives.WriteUInt32BigEndian(record[4..], SfntWriter.Checksum(span.Slice(offset, SfntWriter.Padded(table.Length))));
			BinaryPrimitives.WriteUInt32BigEndian(record[8..], (uint)offset);
			BinaryPrimitives.WriteUInt32BigEndian(record[12..], (uint)table.Length);
			offset += SfntWriter.Padded(table.Length);
		}

		if (headOffset >= 0)
		{
			BinaryPrimitives.WriteUInt32BigEndian(span[(headOffset + 8)..], unchecked(0xB1B0AFBA - SfntWriter.Checksum(span)));
		}

		return file;
	}

	/// <summary>
	/// Works out a checksum: the sum of the data's 32-bit words, ignoring overflow.
	/// </summary>
	/// <param name="data">The data, padded to four bytes.</param>
	/// <returns>The checksum.</returns>
	public static uint Checksum(ReadOnlySpan<byte> data)
	{
		uint sum = 0;

		for (int at = 0; at + 4 <= data.Length; at += 4)
		{
			sum = unchecked(sum + BinaryPrimitives.ReadUInt32BigEndian(data[at..]));
		}

		return sum;
	}

	/// <summary>
	/// Rounds a length up to four bytes.
	/// </summary>
	/// <param name="length">The length.</param>
	/// <returns>The length padded.</returns>
	private static int Padded(int length)
	{
		return (length + 3) & ~3;
	}
}
