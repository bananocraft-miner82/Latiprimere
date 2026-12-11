namespace Latiprimere.Documents.Templates;

/// <summary>
/// A model's type, as a template reads it, for <typeparamref name="T"/> (ADR 0079, T4).
/// </summary>
/// <typeparam name="T">The model's type.</typeparam>
public sealed class DocumentModelType<T> : DocumentModelType
{
	/// <summary>
	/// Initialises a new instance of the <see cref="DocumentModelType{T}"/> class.
	/// </summary>
	/// <param name="name">The name a template's manifest gives: usually the type's full name.</param>
	/// <param name="properties">Gives the properties, the first time they're needed.</param>
	/// <exception cref="ArgumentException"><paramref name="name"/> is empty.</exception>
	/// <exception cref="ArgumentNullException"><paramref name="name"/> or <paramref name="properties"/> is
	/// <see langword="null"/>.</exception>
	public DocumentModelType(string name, Func<IReadOnlyList<DocumentModelProperty>> properties)
		: base(typeof(T), name, properties)
	{
	}
}
