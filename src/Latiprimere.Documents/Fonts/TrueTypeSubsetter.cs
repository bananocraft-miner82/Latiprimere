using System.Buffers.Binary;

namespace Latiprimere.Documents.Fonts;

/// <summary>
/// Makes a TrueType font's subset for a PDF (ADR 0089, D4): the glyphs a document used and the components of its
/// composite glyphs, renumbered in that order, with the tables a CID font needs.
/// </summary>
/// <remarks>
/// <c>glyf</c> and <c>loca</c> are rebuilt, short or long as the sizes need; <c>hmtx</c>, <c>hhea</c>, <c>maxp</c> and
/// <c>head</c> match them; <c>post</c> is format 3, without glyph names. <c>cvt </c>, <c>fpgm</c> and <c>prep</c> are
/// kept, so hinted fonts print as they're meant to at small sizes, and <c>name</c>. <c>cmap</c> maps no characters: a
/// CID font reaches its glyphs by code, but strict readers, and this reader, look for one. OS/2, the layout and the
/// variation tables are left out, and a variable font prints its default.
/// </remarks>
internal static class TrueTypeSubsetter
{
	private static readonly string[] KeptTables = ["cvt ", "fpgm", "prep", "name"];

	// cmap version 0 with one subtable, Windows Unicode BMP, at 12: format 4, length 24, language 0, one segment, its
	// search fields, then the segment that ends every format 4 subtable, 0xFFFF to 0xFFFF, mapped by idDelta 1 to 0
	private static readonly byte[] EmptyCharacterMap =
	[
		0x00, 0x00, 0x00, 0x01, 0x00, 0x03, 0x00, 0x01, 0x00, 0x00, 0x00, 0x0C,
		0x00, 0x04, 0x00, 0x18, 0x00, 0x00, 0x00, 0x02, 0x00, 0x02, 0x00, 0x00, 0x00, 0x00,
		0xFF, 0xFF, 0x00, 0x00, 0xFF, 0xFF, 0x00, 0x01, 0x00, 0x00,
	];

	/// <summary>
	/// Makes a subset.
	/// </summary>
	/// <param name="font">The font, with TrueType outlines.</param>
	/// <param name="glyphs">The glyphs used, in the order of their codes; the first is glyph 0.</param>
	/// <returns>The subset, whose glyph <c>n</c> is <paramref name="glyphs"/>'s <c>n</c>th, and the components after
	/// them.</returns>
	/// <exception cref="ArgumentException">The font hasn't TrueType outlines.</exception>
	public static byte[] Write(OpenTypeFont font, IReadOnlyList<ushort> glyphs)
	{
		ArgumentNullException.ThrowIfNull(font);
		ArgumentNullException.ThrowIfNull(glyphs);

		TrueTypeGlyphs outlines = font.Glyphs ?? throw new ArgumentException(null, nameof(font));
		FontDirectory directory = font.Directory;

		// The glyphs used, then the components of composites among them, each once, renumbered in this order
		List<ushort> order = new List<ushort>(glyphs);
		Dictionary<ushort, ushort> renumbered = new Dictionary<ushort, ushort>();

		for (int index = 0; index < order.Count; index++)
		{
			_ = renumbered.TryAdd(order[index], (ushort)index);
		}

		for (int index = 0; index < order.Count; index++)
		{
			foreach ((_, ushort component) in TrueTypeSubsetter.ReadComponents(outlines, order[index]))
			{
				if (renumbered.TryAdd(component, (ushort)order.Count))
				{
					order.Add(component);
				}
			}
		}

		// glyf: each glyph's data, its components renumbered, padded to an even length so short loca can reach it
		using MemoryStream glyf = new MemoryStream();
		long[] offsets = new long[order.Count + 1];

		for (int index = 0; index < order.Count; index++)
		{
			offsets[index] = glyf.Position;
			byte[] data = TrueTypeSubsetter.ReadGlyph(outlines, order[index]);

			foreach ((int at, ushort component) in TrueTypeSubsetter.ReadComponents(outlines, order[index]))
			{
				BinaryPrimitives.WriteUInt16BigEndian(data.AsSpan(at), renumbered[component]);
			}

			glyf.Write(data);
			glyf.Write(new byte[data.Length % 2]);
		}

		offsets[order.Count] = glyf.Position;

		bool isLong = glyf.Length > 0x1FFFE;
		byte[] loca = new byte[(order.Count + 1) * (isLong ? 4 : 2)];

		for (int index = 0; index <= order.Count; index++)
		{
			if (isLong)
			{
				BinaryPrimitives.WriteUInt32BigEndian(loca.AsSpan(index * 4), (uint)offsets[index]);
			}
			else
			{
				BinaryPrimitives.WriteUInt16BigEndian(loca.AsSpan(index * 2), (ushort)(offsets[index] / 2));
			}
		}

		Dictionary<string, byte[]> tables = new Dictionary<string, byte[]>(StringComparer.Ordinal)
		{
			["glyf"] = glyf.ToArray(),
			["loca"] = loca,
			["hmtx"] = TrueTypeSubsetter.WriteMetrics(directory, order),
		};

		byte[] head = directory.Get("head").Span[..54].ToArray();
		BinaryPrimitives.WriteInt16BigEndian(head.AsSpan(50), (short)(isLong ? 1 : 0));
		tables["head"] = head;

		byte[] hhea = directory.Get("hhea").Span[..36].ToArray();
		BinaryPrimitives.WriteUInt16BigEndian(hhea.AsSpan(34), (ushort)order.Count);
		tables["hhea"] = hhea;

		// maxp's maxima still hold for fewer glyphs; only the count changes
		FontTable maxpTable = directory.Get("maxp");
		byte[] maxp = maxpTable.Span[..Math.Min(maxpTable.Length, 32)].ToArray();
		BinaryPrimitives.WriteUInt16BigEndian(maxp.AsSpan(4), (ushort)order.Count);
		tables["maxp"] = maxp;

		tables["post"] = TrueTypeSubsetter.WritePost(directory);
		tables["cmap"] = TrueTypeSubsetter.EmptyCharacterMap;

		foreach (string tag in TrueTypeSubsetter.KeptTables)
		{
			if (directory.TryGet(tag, out FontTable table) && table.Length > 0)
			{
				tables[tag] = table.Span.ToArray();
			}
		}

		return SfntWriter.Write(0x00010000, tables);
	}

	/// <summary>
	/// Writes a face whole, with every table it has, for a font whose licence forbids subsetting it.
	/// </summary>
	/// <param name="font">The font.</param>
	/// <returns>The face, as a font file of its own, also when it came from a collection.</returns>
	public static byte[] WriteWhole(OpenTypeFont font)
	{
		ArgumentNullException.ThrowIfNull(font);

		FontDirectory directory = font.Directory;
		Dictionary<string, byte[]> tables = new Dictionary<string, byte[]>(StringComparer.Ordinal);

		foreach (string tag in directory.Tags)
		{
			// DSIG signs the file it came from, which this isn't
			if (tag != "DSIG" && directory.TryGet(tag, out FontTable table))
			{
				tables[tag] = table.Span.ToArray();
			}
		}

		return SfntWriter.Write(directory.Signature == 0x74727565 ? 0x00010000 : directory.Signature, tables);
	}

	/// <summary>
	/// Reads a glyph's data, empty for one whose outline can't be used.
	/// </summary>
	/// <param name="outlines">The font's glyphs.</param>
	/// <param name="glyph">The glyph.</param>
	/// <returns>A copy of its data.</returns>
	private static byte[] ReadGlyph(TrueTypeGlyphs outlines, ushort glyph)
	{
		return outlines.IsUsable(glyph) ? outlines.GetGlyph(glyph).Span.ToArray() : [];
	}

	/// <summary>
	/// Reads a usable glyph's components.
	/// </summary>
	/// <param name="outlines">The font's glyphs.</param>
	/// <param name="glyph">The glyph.</param>
	/// <returns>Its components, or none for a simple glyph or one that can't be used.</returns>
	private static List<(int At, ushort Glyph)> ReadComponents(TrueTypeGlyphs outlines, ushort glyph)
	{
		return outlines.IsUsable(glyph) ? TrueTypeGlyphs.ReadComponents(outlines.GetGlyph(glyph)) : [];
	}

	/// <summary>
	/// Writes <c>hmtx</c> for the subset: each glyph's advance and left side bearing.
	/// </summary>
	/// <param name="directory">The font's tables.</param>
	/// <param name="order">The subset's glyphs, by their indexes in the font.</param>
	/// <returns>The table.</returns>
	private static byte[] WriteMetrics(FontDirectory directory, List<ushort> order)
	{
		FontTable hmtx = directory.Get("hmtx");
		int longMetrics = directory.Get("hhea").UInt16(34);
		byte[] metrics = new byte[order.Count * 4];

		for (int index = 0; index < order.Count; index++)
		{
			int glyph = order[index];
			long advanceAt = (long)Math.Min(glyph, longMetrics - 1) * 4;
			long bearingAt = glyph < longMetrics ? (glyph * 4L) + 2 : (longMetrics * 4L) + ((glyph - longMetrics) * 2L);

			// A font may leave its last bearings out; they're 0 then, as the outline's own xMin says
			short bearing = bearingAt + 2 <= hmtx.Length ? hmtx.Int16(bearingAt) : (short)0;
			BinaryPrimitives.WriteUInt16BigEndian(metrics.AsSpan(index * 4), hmtx.UInt16(advanceAt));
			BinaryPrimitives.WriteInt16BigEndian(metrics.AsSpan((index * 4) + 2), bearing);
		}

		return metrics;
	}

	/// <summary>
	/// Writes <c>post</c> as format 3, without glyph names, keeping the font's italic angle and underline.
	/// </summary>
	/// <param name="directory">The font's tables.</param>
	/// <returns>The table.</returns>
	private static byte[] WritePost(FontDirectory directory)
	{
		byte[] post = new byte[32];

		if (directory.TryGet("post", out FontTable original) && original.Length >= 32)
		{
			original.Span[..32].CopyTo(post);
		}
		else
		{
			BinaryPrimitives.WriteInt16BigEndian(post.AsSpan(8), -100);
			BinaryPrimitives.WriteInt16BigEndian(post.AsSpan(10), 50);
		}

		BinaryPrimitives.WriteUInt32BigEndian(post, 0x00030000);

		return post;
	}
}
