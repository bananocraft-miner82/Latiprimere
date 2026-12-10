namespace Latiprimere.Documents.Elements;

/// <summary>
/// An element that wraps one other, changing how it's placed or drawn: padding, a border, a background, alignment,
/// a size, or a rule for pages (ADR 0078, D1).
/// </summary>
public abstract record DecorationElement : DocumentElement
{
	/// <summary>
	/// Initialises a new instance of the <see cref="DecorationElement"/> class.
	/// </summary>
	private protected DecorationElement()
	{
	}

	/// <summary>
	/// Gets the element wrapped.
	/// </summary>
	public required DocumentElement Content { get; init; }
}
