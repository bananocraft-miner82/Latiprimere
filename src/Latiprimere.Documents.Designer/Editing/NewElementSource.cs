using Latiprimere.Documents.Elements;

namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// What a new element is made from: a kind of element or ready-made block, or a block the user saved.
/// </summary>
internal readonly record struct NewElementSource
{
	/// <summary>
	/// Initialises a new instance of the <see cref="NewElementSource"/> struct, of a kind of element.
	/// </summary>
	/// <param name="kind">The kind.</param>
	public NewElementSource(NewElementKind kind)
	{
		this.Kind = kind;
	}

	/// <summary>
	/// Initialises a new instance of the <see cref="NewElementSource"/> struct, of a saved block.
	/// </summary>
	/// <param name="saved">The block.</param>
	public NewElementSource(SavedBlock saved)
	{
		ArgumentNullException.ThrowIfNull(saved);

		this.Saved = saved;
	}

	/// <summary>Gets the kind of element, or <see langword="null"/> for a saved block.</summary>
	public NewElementKind? Kind { get; }

	/// <summary>Gets the saved block, or <see langword="null"/> for a kind of element.</summary>
	public SavedBlock? Saved { get; }

	/// <summary>
	/// Makes a source of a kind of element.
	/// </summary>
	/// <param name="kind">The kind.</param>
	public static implicit operator NewElementSource(NewElementKind kind)
	{
		return new NewElementSource(kind);
	}

	/// <summary>
	/// Makes the new element.
	/// </summary>
	/// <param name="document">The document it's for.</param>
	/// <returns>The element, a new one each time.</returns>
	public DocumentElement Make(DesignDocument document)
	{
		return this.Saved is SavedBlock saved ? BlockSaving.Element(saved, document) : NewElements.Make(this.Kind!.Value, document);
	}
}
