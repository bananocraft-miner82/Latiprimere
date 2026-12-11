namespace Latiprimere.Documents.Commands;

/// <summary>
/// Names characters in messages, shared with Latiprimere.Documents with the barcode checks (ADR 0078, D8).
/// </summary>
internal static class CharacterNames
{
	/// <summary>
	/// Describes a character for a message: itself, or its code for a control character.
	/// </summary>
	/// <param name="character">The character.</param>
	/// <returns>The description.</returns>
	internal static string Describe(char character)
	{
		return char.IsControl(character) || char.IsWhiteSpace(character)
			? FormattableString.Invariant($"U+{(int)character:X4}")
			: FormattableString.Invariant($"'{character}' (U+{(int)character:X4})");
	}
}
