using System.Text;

namespace Latiprimere.Documents.Commands;

/// <summary>
/// The single-byte code pages label and receipt printers take, from .NET's code page provider, which is part of the
/// runtime and safe to trim.
/// </summary>
internal static class CodePages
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

	/// <summary>
	/// Gets a code page's encoding, which throws on a character it lacks, or writes a replacement for it.
	/// </summary>
	/// <param name="codePage">The code page, such as 850.</param>
	/// <param name="unknownCharacter">The character to write for one the code page lacks, or <see langword="null"/>
	/// to throw.</param>
	/// <returns>The encoding.</returns>
	internal static Encoding Get(int codePage, char? unknownCharacter)
	{
		EncoderFallback fallback = unknownCharacter is char replacement
			? new EncoderReplacementFallback(replacement.ToString())
			: EncoderFallback.ExceptionFallback;

		return CodePagesEncodingProvider.Instance.GetEncoding(codePage, fallback, DecoderFallback.ReplacementFallback)
			?? throw new InvalidOperationException(FormattableString.Invariant($"Code page {codePage} isn't available."));
	}
}
