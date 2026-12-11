using Latiprimere.Documents.Resources;

namespace Latiprimere.Documents;

/// <summary>
/// How text looks: its font, size, colour, lines and spacing (ADR 0078, D4). Immutable: each <c>With…</c> method, and
/// a <see langword="with"/> expression, gives a new style.
/// </summary>
/// <example>
/// <code>
/// TextStyle heading = TextStyle.Default.WithSize(18).Bold();
/// TextStyle note = TextStyle.Default.WithFamily(FontFamily.Times).Italic().WithColor(Color.FromHex("#555555"));
/// </code>
/// </example>
public sealed record TextStyle
{
	/// <summary>The largest font size, in points: a little over 35 cm.</summary>
	public const double MaxSize = 1000;

	/// <summary>The largest line height, as a multiple of the font size.</summary>
	public const double MaxLineHeight = 10;

	private FontFamily family = FontFamily.Helvetica; // Backs Family
	private double size = 10;                          // Backs Size
	private double lineHeight = 1.2;                   // Backs LineHeight

	/// <summary>
	/// Gets the default style: Helvetica at 10 points, black, with lines 1.2 times the size apart, and kerning.
	/// </summary>
	public static TextStyle Default { get; } = new TextStyle();

	/// <summary>
	/// Gets the family of fonts. Helvetica by default.
	/// </summary>
	/// <exception cref="ArgumentNullException">The value is <see langword="null"/>.</exception>
	public FontFamily Family
	{
		get
		{
			return this.family;
		}

		init
		{
			ArgumentNullException.ThrowIfNull(value);
			this.family = value;
		}
	}

	/// <summary>
	/// Gets the font's size, in points: the height from the lowest descender to the highest ascender, roughly. 10 by
	/// default.
	/// </summary>
	/// <exception cref="ArgumentOutOfRangeException">The value isn't more than 0 and at most
	/// <see cref="MaxSize"/>.</exception>
	public double Size
	{
		get
		{
			return this.size;
		}

		init
		{
			if (!double.IsFinite(value) || value <= 0 || value > TextStyle.MaxSize)
			{
				throw new ArgumentOutOfRangeException(nameof(value), value, ExceptionMessages.FormatTextStyleSizeInvalid(value, TextStyle.MaxSize));
			}

			this.size = value;
		}
	}

	/// <summary>
	/// Gets a value indicating whether the text is bold. Symbol and ZapfDingbats have no bold face, and ignore it.
	/// </summary>
	public bool IsBold { get; init; }

	/// <summary>
	/// Gets a value indicating whether the text is italic. Symbol and ZapfDingbats have no italic face, and ignore it.
	/// </summary>
	public bool IsItalic { get; init; }

	/// <summary>
	/// Gets the text's colour. Black by default.
	/// </summary>
	public Color Color { get; init; } = Color.Black;

	/// <summary>
	/// Gets a value indicating whether the text is underlined, at the position and thickness its font gives.
	/// </summary>
	public bool IsUnderlined { get; init; }

	/// <summary>
	/// Gets a value indicating whether the text is struck through.
	/// </summary>
	public bool IsStrikethrough { get; init; }

	/// <summary>
	/// Gets how far apart lines are, as a multiple of the font size. 1.2 by default.
	/// </summary>
	/// <exception cref="ArgumentOutOfRangeException">The value isn't more than 0 and at most
	/// <see cref="MaxLineHeight"/>.</exception>
	public double LineHeight
	{
		get
		{
			return this.lineHeight;
		}

		init
		{
			if (!double.IsFinite(value) || value <= 0 || value > TextStyle.MaxLineHeight)
			{
				throw new ArgumentOutOfRangeException(nameof(value), value, ExceptionMessages.FormatTextStyleLineHeightInvalid(value, TextStyle.MaxLineHeight));
			}

			this.lineHeight = value;
		}
	}

	/// <summary>
	/// Gets the space added after each character. Zero by default; negative brings characters closer.
	/// </summary>
	public Length LetterSpacing { get; init; }

	/// <summary>
	/// Gets a value indicating whether pairs of characters such as "AV" are brought closer, as the font's kerning
	/// gives. On by default.
	/// </summary>
	public bool Kerning { get; init; } = true;

	/// <summary>
	/// Gets the character printed in place of one the font can't show, such as <c>'?'</c>; or
	/// <see langword="null"/>, the default, to refuse such text with an <see cref="ArgumentException"/> naming the
	/// character, so nothing is printed wrongly without saying so.
	/// </summary>
	public char? MissingCharacter { get; init; }

	/// <summary>
	/// Gives the style in another family of fonts.
	/// </summary>
	/// <param name="family">The family.</param>
	/// <returns>The new style.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="family"/> is <see langword="null"/>.</exception>
	public TextStyle WithFamily(FontFamily family)
	{
		return this with { Family = family };
	}

	/// <summary>
	/// Gives the style at another size.
	/// </summary>
	/// <param name="size">The size, in points.</param>
	/// <returns>The new style.</returns>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="size"/> isn't more than 0 and at most
	/// <see cref="MaxSize"/>.</exception>
	public TextStyle WithSize(double size)
	{
		return this with { Size = size };
	}

	/// <summary>
	/// Gives the style in bold.
	/// </summary>
	/// <returns>The new style.</returns>
	public TextStyle Bold()
	{
		return this with { IsBold = true };
	}

	/// <summary>
	/// Gives the style in italic.
	/// </summary>
	/// <returns>The new style.</returns>
	public TextStyle Italic()
	{
		return this with { IsItalic = true };
	}

	/// <summary>
	/// Gives the style neither bold nor italic.
	/// </summary>
	/// <returns>The new style.</returns>
	public TextStyle Regular()
	{
		return this with { IsBold = false, IsItalic = false };
	}

	/// <summary>
	/// Gives the style underlined.
	/// </summary>
	/// <returns>The new style.</returns>
	public TextStyle Underline()
	{
		return this with { IsUnderlined = true };
	}

	/// <summary>
	/// Gives the style struck through.
	/// </summary>
	/// <returns>The new style.</returns>
	public TextStyle Strikethrough()
	{
		return this with { IsStrikethrough = true };
	}

	/// <summary>
	/// Gives the style in another colour.
	/// </summary>
	/// <param name="color">The colour.</param>
	/// <returns>The new style.</returns>
	public TextStyle WithColor(Color color)
	{
		return this with { Color = color };
	}

	/// <summary>
	/// Gives the style with lines another distance apart.
	/// </summary>
	/// <param name="lineHeight">The distance, as a multiple of the font size.</param>
	/// <returns>The new style.</returns>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="lineHeight"/> isn't more than 0 and at most
	/// <see cref="MaxLineHeight"/>.</exception>
	public TextStyle WithLineHeight(double lineHeight)
	{
		return this with { LineHeight = lineHeight };
	}

	/// <summary>
	/// Gives the style with space added after each character.
	/// </summary>
	/// <param name="letterSpacing">The space.</param>
	/// <returns>The new style.</returns>
	public TextStyle WithLetterSpacing(Length letterSpacing)
	{
		return this with { LetterSpacing = letterSpacing };
	}

	/// <summary>
	/// Gives the style with kerning on or off.
	/// </summary>
	/// <param name="kerning">Whether to kern.</param>
	/// <returns>The new style.</returns>
	public TextStyle WithKerning(bool kerning)
	{
		return this with { Kerning = kerning };
	}

	/// <summary>
	/// Gives the style with a character printed in place of those the font can't show, or none.
	/// </summary>
	/// <param name="missingCharacter">The character, or <see langword="null"/> to refuse such text.</param>
	/// <returns>The new style.</returns>
	public TextStyle WithMissingCharacter(char? missingCharacter)
	{
		return this with { MissingCharacter = missingCharacter };
	}
}
