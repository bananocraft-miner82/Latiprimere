using System.Text;

namespace Latiprimere.Documents.Fonts;

/// <summary>
/// A font's names, from its <c>name</c> table: its family and style, its full name and its PostScript name.
/// </summary>
/// <remarks>
/// Windows's Unicode names are preferred, in US English, then in any language; then the Unicode platform's; then
/// Macintosh's, whose non-ASCII letters are kept as U+FFFD. A name record that reaches outside the table is skipped,
/// as names are only for messages, lists and the PDF's font name.
/// </remarks>
/// <param name="Family">The family, name 1, such as <c>Noto Sans</c>.</param>
/// <param name="Subfamily">The style within it, name 2, such as <c>Bold Italic</c>.</param>
/// <param name="FullName">The full name, name 4, such as <c>Noto Sans Bold Italic</c>.</param>
/// <param name="PostScriptName">The PostScript name, name 6, such as <c>NotoSans-BoldItalic</c>.</param>
/// <param name="TypographicFamily">The typographic family, name 16, for families of more than four styles.</param>
/// <param name="TypographicSubfamily">The typographic style, name 17.</param>
internal sealed record FontNames
(
	string? Family,
	string? Subfamily,
	string? FullName,
	string? PostScriptName,
	string? TypographicFamily,
	string? TypographicSubfamily
)
{
	/// <summary>Gets a font with no names.</summary>
	public static FontNames None { get; } = new FontNames(null, null, null, null, null, null);

	/// <summary>
	/// Reads a font's names.
	/// </summary>
	/// <param name="name">Its <c>name</c> table.</param>
	/// <returns>The names.</returns>
	/// <exception cref="FontFormatException">The table's header or records reach outside it.</exception>
	public static FontNames Read(FontTable name)
	{
		// Header: version, count, storageOffset, then 12-byte records
		ushort count = name.UInt16(2);
		ushort storage = name.UInt16(4);
		name.Require(6, (long)count * 12);
		Dictionary<int, (int Rank, string Value)> best = new Dictionary<int, (int Rank, string Value)>();

		for (int record = 0; record < count; record++)
		{
			long at = 6 + ((long)record * 12);
			ushort platform = name.UInt16(at);
			ushort encoding = name.UInt16(at + 2);
			ushort language = name.UInt16(at + 4);
			ushort id = name.UInt16(at + 6);
			ushort length = name.UInt16(at + 8);
			ushort offset = name.UInt16(at + 10);
			int rank = FontNames.Rank(platform, encoding, language);

			if (id is not (1 or 2 or 4 or 6 or 16 or 17) || rank < 0 || (best.TryGetValue(id, out (int Rank, string Value) held) && held.Rank <= rank))
			{
				continue;
			}

			long start = (long)storage + offset;

			if (start + length > name.Length)
			{
				continue;
			}

			string value = FontNames.Decode(name.Span.Slice((int)start, length), platform);

			if (value.Length > 0)
			{
				best[id] = (rank, value);
			}
		}

		string? get(int id)
		{
			return best.TryGetValue(id, out (int Rank, string Value) found) ? found.Value : null;
		}

		return new FontNames(get(1), get(2), get(4), get(6), get(16), get(17));
	}

	/// <summary>
	/// Ranks a name's platform, encoding and language.
	/// </summary>
	/// <param name="platform">Its platform.</param>
	/// <param name="encoding">Its encoding.</param>
	/// <param name="language">Its language.</param>
	/// <returns>The rank, lower first, or -1 for one that can't be read.</returns>
	private static int Rank(ushort platform, ushort encoding, ushort language)
	{
		return platform switch
		{
			3 when encoding is 0 or 1 or 10 => language == 0x0409 ? 0 : 1,
			0                               => 2,
			1 when encoding == 0            => language == 0 ? 3 : 4,
			_                               => -1
		};
	}

	/// <summary>
	/// Decodes a name, keeping at most <see cref="FontLimits.MaxNameLength"/> characters, without control characters.
	/// </summary>
	/// <param name="bytes">Its bytes.</param>
	/// <param name="platform">Its platform: UTF-16 for Windows and Unicode, Mac Roman for Macintosh.</param>
	/// <returns>The name, trimmed.</returns>
	private static string Decode(ReadOnlySpan<byte> bytes, ushort platform)
	{
		StringBuilder value = new StringBuilder();

		if (platform == 1)
		{
			foreach (byte character in bytes)
			{
				_ = value.Append(character < 0x80 ? (char)character : '\uFFFD');
			}
		}
		else
		{
			_ = value.Append(Encoding.BigEndianUnicode.GetString(bytes[..(bytes.Length & ~1)]));
		}

		for (int index = value.Length - 1; index >= 0; index--)
		{
			if (char.IsControl(value[index]))
			{
				_ = value.Remove(index, 1);
			}
		}

		string text = value.ToString().Trim();

		return text.Length > FontLimits.MaxNameLength ? text[..FontLimits.MaxNameLength] : text;
	}
}
