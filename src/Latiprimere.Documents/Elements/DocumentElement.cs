namespace Latiprimere.Documents.Elements;

/// <summary>
/// A part of a document: a container, such as a column or a row; content, such as text; or a decoration, such as
/// padding, which wraps one element (ADR 0078, D1).
/// </summary>
/// <remarks>
/// <para>
/// Elements are immutable values, not callbacks, so a document can be laid out more than once, from several threads,
/// and saved as a template (ADR 0078, D15). The builders <see cref="Document.Create"/> hands out make them; they can
/// also be made directly, with object initialisers.
/// </para>
/// <para>
/// Only Latiprimere's own element types exist: the class can't be derived from outside this package. Two elements are
/// equal when their values are; the lists they hold are compared as references.
/// </para>
/// </remarks>
public abstract record DocumentElement
{
	/// <summary>
	/// Initialises a new instance of the <see cref="DocumentElement"/> class.
	/// </summary>
	private protected DocumentElement()
	{
	}

	/// <summary>
	/// Gets the path of a collection in a template's model to repeat the element for, once for each item, or
	/// <see langword="null"/> to show it once (ADR 0079, T3). Paths inside it, and in its <see cref="When"/> and <see cref="Unless"/>, start from the item.
	/// </summary>
	/// <remarks>
	/// Only a template fills this; a <see cref="Document"/> made with it set is refused.
	/// </remarks>
	public string? Repeat { get; init; }

	/// <summary>
	/// Gets the path of a value in a template's model that shows the element only when it is <see langword="true"/>, not
	/// <see langword="null"/>, or not an empty string or collection; or <see langword="null"/> to show it always. A
	/// repeated element checks it for each item.
	/// </summary>
	public string? When { get; init; }

	/// <summary>
	/// Gets the path of a value in a template's model that hides the element when it is <see langword="true"/>, not
	/// <see langword="null"/>, or not an empty string or collection; or <see langword="null"/> to show it always.
	/// </summary>
	public string? Unless { get; init; }
}
