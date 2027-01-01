namespace Latiprimere;

/// <summary>
/// Reads the TXT record of a DNS-SD announcement: its keys, lists and UUIDs.
/// </summary>
internal static class DnsSdText
{
	/// <summary>The prefix of a UUID written as a URN, as <c>printer-uuid</c> is.</summary>
	private const string UuidUrnPrefix = "urn:uuid:";

	/// <summary>
	/// Parses TXT entries into a dictionary. Keys are case-insensitive, as DNS-SD specifies; the first occurrence of a
	/// key wins, and entries without '=' are ignored.
	/// </summary>
	/// <param name="entries">The TXT entries.</param>
	/// <returns>The keys and values.</returns>
	internal static Dictionary<string, string> Parse(IEnumerable<string> entries)
	{
		Dictionary<string, string> values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

		foreach (string entry in entries)
		{
			int separator = entry.IndexOf('=', StringComparison.Ordinal);

			if (separator > 0)
			{
				values.TryAdd(entry[..separator], entry[(separator + 1)..]);
			}
		}

		return values;
	}

	/// <summary>
	/// Splits a comma-separated TXT value.
	/// </summary>
	/// <param name="value">The value, or <see langword="null"/>.</param>
	/// <returns>The trimmed, non-empty items.</returns>
	internal static IReadOnlyList<string> SplitList(string? value)
	{
		if (string.IsNullOrWhiteSpace(value))
		{
			return Array.Empty<string>();
		}

		return value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
	}

	/// <summary>
	/// Returns <see langword="null"/> for blank values.
	/// </summary>
	/// <param name="value">The value.</param>
	/// <returns>The value, or <see langword="null"/>.</returns>
	internal static string? NullIfBlank(string? value)
	{
		return string.IsNullOrWhiteSpace(value) ? null : value;
	}

	/// <summary>
	/// Puts a UUID into one form for comparison: lower case, without a <c>urn:uuid:</c> prefix.
	/// </summary>
	/// <param name="value">The UUID as announced or as reported in <c>printer-uuid</c>.</param>
	/// <returns>The UUID, or <see langword="null"/> if <paramref name="value"/> is blank.</returns>
	internal static string? NormalizeUuid(string? value)
	{
		string? uuid = DnsSdText.NullIfBlank(value)?.Trim();

		if (uuid is null)
		{
			return null;
		}

		if (uuid.StartsWith(DnsSdText.UuidUrnPrefix, StringComparison.OrdinalIgnoreCase))
		{
			uuid = uuid[DnsSdText.UuidUrnPrefix.Length..];
		}

		return uuid.ToLowerInvariant();
	}
}
