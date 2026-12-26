using System.Text;
using Latiprimere.Documents.Fonts;

namespace Latiprimere.Documents.Text;

/// <summary>
/// Breaks text into lines for a width (ADR 0078, D4): at spaces, after hyphens and dashes, at soft hyphens, which then
/// show as hyphens, at line breaks, and between ideographs and kana as <see cref="LineBreaking"/> allows (ADR 0089,
/// D7); a word wider than the line breaks between characters. Spaces at the end of a line hang past it, unmeasured.
/// No hyphenation dictionaries.
/// </summary>
internal static class TextLayout
{
	/// <summary>How far a line may overrun its width, in points, for rounding in the sums of widths.</summary>
	private const double Tolerance = 1e-9;

	/// <summary>
	/// Lays text out.
	/// </summary>
	/// <param name="runs">The text, in runs of one style each.</param>
	/// <param name="maxWidth">The width lines may take, in points; <see cref="double.PositiveInfinity"/> to break
	/// only at line breaks.</param>
	/// <returns>The lines.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="runs"/>, or a run, is <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException">A character can't be printed (see <see cref="TextShaper.Shape"/>).</exception>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="maxWidth"/> is negative or not a number.</exception>
	internal static TextBlock Layout(IReadOnlyList<StyledText> runs, double maxWidth)
	{
		if (double.IsNaN(maxWidth) || maxWidth < 0)
		{
			throw new ArgumentOutOfRangeException(nameof(maxWidth), maxWidth, null);
		}

		List<ShapedCharacter> characters = TextShaper.Shape(runs);
		List<TextLine> lines = new List<TextLine>();
		int start = 0;

		while (true)
		{
			(int end, int next, bool endsParagraph) = TextLayout.FindLineEnd(characters, start, maxWidth);
			lines.Add(TextLayout.BuildLine(characters, start, end, endsParagraph, runs));

			// The text's end; a line break just before it leaves a blank line, laid out by the next round
			if (end == characters.Count && next == characters.Count)
			{
				return new TextBlock(lines);
			}

			start = next;

			// A line that wrapped doesn't start with the spaces at the break
			if (!endsParagraph)
			{
				while (start < characters.Count && characters[start].Kind == CharacterKind.Space)
				{
					start++;
				}
			}
		}
	}

	/// <summary>
	/// Ends a line with an ellipsis, in its last fragment's style and font, dropping characters from its end until both
	/// fit the width, and any spaces left before the ellipsis. A font without an ellipsis shows three full stops.
	/// </summary>
	/// <param name="line">The line.</param>
	/// <param name="maxWidth">The width, in points.</param>
	/// <returns>The line, ending its paragraph, so justified text leaves it unstretched.</returns>
	internal static TextLine Ellipsize(TextLine line, double maxWidth)
	{
		if (line.Fragments.Count == 0)
		{
			return line with { EndsParagraph = true };
		}

		TextFragment last = line.Fragments[^1];
		Rune ellipsisCharacter = new Rune('\u2026');
		Rune dotCharacter = new Rune('.');
		(ushort Code, Rune Character)[] ellipsis = last.Font.TryEncode(ellipsisCharacter, out ushort code) ? [(code, ellipsisCharacter)]
			: last.Font.TryEncode(dotCharacter, out ushort dot) ? [(dot, dotCharacter), (dot, dotCharacter), (dot, dotCharacter)]
			: [];
		double ellipsisWidth = ellipsis.Sum(value => TextLayout.Advance(last, value.Code));
		List<EllipsisPart> parts = line.Fragments
			.Select(fragment => new EllipsisPart(fragment, fragment.Codes.ToList(), fragment.Characters.ToList(), fragment.KerningUnits.ToList()))
			.ToList();

		// Drop characters from the end until the ellipsis fits after them, then spaces it would follow
		while (parts.Count > 0 && parts.Sum(part => TextLayout.Measure(part.Fragment, part.Codes, part.Kerning)) + ellipsisWidth > maxWidth + TextLayout.Tolerance)
		{
			TextLayout.DropLast(parts);
		}

		while (parts.Count > 0 && parts[^1].Characters[^1].Value == ' ')
		{
			TextLayout.DropLast(parts);
		}

		// The ellipsis's codes are the last fragment's font's, so it joins only a part in that font and style: with
		// fallbacks, the parts left may all be in another font
		if (parts.Count == 0 || !Equals(parts[^1].Fragment.Style, last.Style) || !ReferenceEquals(parts[^1].Fragment.Font, last.Font))
		{
			parts.Add(new EllipsisPart(last, [], [], []));
		}

		parts[^1].Codes.AddRange(ellipsis.Select(value => value.Code));
		parts[^1].Characters.AddRange(ellipsis.Select(value => value.Character));
		parts[^1].Kerning.AddRange(ellipsis.Select(_ => 0.0));

		List<TextFragment> fragments = parts
			.Where(part => part.Codes.Count > 0)
			.Select(part => part.Fragment with
			{
				Codes = part.Codes,
				Characters = part.Characters,
				KerningUnits = part.Kerning,
				Width = TextLayout.Measure(part.Fragment, part.Codes, part.Kerning),
				SpaceCount = part.Characters.Count(value => value.Value == ' ')
			})
			.ToList();

		return line with { Fragments = fragments, Width = fragments.Sum(fragment => fragment.Width), EndsParagraph = true };
	}

	/// <summary>
	/// Drops the last code of a line's parts, and the part with it once it is empty.
	/// </summary>
	/// <param name="parts">The parts.</param>
	private static void DropLast(List<EllipsisPart> parts)
	{
		EllipsisPart last = parts[^1];
		last.Codes.RemoveAt(last.Codes.Count - 1);
		last.Characters.RemoveAt(last.Characters.Count - 1);
		last.Kerning.RemoveAt(last.Kerning.Count - 1);

		if (last.Codes.Count == 0)
		{
			parts.RemoveAt(parts.Count - 1);
		}
	}

	/// <summary>
	/// Measures codes in a fragment's font and style, with the kerning between them.
	/// </summary>
	/// <param name="fragment">The fragment whose font and style they're in.</param>
	/// <param name="codes">The codes.</param>
	/// <param name="kerning">The kerning before each, in thousandths of the size.</param>
	/// <returns>Their width, in points.</returns>
	private static double Measure(TextFragment fragment, List<ushort> codes, List<double> kerning)
	{
		double width = 0;

		for (int index = 0; index < codes.Count; index++)
		{
			width += TextLayout.Advance(fragment, codes[index]) + (index > 0 ? kerning[index] * fragment.Style.Size / 1000 : 0);
		}

		return width;
	}

	/// <summary>
	/// Gets how far a code moves the pen in a fragment's font and style, its letter spacing included.
	/// </summary>
	/// <param name="fragment">The fragment.</param>
	/// <param name="code">The code.</param>
	/// <returns>The advance, in points.</returns>
	private static double Advance(TextFragment fragment, ushort code)
	{
		return (fragment.Font.GetAdvance(code) * fragment.Style.Size / 1000) + fragment.Style.LetterSpacing.Points;
	}

	/// <summary>
	/// Finds where a line ends.
	/// </summary>
	/// <param name="characters">The characters.</param>
	/// <param name="start">The line's first.</param>
	/// <param name="maxWidth">The width it may take.</param>
	/// <returns>The index after its last character, where the next line starts, and whether a line break or the end
	/// of the text ends it.</returns>
	private static (int End, int Next, bool EndsParagraph) FindLineEnd(List<ShapedCharacter> characters, int start, double maxWidth)
	{
		double width = 0;
		int breakAt = -1; // After the last place the line may break, or -1

		for (int index = start; index < characters.Count; index++)
		{
			ShapedCharacter character = characters[index];

			switch (character.Kind)
			{
				case CharacterKind.LineBreak:
					return (index, index + 1, true);

				case CharacterKind.Space:
					width += (index > start ? character.Kerning : 0) + character.Advance;
					breakAt = index + 1;
					continue;

				case CharacterKind.SoftHyphen:
					// A break here shows the hyphen, so only where it fits
					if (width + character.Advance <= maxWidth + TextLayout.Tolerance)
					{
						breakAt = index + 1;
					}

					continue;
			}

			double advance = (index > start ? character.Kerning : 0) + character.Advance;

			// Between ideographs and kana, a line may break with no space
			if (index > start && characters[index - 1].Kind is CharacterKind.Word or CharacterKind.BreakAfter && LineBreaking.CanBreakBetween(characters[index - 1].Character, character.Character))
			{
				breakAt = index;
			}

			if (width + advance > maxWidth + TextLayout.Tolerance && index > start)
			{
				return breakAt > start ? (breakAt, breakAt, false) : (index, index, false);
			}

			width += advance;

			if (character.Kind == CharacterKind.BreakAfter)
			{
				breakAt = index + 1;
			}
		}

		return (characters.Count, characters.Count, true);
	}

	/// <summary>
	/// Builds a line from its characters.
	/// </summary>
	/// <param name="characters">The characters.</param>
	/// <param name="start">The line's first.</param>
	/// <param name="end">The index after its last.</param>
	/// <param name="endsParagraph">Whether a line break or the end of the text ends it.</param>
	/// <param name="runs">The text's runs, whose last style sizes a blank line at the very end.</param>
	/// <returns>The line.</returns>
	private static TextLine BuildLine(List<ShapedCharacter> characters, int start, int end, bool endsParagraph, IReadOnlyList<StyledText> runs)
	{
		// A soft hyphen shows only at the end of a line that broke there; spaces at the end hang, unmeasured
		List<ShapedCharacter> shown = new List<ShapedCharacter>(end - start);

		for (int index = start; index < end; index++)
		{
			ShapedCharacter character = characters[index];

			if (character.Kind != CharacterKind.SoftHyphen || (index == end - 1 && !endsParagraph && character.Advance > 0))
			{
				shown.Add(character);
			}
		}

		while (shown.Count > 0 && shown[^1].Kind == CharacterKind.Space)
		{
			shown.RemoveAt(shown.Count - 1);
		}

		List<TextFragment> fragments = new List<TextFragment>();
		int first = 0;

		while (first < shown.Count)
		{
			int last = first;

			// Runs in equal styles are one fragment, whether they share a style or each has its own, so a document
			// loaded from a template lays out as the one saved; a character from a fallback's font starts another
			while (last + 1 < shown.Count && Equals(shown[last + 1].Style, shown[first].Style) && shown[last + 1].Font == shown[first].Font)
			{
				last++;
			}

			fragments.Add(TextLayout.BuildFragment(shown, first, last));
			first = last + 1;
		}

		if (fragments.Count == 0)
		{
			// A blank line takes the size of the line break that ends it, or, at the very end, of the one before it, or
			// of the last run
			TextStyle style = end < characters.Count ? characters[end].Style
				: start > 0 ? characters[start - 1].Style
				: runs.Count > 0 ? runs[^1].Style
				: TextStyle.Default;
			IDocumentFont font = DocumentFonts.Resolve(style);

			return new TextLine(fragments, 0, font.Ascender * style.Size / 1000, font.Descender * style.Size / 1000, style.Size * style.LineHeight, endsParagraph);
		}

		double ascent = fragments.Max(fragment => fragment.Font.Ascender * fragment.Style.Size / 1000);
		double descent = fragments.Min(fragment => fragment.Font.Descender * fragment.Style.Size / 1000);
		double height = fragments.Max(fragment => fragment.Style.Size * fragment.Style.LineHeight);

		return new TextLine(fragments, fragments.Sum(fragment => fragment.Width), ascent, descent, height, endsParagraph);
	}

	/// <summary>
	/// Builds a fragment from characters of one style.
	/// </summary>
	/// <param name="shown">The line's characters.</param>
	/// <param name="first">The fragment's first.</param>
	/// <param name="last">Its last.</param>
	/// <returns>The fragment.</returns>
	private static TextFragment BuildFragment(List<ShapedCharacter> shown, int first, int last)
	{
		ushort[] codes = new ushort[last - first + 1];
		Rune[] characters = new Rune[codes.Length];
		double[] kerning = new double[codes.Length];
		double width = 0;
		int spaces = 0;

		for (int index = first; index <= last; index++)
		{
			ShapedCharacter character = shown[index];
			codes[index - first] = character.Code;
			characters[index - first] = character.Character;
			kerning[index - first] = index > first ? character.KerningUnits : 0;
			width += (index > first ? character.Kerning : 0) + character.Advance;
			spaces += character.Character.Value == ' ' ? 1 : 0;
		}

		return new TextFragment(shown[first].Style, shown[first].Font, codes, characters, kerning, width, spaces);
	}

	/// <summary>
	/// A fragment of a line being ended with an ellipsis, with its codes, characters and kerning as lists to drop from.
	/// </summary>
	/// <param name="Fragment">The fragment.</param>
	/// <param name="Codes">Its codes.</param>
	/// <param name="Characters">Their characters.</param>
	/// <param name="Kerning">The kerning before each, in thousandths of the size.</param>
	private sealed record EllipsisPart(TextFragment Fragment, List<ushort> Codes, List<Rune> Characters, List<double> Kerning);
}
