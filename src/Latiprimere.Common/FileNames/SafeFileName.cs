using System.Globalization;
using System.Text;

namespace Latiprimere;

/// <summary>
/// Makes a file name to suggest from a name people gave something else, such as a job's.
/// </summary>
internal static class SafeFileName
{
	/// <summary>The most characters a name has, which leaves room for an extension and a folder.</summary>
	internal const int MaxLength = 120;

	/// <summary>The most bytes it has as UTF-8. Linux allows 255, extension included, and a Chinese character takes
	/// three.</summary>
	internal const int MaxBytes = 240;

	/// <summary>The characters Windows allows in no file name. They are replaced on every system, as files move between
	/// them.</summary>
	private const string Refused = "\"<>|:*?\\/";

	/// <summary>The names Windows keeps for devices, with any extension.</summary>
	private static readonly HashSet<string> Devices = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
	{
		"CON", "PRN", "AUX", "NUL",
		"COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
		"LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
	};

	/// <summary>
	/// Makes a file name, without a folder. It gets no extension, and keeps what looks like one.
	/// </summary>
	/// <param name="name">The name, or <see langword="null"/>.</param>
	/// <param name="fallback">The file name to give when nothing of the name can be used.</param>
	/// <returns>The name, with a hyphen in place of each character a file name can't have.</returns>
	internal static string Make(string? name, string fallback)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(fallback);

		// Windows drops dots and spaces at the end, and a dot at the start hides a file on Linux and macOS
		string made = SafeFileName.Replace(name ?? string.Empty).Trim(' ', '.');

		if (made.All(character => character is '-' or ' ' or '.'))
		{
			return fallback;
		}

		return SafeFileName.Devices.Contains(made.Split('.')[0].TrimEnd()) ? $"_{made}" : made;
	}

	/// <summary>
	/// Replaces the characters a file name can't have, and leaves out what is too long.
	/// </summary>
	/// <param name="name">The name.</param>
	/// <returns>What is left of it.</returns>
	private static string Replace(string name)
	{
		StringBuilder made = new StringBuilder();
		int bytes = 0;
		TextElementEnumerator letters = StringInfo.GetTextElementEnumerator(name.Trim());

		// A letter with its accents, or an emoji, is kept whole or left out
		while (letters.MoveNext())
		{
			string letter = letters.GetTextElement();
			bytes += Encoding.UTF8.GetByteCount(letter);

			if (made.Length + letter.Length > SafeFileName.MaxLength || bytes > SafeFileName.MaxBytes)
			{
				break;
			}

			foreach (char character in letter)
			{
				made.Append(char.IsControl(character) || SafeFileName.Refused.Contains(character) ? '-' : character);
			}
		}

		return made.ToString();
	}
}
