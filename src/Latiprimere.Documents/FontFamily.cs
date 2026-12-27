using Latiprimere.Documents.Fonts;
using Latiprimere.Documents.Resources;

namespace Latiprimere.Documents;

/// <summary>
/// A family of fonts text is set in, in regular, bold, italic and bold italic faces. Either one of the standard ones
/// every PDF reader has, which are never embedded (ADR 0078, D3): Helvetica, Times and Courier, for the Windows-1252
/// characters of Western European languages, and Symbol and ZapfDingbats, for Greek letters, mathematical signs,
/// ornaments and arrows; or one made by <see cref="Create"/> from TrueType or OpenType fonts, which is embedded, for
/// Latin, Greek, Cyrillic, Chinese, Japanese and Korean text (ADR 0089).
/// </summary>
/// <remarks>
/// <para>
/// A family is chosen in a <see cref="TextStyle"/>, with whether the text is bold and italic. A character the family
/// hasn't got is taken from the first of its <see cref="Fallbacks"/> that has it, so a Latin font can fall back to a
/// Chinese one.
/// </para>
/// <para>
/// Families are immutable and safe to share between threads. Two are equal when they have the same name, faces whose
/// files have the same contents, and equal fallbacks in the same order.
/// </para>
/// <para>
/// A family can have at most 32 fallbacks, and fallbacks whose own fallbacks go at most 8 families deep, so a chain
/// of families from a template can't make comparing or saving them recurse without end.
/// </para>
/// </remarks>
public sealed class FontFamily : IEquatable<FontFamily>
{
	/// <summary>
	/// The most fallbacks a family can have.
	/// </summary>
	internal const int MaxFallbacks = 32;

	/// <summary>
	/// How many families deep a family's fallbacks, and theirs in turn, can go: 1 for fallbacks with none of their own.
	/// </summary>
	internal const int MaxFallbackDepth = 8;

	private readonly IDocumentFont[] fonts; // Regular, bold, italic and bold italic, some made from others
	private readonly FontFace?[]? faces;    // The faces it was made from, as given, or null for a standard family
	private readonly int depth;             // How many families deep its fallbacks go: 0 for none, 1 for fallbacks of none

	/// <summary>
	/// Initialises a new instance of the <see cref="FontFamily"/> class.
	/// </summary>
	/// <param name="name">The family's name.</param>
	/// <param name="fonts">Its fonts: regular, bold, italic and bold italic.</param>
	/// <param name="faces">The faces it was made from, as given, or <see langword="null"/> for a standard family.</param>
	/// <param name="fallbacks">Its fallbacks.</param>
	private FontFamily(string name, IDocumentFont[] fonts, FontFace?[]? faces, IReadOnlyList<FontFamily> fallbacks)
	{
		this.Name = name;
		this.fonts = fonts;
		this.faces = faces;
		this.Fallbacks = fallbacks;
		this.depth = fallbacks.Count == 0 ? 0 : 1 + fallbacks.Max(fallback => fallback.depth);
	}

	/// <summary>
	/// Gets Helvetica, a sans serif: clear at small sizes, for labels, slips and most documents. Its bold, italic
	/// faces are Helvetica-Bold and Helvetica-Oblique.
	/// </summary>
	public static FontFamily Helvetica { get; } = FontFamily.Standard("Helvetica", StandardFontData.Helvetica, StandardFontData.HelveticaBold, StandardFontData.HelveticaOblique, StandardFontData.HelveticaBoldOblique);

	/// <summary>
	/// Gets Times, a serif, for letters and long text.
	/// </summary>
	public static FontFamily Times { get; } = FontFamily.Standard("Times", StandardFontData.TimesRoman, StandardFontData.TimesBold, StandardFontData.TimesItalic, StandardFontData.TimesBoldItalic);

	/// <summary>
	/// Gets Courier, whose characters are all the same width, for columns of figures and codes.
	/// </summary>
	public static FontFamily Courier { get; } = FontFamily.Standard("Courier", StandardFontData.Courier, StandardFontData.CourierBold, StandardFontData.CourierOblique, StandardFontData.CourierBoldOblique);

	/// <summary>
	/// Gets Symbol: Greek letters, arrows and mathematical signs, by their Unicode characters, such as α (U+03B1) and
	/// → (U+2192). It has no bold or italic faces; asking for them makes no difference.
	/// </summary>
	public static FontFamily Symbol { get; } = FontFamily.Standard("Symbol", StandardFontData.Symbol);

	/// <summary>
	/// Gets ZapfDingbats: ticks, crosses, stars, numbers in circles and arrows, by their Unicode characters, such as ✓
	/// (U+2713) and ✈ (U+2708). It has no bold or italic faces; asking for them makes no difference.
	/// </summary>
	public static FontFamily ZapfDingbats { get; } = FontFamily.Standard("ZapfDingbats", StandardFontData.ZapfDingbats);

	/// <summary>
	/// Gets the family's name, such as <c>Helvetica</c>.
	/// </summary>
	public string Name { get; }

	/// <summary>
	/// Gets the standard families' names, which an embedded family can't have (API review of embedded fonts,
	/// decision 4).
	/// </summary>
	private static string[] StandardNames { get; } = ["Helvetica", "Times", "Courier", "Symbol", "ZapfDingbats"];

	/// <summary>
	/// Gets a value indicating whether the family has bold and italic faces. Every family has but Symbol and
	/// ZapfDingbats, for which asking for them makes no difference; a family made by <see cref="Create"/> makes those it
	/// wasn't given.
	/// </summary>
	public bool HasStyles
	{
		get
		{
			return this.fonts[0] != this.fonts[1];
		}
	}

	/// <summary>
	/// Gets a value indicating whether the family was made by <see cref="Create"/> from fonts that are embedded, rather
	/// than being one of the standard ones.
	/// </summary>
	public bool IsEmbedded
	{
		get
		{
			return this.faces is not null;
		}
	}

	/// <summary>
	/// Gets an embedded family's regular face, or <see langword="null"/> for a standard family.
	/// </summary>
	public FontFace? Regular
	{
		get
		{
			return this.faces?[0];
		}
	}

	/// <summary>
	/// Gets an embedded family's bold face, or <see langword="null"/> for a standard family or one that makes it from
	/// its regular face.
	/// </summary>
	public FontFace? Bold
	{
		get
		{
			return this.faces?[1];
		}
	}

	/// <summary>
	/// Gets an embedded family's italic face, or <see langword="null"/> for a standard family or one that makes it from
	/// its regular face.
	/// </summary>
	public FontFace? Italic
	{
		get
		{
			return this.faces?[2];
		}
	}

	/// <summary>
	/// Gets an embedded family's bold italic face, or <see langword="null"/> for a standard family or one that makes it
	/// from another.
	/// </summary>
	public FontFace? BoldItalic
	{
		get
		{
			return this.faces?[3];
		}
	}

	/// <summary>
	/// Gets the families a character this one hasn't got is taken from, the first that has it, in the face for the
	/// same bold and italic; empty if none. Their own fallbacks aren't followed.
	/// </summary>
	public IReadOnlyList<FontFamily> Fallbacks { get; }

	/// <summary>
	/// Compares two families for equality.
	/// </summary>
	/// <param name="left">One family.</param>
	/// <param name="right">The other.</param>
	/// <returns>Whether they are the same family.</returns>
	public static bool operator ==(FontFamily? left, FontFamily? right)
	{
		return left is null ? right is null : left.Equals(right);
	}

	/// <summary>
	/// Compares two families for inequality.
	/// </summary>
	/// <param name="left">One family.</param>
	/// <param name="right">The other.</param>
	/// <returns>Whether they differ.</returns>
	public static bool operator !=(FontFamily? left, FontFamily? right)
	{
		return !(left == right);
	}

	/// <summary>
	/// Makes a family from TrueType or OpenType faces, which are embedded in the PDFs it's used in (ADR 0089, D8).
	/// </summary>
	/// <param name="name">The family's name, such as <c>Noto Sans</c>, which identifies it in a template and in
	/// messages.</param>
	/// <param name="regular">Its regular face.</param>
	/// <param name="bold">Its bold face, or <see langword="null"/> to make one from the regular face by stroking each
	/// glyph's outline as well as filling it.</param>
	/// <param name="italic">Its italic face, or <see langword="null"/> to make one by slanting the regular face
	/// 12°.</param>
	/// <param name="boldItalic">Its bold italic face, or <see langword="null"/> to make one: the bold face slanted, or,
	/// without a bold face, the italic face emboldened, or the regular face both.</param>
	/// <returns>The family, with no fallbacks.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="name"/> or <paramref name="regular"/> is
	/// <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException"><paramref name="name"/> is empty or white space, or a standard family's,
	/// in any case, as a template names a family by its name.</exception>
	public static FontFamily Create(string name, FontFace regular, FontFace? bold = null, FontFace? italic = null, FontFace? boldItalic = null)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(name);
		ArgumentNullException.ThrowIfNull(regular);

		if (FontFamily.StandardNames.Contains(name, StringComparer.OrdinalIgnoreCase))
		{
			throw new ArgumentException(ExceptionMessages.FormatFontFamilyNameStandard(name), nameof(name));
		}

		IDocumentFont boldFont = bold is not null ? bold.Font : new MadeFace(regular.Font, isBold: true, isSlanted: false);
		IDocumentFont italicFont = italic is not null ? italic.Font : new MadeFace(regular.Font, isBold: false, isSlanted: true);
		IDocumentFont boldItalicFont = boldItalic is not null ? boldItalic.Font
			: bold is not null ? new MadeFace(bold.Font, isBold: false, isSlanted: true)
			: italic is not null ? new MadeFace(italic.Font, isBold: true, isSlanted: false)
			: new MadeFace(regular.Font, isBold: true, isSlanted: true);

		return new FontFamily(name, [regular.Font, boldFont, italicFont, boldItalicFont], [regular, bold, italic, boldItalic], []);
	}

	/// <summary>
	/// Gets this family with fallbacks, in place of any it has: a character it hasn't got is taken from the first of
	/// them that has it, in the face for the same bold and italic (ADR 0089, D8, and question 3).
	/// </summary>
	/// <param name="fallbacks">The fallbacks, in the order they're tried, standard families among them if wanted.
	/// Their own fallbacks aren't followed.</param>
	/// <returns>The family with its fallbacks; its name and faces are this family's.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="fallbacks"/>, or one of them, is
	/// <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException">There are more than 32 fallbacks, or their own fallbacks, and theirs in
	/// turn, go more than 8 families deep.</exception>
	public FontFamily WithFallbacks(params FontFamily[] fallbacks)
	{
		ArgumentNullException.ThrowIfNull(fallbacks);

		foreach (FontFamily fallback in fallbacks)
		{
			ArgumentNullException.ThrowIfNull(fallback, nameof(fallbacks));

			if (fallback.depth >= FontFamily.MaxFallbackDepth)
			{
				throw new ArgumentException(ExceptionMessages.FormatFontFamilyFallbacksTooDeep(this.Name, FontFamily.MaxFallbackDepth), nameof(fallbacks));
			}
		}

		if (fallbacks.Length > FontFamily.MaxFallbacks)
		{
			throw new ArgumentException(ExceptionMessages.FormatFontFamilyTooManyFallbacks(this.Name, FontFamily.MaxFallbacks), nameof(fallbacks));
		}

		return new FontFamily(this.Name, this.fonts, this.faces, [.. fallbacks]);
	}

	/// <inheritdoc/>
	public bool Equals(FontFamily? other)
	{
		if (ReferenceEquals(this, other))
		{
			return true;
		}

		if (other is null || !string.Equals(this.Name, other.Name, StringComparison.Ordinal) || this.IsEmbedded != other.IsEmbedded)
		{
			return false;
		}

		if (this.faces is not null)
		{
			for (int face = 0; face < this.faces.Length; face++)
			{
				if (this.faces[face] != other.faces![face])
				{
					return false;
				}
			}
		}

		return this.Fallbacks.SequenceEqual(other.Fallbacks);
	}

	/// <inheritdoc/>
	public override bool Equals(object? obj)
	{
		return this.Equals(obj as FontFamily);
	}

	/// <inheritdoc/>
	public override int GetHashCode()
	{
		return StringComparer.Ordinal.GetHashCode(this.Name);
	}

	/// <summary>
	/// Gets the family's name.
	/// </summary>
	/// <returns>Its name.</returns>
	public override string ToString()
	{
		return this.Name;
	}

	/// <summary>
	/// Gets the font for bold and italic text.
	/// </summary>
	/// <param name="isBold">Whether the text is bold.</param>
	/// <param name="isItalic">Whether it's italic.</param>
	/// <returns>The font.</returns>
	internal IDocumentFont GetFont(bool isBold, bool isItalic)
	{
		return this.fonts[(isBold ? 1 : 0) + (isItalic ? 2 : 0)];
	}

	/// <summary>
	/// Makes a standard family.
	/// </summary>
	/// <param name="name">Its name.</param>
	/// <param name="faces">Its regular, bold, italic and bold italic faces, or one face for a family without
	/// styles.</param>
	/// <returns>The family.</returns>
	private static FontFamily Standard(string name, params StandardFontMetrics[] faces)
	{
		IDocumentFont[] fonts = faces.Length == 1 ? [faces[0], faces[0], faces[0], faces[0]] : [.. faces];

		return new FontFamily(name, fonts, null, []);
	}
}
