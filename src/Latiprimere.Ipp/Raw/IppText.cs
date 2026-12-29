using System.Text;

namespace Latiprimere.Ipp.Raw;

/// <summary>
/// Makes text fit for IPP, and text from the other end of a connection fit to log and show.
/// </summary>
internal static class IppText
{
	private const int MaxKeywordLength = 255;  // IPP's limit (RFC 8011, 5.1.4)

	/// <summary>
	/// Takes control characters out of text, and those that break lines or turn the text around, and cuts it to a length in UTF-8.
	/// </summary>
	/// <param name="text">The text.</param>
	/// <param name="maxBytes">The most bytes.</param>
	/// <returns>The text, or <see langword="null"/> if there is none left.</returns>
	internal static string? Clean(string? text, int maxBytes)
	{
		if (text is null)
		{
			return null;
		}

		StringBuilder kept = new StringBuilder();
		Span<char> utf16 = stackalloc char[2];
		int bytes = 0;

		foreach (Rune rune in text.EnumerateRunes())
		{
			if (Rune.IsControl(rune) || IppText.IsLayout(rune))
			{
				continue;
			}

			bytes += rune.Utf8SequenceLength;

			if (bytes > maxBytes)
			{
				break;
			}

			kept.Append(utf16[..rune.EncodeToUtf16(utf16)]);
		}

		string cleaned = kept.ToString().Trim();

		return cleaned.Length > 0 ? cleaned : null;
	}
	/// <summary>
	/// Tells whether a character ends a line or paragraph, or changes the direction of the text after it.
	/// </summary>
	/// <param name="rune">The character.</param>
	/// <returns>Whether it does.</returns>
	private static bool IsLayout(Rune rune)
	{
		return rune.Value is (>= 0x2028 and <= 0x202E) or (>= 0x2066 and <= 0x2069);
	}

	/// <summary>
	/// Tells whether a text is one of IPP's keywords: letters, digits, hyphens, underscores and full stops.
	/// </summary>
	/// <param name="text">The text.</param>
	/// <returns>Whether it is.</returns>
	internal static bool IsKeyword(string text)
	{
		return text.Length is > 0 and <= IppText.MaxKeywordLength
			&& text.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_' or '.');
	}
}
