namespace Latiprimere.Documents.Fonts;

/// <summary>
/// A font file's table is damaged or missing, found while reading it (ADR 0089, D12). Internal: the reader turns it
/// into an <see cref="ArgumentException"/> naming the font and the table, so a caller never sees it.
/// </summary>
internal sealed class FontFormatException : Exception
{
	/// <summary>
	/// Initialises a new instance of the <see cref="FontFormatException"/> class.
	/// </summary>
	public FontFormatException()
	{
	}

	/// <summary>
	/// Initialises a new instance of the <see cref="FontFormatException"/> class.
	/// </summary>
	/// <param name="message">The table's tag, as the message.</param>
	public FontFormatException(string message)
		: base(message)
	{
		this.Tag = message;
	}

	/// <summary>
	/// Initialises a new instance of the <see cref="FontFormatException"/> class.
	/// </summary>
	/// <param name="message">The table's tag, as the message.</param>
	/// <param name="innerException">The exception that caused it.</param>
	public FontFormatException(string message, Exception innerException)
		: base(message, innerException)
	{
		this.Tag = message;
	}

	/// <summary>
	/// Initialises a new instance of the <see cref="FontFormatException"/> class.
	/// </summary>
	/// <param name="tag">The table's tag, such as <c>hmtx</c>, or <see langword="null"/> for the file's list of
	/// tables.</param>
	/// <param name="isMissing">Whether the table is missing, rather than damaged.</param>
	private FontFormatException(string? tag, bool isMissing)
		: base(tag)
	{
		this.Tag = tag;
		this.IsMissing = isMissing;
	}

	/// <summary>Gets the table's tag, such as <c>hmtx</c>, or <see langword="null"/> for the file's list of tables.</summary>
	public string? Tag { get; }

	/// <summary>Gets a value indicating whether the table is missing, rather than damaged.</summary>
	public bool IsMissing { get; }

	/// <summary>Gets why a sound font is refused, such as for having no outlines, naming it; or
	/// <see langword="null"/> for a damaged or missing table.</summary>
	public string? Refusal { get; private init; }

	/// <summary>
	/// Makes the exception for a font that's read but can't be used.
	/// </summary>
	/// <param name="refusal">Why, naming the font.</param>
	/// <returns>The exception.</returns>
	public static FontFormatException Refused(string refusal)
	{
		return new FontFormatException(null, isMissing: false) { Refusal = refusal };
	}

	/// <summary>
	/// Makes the exception for a damaged table.
	/// </summary>
	/// <param name="tag">Its tag, or <see langword="null"/> for the file's list of tables.</param>
	/// <returns>The exception.</returns>
	public static FontFormatException Damaged(string? tag)
	{
		return new FontFormatException(tag, isMissing: false);
	}

	/// <summary>
	/// Makes the exception for a missing table.
	/// </summary>
	/// <param name="tag">Its tag.</param>
	/// <returns>The exception.</returns>
	public static FontFormatException Missing(string tag)
	{
		return new FontFormatException(tag, isMissing: true);
	}
}
