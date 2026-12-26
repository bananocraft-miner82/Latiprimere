using Latiprimere.Documents.Resources;

namespace Latiprimere.Documents.Fonts;

/// <summary>
/// The tables of one face of a TrueType or OpenType file, or of a collection of them (ADR 0089, D1): the file's
/// signature, its table directory, and, for a collection, the face chosen by its index.
/// </summary>
/// <remarks>
/// Only the tables asked for are checked against the file, so a table the reader never uses, such as a damaged
/// digital signature, doesn't refuse a font that is otherwise sound.
/// </remarks>
internal sealed class FontDirectory
{
	private const uint TrueTypeVersion = 0x00010000;
	private const uint AppleTrueType = 0x74727565;  // 'true'
	private const uint OpenTypeCff = 0x4F54544F;    // 'OTTO'
	private const uint Collection = 0x74746366;     // 'ttcf'
	private const uint Woff = 0x774F4646;           // 'wOFF'
	private const uint Woff2 = 0x774F4632;          // 'wOF2'
	private const uint AppleType1 = 0x74797031;     // 'typ1'

	private readonly byte[] data;
	private readonly Dictionary<string, (uint Offset, uint Length)> tables;

	/// <summary>
	/// Initialises a new instance of the <see cref="FontDirectory"/> class.
	/// </summary>
	/// <param name="data">The whole file.</param>
	/// <param name="signature">The face's sfnt version.</param>
	/// <param name="faceCount">How many faces the file has.</param>
	/// <param name="tables">The face's tables, by tag.</param>
	private FontDirectory(byte[] data, uint signature, int faceCount, Dictionary<string, (uint Offset, uint Length)> tables)
	{
		this.data = data;
		this.Signature = signature;
		this.FaceCount = faceCount;
		this.tables = tables;
	}

	/// <summary>Gets the face's sfnt version: <c>0x00010000</c> or <c>true</c> for TrueType, <c>OTTO</c> for CFF.</summary>
	public uint Signature { get; }

	/// <summary>Gets how many faces the file has: 1, or a collection's count.</summary>
	public int FaceCount { get; }

	/// <summary>Gets the face's tables' tags.</summary>
	public IEnumerable<string> Tags
	{
		get
		{
			return this.tables.Keys;
		}
	}

	/// <summary>Gets the whole file.</summary>
	public byte[] Data
	{
		get
		{
			return this.data;
		}
	}

	/// <summary>
	/// Reads a file's directory, for one of its faces.
	/// </summary>
	/// <param name="data">The whole file.</param>
	/// <param name="index">The face: 0 for a single font, or its place in a collection.</param>
	/// <param name="source">What the font is called in messages, such as its file's name.</param>
	/// <returns>The directory.</returns>
	/// <exception cref="ArgumentException">The file isn't a TrueType or OpenType font or collection, is a format that
	/// can't be used, or its directory is damaged.</exception>
	/// <exception cref="ArgumentOutOfRangeException">The file has no face <paramref name="index"/>.</exception>
	public static FontDirectory Read(byte[] data, int index, string source)
	{
		ArgumentNullException.ThrowIfNull(data);
		ArgumentNullException.ThrowIfNull(source);

		FontDirectory.CheckFormat(data, source);

		try
		{
			FontTable file = new FontTable(null, data, 0, data.Length);
			uint signature = file.UInt32(0);
			int faceCount = 1;
			uint directoryOffset = 0;

			if (signature == FontDirectory.Collection)
			{
				// TTC header: tag, version, numFonts, then each face's offset
				uint count = file.UInt32(8);
				file.Require(12, (long)count * 4);
				faceCount = (int)count;

				if (index < 0 || index >= faceCount)
				{
					throw new ArgumentOutOfRangeException(nameof(index), index, ExceptionMessages.FormatFontCollectionIndex(source, faceCount, index));
				}

				directoryOffset = file.UInt32(12 + ((long)index * 4));
				signature = file.UInt32(directoryOffset);

				if (signature is not (FontDirectory.TrueTypeVersion or FontDirectory.AppleTrueType or FontDirectory.OpenTypeCff))
				{
					throw FontFormatException.Damaged(null);
				}
			}
			else if (index != 0)
			{
				throw new ArgumentOutOfRangeException(nameof(index), index, ExceptionMessages.FormatFontNotCollection(source, index));
			}

			// Offset table: sfntVersion, numTables, searchRange, entrySelector, rangeShift, then 16-byte records
			ushort tableCount = file.UInt16(directoryOffset + 4);
			file.Require(directoryOffset + 12, (long)tableCount * 16);
			Dictionary<string, (uint Offset, uint Length)> tables = new Dictionary<string, (uint Offset, uint Length)>(StringComparer.Ordinal);

			for (int table = 0; table < tableCount; table++)
			{
				long record = directoryOffset + 12 + ((long)table * 16);
				string tag = file.Tag4(record);
				_ = tables.TryAdd(tag, (file.UInt32(record + 8), file.UInt32(record + 12)));
			}

			return new FontDirectory(data, signature, faceCount, tables);
		}
		catch (FontFormatException)
		{
			throw new ArgumentException(ExceptionMessages.FormatFontDirectoryDamaged(source), nameof(data));
		}
	}

	/// <summary>
	/// Gets whether the face has a table.
	/// </summary>
	/// <param name="tag">Its tag, such as <c>GPOS</c>.</param>
	/// <returns>Whether it has.</returns>
	public bool Has(string tag)
	{
		return this.tables.ContainsKey(tag);
	}

	/// <summary>
	/// Gets a table the font must have.
	/// </summary>
	/// <param name="tag">Its tag, such as <c>head</c>.</param>
	/// <returns>The table.</returns>
	/// <exception cref="FontFormatException">The font hasn't got it, or it reaches outside the file.</exception>
	public FontTable Get(string tag)
	{
		return this.TryGet(tag, out FontTable table) ? table : throw FontFormatException.Missing(tag);
	}

	/// <summary>
	/// Gets a table the font may have.
	/// </summary>
	/// <param name="tag">Its tag, such as <c>OS/2</c>.</param>
	/// <param name="table">The table, if it has it.</param>
	/// <returns>Whether it has.</returns>
	/// <exception cref="FontFormatException">It reaches outside the file.</exception>
	public bool TryGet(string tag, out FontTable table)
	{
		if (!this.tables.TryGetValue(tag, out (uint Offset, uint Length) entry))
		{
			table = default;

			return false;
		}

		if (entry.Offset > int.MaxValue)
		{
			throw FontFormatException.Damaged(tag);
		}

		table = new FontTable(tag, this.data, (int)entry.Offset, entry.Length);

		return true;
	}

	/// <summary>
	/// Refuses files that aren't TrueType or OpenType, naming the format where it's one known.
	/// </summary>
	/// <param name="data">The file.</param>
	/// <param name="source">What the font is called in messages.</param>
	private static void CheckFormat(byte[] data, string source)
	{
		if (data.Length > FontLimits.MaxFileLength)
		{
			throw new ArgumentException(ExceptionMessages.FormatFontTooLarge(source, data.Length, FontLimits.MaxFileLength), nameof(data));
		}

		uint signature = data.Length >= 4 ? (uint)((data[0] << 24) | (data[1] << 16) | (data[2] << 8) | data[3]) : 0;

		if (signature is FontDirectory.Woff or FontDirectory.Woff2)
		{
			throw new ArgumentException(ExceptionMessages.FormatFontWoff(source), nameof(data));
		}

		// PostScript Type 1: as text (%!PS-AdobeFont, %!FontType1), as PFB segments (0x80 0x01), or wrapped by Apple
		if (signature == FontDirectory.AppleType1 || data.AsSpan().StartsWith("%!"u8) || (data.Length >= 2 && data[0] == 0x80 && data[1] == 0x01))
		{
			throw new ArgumentException(ExceptionMessages.FormatFontType1(source), nameof(data));
		}

		if (data.Length < 12 || signature is not (FontDirectory.TrueTypeVersion or FontDirectory.AppleTrueType or FontDirectory.OpenTypeCff or FontDirectory.Collection))
		{
			throw new ArgumentException(ExceptionMessages.FormatFontNotOpenType(source), nameof(data));
		}
	}
}
