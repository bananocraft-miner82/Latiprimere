using System.Buffers;
using System.Globalization;
using System.Text;
using Latiprimere.Documents.Fonts;
using Latiprimere.Documents.Resources;

namespace Latiprimere.Documents.Text;

/// <summary>
/// Encodes runs of text in their fonts and measures each character, with its kerning (ADR 0078, D3 and D4). Each
/// character is set in the first of its style's fonts that has it: its family's, then its fallbacks' (ADR 0089, D8).
/// Characters none of them can show, and control characters other than line breaks, are refused, naming the
/// character and where it is, or replaced by the style's <see cref="TextStyle.MissingCharacter"/>.
/// </summary>
/// <remarks>
/// A letter written as a base and combining marks is composed first, to Unicode's Normalization Form C, so it prints
/// as the precomposed letter fonts have (D6). Only such letters are composed, so a character Form C would change on
/// its own, such as a CJK compatibility ideograph, prints as written. A mark with no precomposed letter follows its
/// base, unpositioned, as text isn't shaped.
/// </remarks>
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
		string text = TextShaper.Compose(run.Text);
		TextStyle style = run.Style;
		List<IDocumentFont> fonts = DocumentFonts.ResolveAll(style);
		IDocumentFont primary = fonts[0];
		double scale = style.Size / 1000;
		ushort? previous = null;           // The last code shown, for kerning
		IDocumentFont? previousFont = null; // Its font, as only codes in one font kern

		for (int index = 0; index < text.Length; index++)
		{
			char character = text[index];

			if (character is '\n' or '\r' or '\u2028' or '\u2029')
			{
				if (character == '\r' && index + 1 < text.Length && text[index + 1] == '\n')
				{
					index++;
				}

				shaped.Add(new ShapedCharacter(new Rune('\n'), CharacterKind.LineBreak, 0, primary, style, 0, 0));
				previous = null;

				continue;
			}

			if (character == '\u00AD')
			{
				// Shown only where a line breaks, as the hyphen WinAnsiEncoding's 0xAD is; fonts without one break there
				// without a hyphen
				bool hasHyphen = TextShaper.TryEncode(fonts, new Rune('\u00AD'), out IDocumentFont hyphenFont, out ushort hyphen);
				shaped.Add(new ShapedCharacter(new Rune(character), CharacterKind.SoftHyphen, hyphen, hasHyphen ? hyphenFont : primary, style, hasHyphen ? (hyphenFont.GetAdvance(hyphen) * scale) + style.LetterSpacing.Points : 0, 0));

				continue;
			}

			// A whole code point, a surrogate pair being one (ADR 0089, D6); a surrogate without its other half is
			// refused or replaced as the character it is
			bool isWhole = Rune.DecodeFromUtf16(text.AsSpan(index), out Rune shown, out int length) == OperationStatus.Done;
			length = isWhole ? length : 1;

			if (!isWhole || Rune.IsControl(shown) || !TextShaper.TryEncode(fonts, shown, out IDocumentFont font, out ushort code))
			{
				shown = new Rune(TextShaper.Replace(text, index, length, style, fonts));
				TextShaper.TryEncode(fonts, shown, out font, out code);
			}

			index += length - 1;

			CharacterKind kind = shown.Value switch
			{
				' '                          => CharacterKind.Space,
				'-' or '\u2013' or '\u2014' => CharacterKind.BreakAfter,
				_                            => CharacterKind.Word,
			};

			double kerning = style.Kerning && previous is not null && previousFont == font ? font.GetKerning(previous.Value, code) : 0;
			double advance = (font.GetAdvance(code) * scale) + style.LetterSpacing.Points;

			shaped.Add(new ShapedCharacter(shown, kind, code, font, style, advance, kerning));
			previous = code;
			previousFont = font;
		}
	}

	/// <summary>
	/// Finds the character printed in place of one that can't be, or refuses the text.
	/// </summary>
	/// <param name="text">The text.</param>
	/// <param name="index">Where the character starts.</param>
	/// <param name="length">How many <see langword="char"/>s it takes: 2 for a surrogate pair.</param>
	/// <param name="style">The text's style.</param>
	/// <param name="fonts">Its fonts, its family's first.</param>
	/// <returns>The character to print.</returns>
	/// <exception cref="ArgumentException">The style has no replacement, or none of the fonts can show it.</exception>
	private static char Replace(string text, int index, int length, TextStyle style, List<IDocumentFont> fonts)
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
					: fonts is [StandardFontMetrics standard] ? ExceptionMessages.FormatTextCharacterUnsupported(code, index, quoted, standard.Name)
					: ExceptionMessages.FormatTextCharacterNotInFonts(code, index, quoted, TextShaper.Names(fonts)),
				nameof(text)
			);
		}

		// A surrogate can't be shown alone, so it's refused as a replacement as any character the font lacks is
		if (char.IsControl(replacement) || char.IsSurrogate(replacement) || !TextShaper.TryEncode(fonts, new Rune(replacement), out _, out _))
		{
			string replacementCode = "U+" + ((int)replacement).ToString("X4", CultureInfo.InvariantCulture);

			throw new ArgumentException(ExceptionMessages.FormatTextMissingCharacterUnsupported(replacementCode, TextShaper.Names(fonts)), nameof(style));
		}

		return replacement;
	}

	/// <summary>
	/// Finds the first font that has a character.
	/// </summary>
	/// <param name="fonts">The fonts, in the order tried.</param>
	/// <param name="character">The character.</param>
	/// <param name="font">The font that has it, or the first if none has.</param>
	/// <param name="code">Its code there, or 0.</param>
	/// <returns>Whether a font has it.</returns>
	private static bool TryEncode(List<IDocumentFont> fonts, Rune character, out IDocumentFont font, out ushort code)
	{
		foreach (IDocumentFont candidate in fonts)
		{
			if (candidate.TryEncode(character, out code))
			{
				font = candidate;

				return true;
			}
		}

		font = fonts[0];
		code = 0;

		return false;
	}

	/// <summary>
	/// Names fonts for a message.
	/// </summary>
	/// <param name="fonts">The fonts.</param>
	/// <returns>Their names, separated by commas.</returns>
	private static string Names(List<IDocumentFont> fonts)
	{
		return string.Join(", ", fonts.Select(font => font.Name));
	}

	/// <summary>
	/// Composes each letter written as a base and combining marks to Normalization Form C, leaving the rest as it is.
	/// </summary>
	/// <param name="text">The text.</param>
	/// <returns>The text, composed.</returns>
	private static string Compose(string text)
	{
		if (!text.Any(character => TextShaper.IsMark(CharUnicodeInfo.GetUnicodeCategory(character)) || char.IsHighSurrogate(character)))
		{
			return text;
		}

		StringBuilder composed = new StringBuilder(text.Length);
		int index = 0;

		while (index < text.Length)
		{
			int end = index + TextShaper.CharsAt(text, index);
			int baseEnd = end;

			while (end < text.Length && TextShaper.IsMark(CharUnicodeInfo.GetUnicodeCategory(text, end)))
			{
				end += TextShaper.CharsAt(text, end);
			}

			string cluster = text[index..end];

			if (end > baseEnd)
			{
				try
				{
					cluster = cluster.Normalize(NormalizationForm.FormC);
				}
				catch (ArgumentException)
				{
					// A surrogate without its other half can't be normalised; it's refused or replaced later
				}
			}

			composed.Append(cluster);
			index = end;
		}

		return composed.ToString();
	}

	/// <summary>
	/// Gets how many <see langword="char"/>s the character at a place takes: 2 for a surrogate pair, else 1.
	/// </summary>
	/// <param name="text">The text.</param>
	/// <param name="index">The place.</param>
	/// <returns>The count.</returns>
	private static int CharsAt(string text, int index)
	{
		return char.IsSurrogatePair(text, index) ? 2 : 1;
	}

	/// <summary>
	/// Gets whether a category is a combining mark's.
	/// </summary>
	/// <param name="category">The category.</param>
	/// <returns>Whether it is.</returns>
	private static bool IsMark(UnicodeCategory category)
	{
		return category is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.EnclosingMark;
	}
}
