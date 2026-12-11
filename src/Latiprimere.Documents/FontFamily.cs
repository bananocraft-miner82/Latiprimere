namespace Latiprimere.Documents;

/// <summary>
/// A family of fonts text is set in. For now the standard ones every PDF reader has, which are never embedded
/// (ADR 0078, D3): Helvetica, Times and Courier, each in regular, bold, italic and bold italic, for the Windows-1252
/// characters of Western European languages; and Symbol and ZapfDingbats, for Greek letters, mathematical signs,
/// ornaments and arrows.
/// </summary>
/// <remarks>
/// A family is chosen in a <see cref="TextStyle"/>, with whether the text is bold and italic. Stage 2b adds families
/// loaded from TrueType and OpenType fonts, which are embedded, for other scripts.
/// </remarks>
public sealed class FontFamily : IEquatable<FontFamily>
{
	/// <summary>
	/// Initialises a new instance of the <see cref="FontFamily"/> class.
	/// </summary>
	/// <param name="name">The family's name.</param>
	/// <param name="hasStyles">Whether it has bold and italic faces.</param>
	private FontFamily(string name, bool hasStyles)
	{
		this.Name = name;
		this.HasStyles = hasStyles;
	}

	/// <summary>
	/// Gets Helvetica, a sans serif: clear at small sizes, for labels, slips and most documents. Its bold, italic
	/// faces are Helvetica-Bold and Helvetica-Oblique.
	/// </summary>
	public static FontFamily Helvetica { get; } = new FontFamily("Helvetica", hasStyles: true);

	/// <summary>
	/// Gets Times, a serif, for letters and long text.
	/// </summary>
	public static FontFamily Times { get; } = new FontFamily("Times", hasStyles: true);

	/// <summary>
	/// Gets Courier, whose characters are all the same width, for columns of figures and codes.
	/// </summary>
	public static FontFamily Courier { get; } = new FontFamily("Courier", hasStyles: true);

	/// <summary>
	/// Gets Symbol: Greek letters, arrows and mathematical signs, by their Unicode characters, such as α (U+03B1) and
	/// → (U+2192). It has no bold or italic faces; asking for them makes no difference.
	/// </summary>
	public static FontFamily Symbol { get; } = new FontFamily("Symbol", hasStyles: false);

	/// <summary>
	/// Gets ZapfDingbats: ticks, crosses, stars, numbers in circles and arrows, by their Unicode characters, such as ✓
	/// (U+2713) and ✈ (U+2708). It has no bold or italic faces; asking for them makes no difference.
	/// </summary>
	public static FontFamily ZapfDingbats { get; } = new FontFamily("ZapfDingbats", hasStyles: false);

	/// <summary>
	/// Gets the family's name, such as <c>Helvetica</c>.
	/// </summary>
	public string Name { get; }

	/// <summary>
	/// Gets a value indicating whether the family has bold and italic faces.
	/// </summary>
	public bool HasStyles { get; }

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

	/// <inheritdoc/>
	public bool Equals(FontFamily? other)
	{
		return other is not null && string.Equals(this.Name, other.Name, StringComparison.Ordinal);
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
}
