namespace Latiprimere.Documents.Text;

/// <summary>
/// Checks .NET format strings from a template can't ask for huge text: <c>F999999999</c> fits in a few characters
/// but asks for a billion digits, and <c>{0,999999}</c> for a million spaces.
/// </summary>
internal static class FormatLimits
{
	/// <summary>The most digits a standard format's precision may have: 2, so at most 99.</summary>
	internal const int MaxPrecisionDigits = 2;

	/// <summary>The most digits a composite format's alignment may have: 2, so at most 99 wide.</summary>
	internal const int MaxAlignmentDigits = 2;

	/// <summary>
	/// Tells whether a format for one value asks for a precision of more than <see cref="MaxPrecisionDigits"/>
	/// digits, as a standard format such as <c>F2</c> or <c>D10</c> does: a letter, then digits.
	/// </summary>
	/// <param name="format">The format.</param>
	/// <returns><see langword="true"/> if it does.</returns>
	internal static bool HasLargePrecision(string format)
	{
		ArgumentNullException.ThrowIfNull(format);

		// Custom formats repeat a character for each digit, so their length bounds them; only a standard format's
		// precision is a number
		return format.Length > 1 + FormatLimits.MaxPrecisionDigits
			&& char.IsAsciiLetter(format[0])
			&& format.AsSpan(1).TrimStart('0').Length > FormatLimits.MaxPrecisionDigits
			&& !format.AsSpan(1).ContainsAnyExceptInRange('0', '9');
	}

	/// <summary>
	/// Tells whether a composite format, such as <c>Page {0} of {1}</c>, has an item whose alignment or format asks
	/// for more than <see cref="MaxAlignmentDigits"/> or <see cref="MaxPrecisionDigits"/> digits.
	/// </summary>
	/// <param name="format">The composite format.</param>
	/// <returns><see langword="true"/> if one does. A format that isn't well formed gives <see langword="false"/>,
	/// for <see cref="string.Format(IFormatProvider, string, object[])"/> to refuse.</returns>
	internal static bool HasLargeItem(string format)
	{
		ArgumentNullException.ThrowIfNull(format);

		int index = 0;

		while (index < format.Length)
		{
			if (format[index] != '{')
			{
				index++;

				continue;
			}

			if (index + 1 < format.Length && format[index + 1] == '{')
			{
				index += 2;

				continue;
			}

			int end = format.IndexOf('}', index + 1);

			if (end < 0)
			{
				return false;
			}

			ReadOnlySpan<char> item = format.AsSpan(index + 1, end - index - 1);
			int colon = item.IndexOf(':');
			ReadOnlySpan<char> beforeFormat = colon < 0 ? item : item[..colon];
			int comma = beforeFormat.IndexOf(',');

			if (comma >= 0 && beforeFormat[(comma + 1)..].Trim().TrimStart('-').TrimStart('0').Length > FormatLimits.MaxAlignmentDigits)
			{
				return true;
			}

			if (colon >= 0 && FormatLimits.HasLargePrecision(item[(colon + 1)..].ToString()))
			{
				return true;
			}

			index = end + 1;
		}

		return false;
	}
}
