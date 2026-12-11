using System.Globalization;
using Latiprimere.Documents.Fonts;
using Latiprimere.Documents.Resources;

namespace Latiprimere.Documents.Text;

/// <summary>
/// Encodes runs of text in their fonts and measures each character, with its kerning (ADR 0078, D3 and D4).
/// Characters a font can't show, and control characters other than line breaks, are refused, naming the character
/// and where it is, or replaced by the style's <see cref="TextStyle.MissingCharacter"/>.
/// </summary>
internal static class TextShaper
{
	/// <summary>The most characters of the text a message quotes.</summary>
	private const int QuotedLength = 40;

	/// <summary>
	/// Encodes and measures runs of text.
	/// </summary>
	/// <param name="runs">The runs, in order.</param>
	/// <returns>Each character, with a line break for each of the text's own; a <c>\r\n</c> is one.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="runs"/>, or a run, is <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException">A character can't be shown in its font, or is a control character, and
	/// its style has no <see cref="TextStyle.MissingCharacter"/>; or that character itself can't be shown.</exception>
	internal static List<ShapedCharacter> Shape(IReadOnlyList<StyledText> runs)
	{
		ArgumentNullException.ThrowIfNull(runs);

		List<ShapedCharacter> shaped = new List<ShapedCharacter>();

		foreach (StyledText run in runs)
		{
			ArgumentNullException.ThrowIfNull(run);
			TextShaper.ShapeRun(run, shaped);
		}

		return shaped;
	}

	/// <summary>
	/// Encodes and measures one run.
	/// </summary>
	/// <param name="run">The run.</param>
	/// <param name="shaped">Where its characters go.</param>
	private static void ShapeRun(StyledText run, List<ShapedCharacter> shaped)
	{
		string text = run.Text;
		TextStyle style = run.Style;
		IDocumentFont font = DocumentFonts.Resolve(style);
		double scale = style.Size / 1000;
		ushort? previous = null; // The last code shown, for kerning

		for (int index = 0; index < text.Length; index++)
		{
			char character = text[index];

			if (character is '\n' or '\r' or '\u2028' or '\u2029')
			{
				if (character == '\r' && index + 1 < text.Length && text[index + 1] == '\n')
				{
					index++;
				}

				shaped.Add(new ShapedCharacter('\n', CharacterKind.LineBreak, 0, font, style, 0, 0));
				previous = null;

				continue;
			}

			if (character == '\u00AD')
			{
				// Shown only where a line breaks, as the hyphen WinAnsiEncoding's 0xAD is; a font without one breaks
				// there without a hyphen
				bool hasHyphen = font.TryEncode('\u00AD', out ushort hyphen);
				shaped.Add(new ShapedCharacter(character, CharacterKind.SoftHyphen, hyphen, font, style, hasHyphen ? (font.GetAdvance(hyphen) * scale) + style.LetterSpacing.Points : 0, 0));

				continue;
			}

			int length = char.IsHighSurrogate(character) && index + 1 < text.Length && char.IsLowSurrogate(text[index + 1]) ? 2 : 1;

			if (char.IsControl(character) || !font.TryEncode(character, out ushort code) || length == 2)
			{
				char replacement = TextShaper.Replace(text, index, length, style, font);
				index += length - 1;
				character = replacement;
				font.TryEncode(replacement, out code);
			}

			CharacterKind kind = character switch
			{
				' '                          => CharacterKind.Space,
				'-' or '\u2013' or '\u2014' => CharacterKind.BreakAfter,
				_                            => CharacterKind.Word,
			};

			double kerning = style.Kerning && previous is not null ? font.GetKerning(previous.Value, code) : 0;
			double advance = (font.GetAdvance(code) * scale) + style.LetterSpacing.Points;

			shaped.Add(new ShapedCharacter(character, kind, code, font, style, advance, kerning));
			previous = code;
		}
	}

	/// <summary>
	/// Finds the character printed in place of one that can't be, or refuses the text.
	/// </summary>
	/// <param name="text">The text.</param>
	/// <param name="index">Where the character starts.</param>
	/// <param name="length">How many <see langword="char"/>s it takes: 2 for a surrogate pair.</param>
	/// <param name="style">The text's style.</param>
	/// <param name="font">Its font.</param>
	/// <returns>The character to print.</returns>
	/// <exception cref="ArgumentException">The style has no replacement, or the font can't show it.</exception>
	private static char Replace(string text, int index, int length, TextStyle style, IDocumentFont font)
	{
		int codePoint = length == 2 ? char.ConvertToUtf32(text[index], text[index + 1]) : text[index];
		string code = "U+" + codePoint.ToString(codePoint > 0xFFFF ? "X5" : "X4", CultureInfo.InvariantCulture);
		string quoted = text.Length > TextShaper.QuotedLength ? string.Concat(text.AsSpan(0, TextShaper.QuotedLength - 1), "\u2026") : text;

		if (style.MissingCharacter is not char replacement)
		{
			throw new ArgumentException
			(
				char.IsControl(text[index])
					? ExceptionMessages.FormatTextControlCharacter(code, index, quoted)
					: ExceptionMessages.FormatTextCharacterUnsupported(code, index, quoted, font.Name),
				nameof(text)
			);
		}

		if (char.IsControl(replacement) || !font.TryEncode(replacement, out _))
		{
			string replacementCode = "U+" + ((int)replacement).ToString("X4", CultureInfo.InvariantCulture);

			throw new ArgumentException(ExceptionMessages.FormatTextMissingCharacterUnsupported(replacementCode, font.Name), nameof(style));
		}

		return replacement;
	}
}
