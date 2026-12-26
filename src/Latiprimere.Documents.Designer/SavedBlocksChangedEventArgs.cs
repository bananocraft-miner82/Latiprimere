namespace Latiprimere.Documents.Designer;

/// <summary>
/// What the user changed in the designer's saved blocks: one saved, renamed, replaced or deleted. For a new block
/// <see cref="Removed"/> is <see langword="null"/>, and for a deleted one <see cref="Added"/> is; renaming and replacing
/// give both.
/// </summary>
public sealed class SavedBlocksChangedEventArgs : EventArgs
{
	/// <summary>
	/// Initialises a new instance of the <see cref="SavedBlocksChangedEventArgs"/> class.
	/// </summary>
	/// <param name="added">The block to keep, or <see langword="null"/>.</param>
	/// <param name="removed">The block to keep no longer, or <see langword="null"/>.</param>
	public SavedBlocksChangedEventArgs(SavedBlock? added, SavedBlock? removed)
	{
		this.Added = added;
		this.Removed = removed;
	}

	/// <summary>Gets the block to keep, or <see langword="null"/> when one was deleted.</summary>
	public SavedBlock? Added { get; }

	/// <summary>Gets the block to keep no longer, by its name, or <see langword="null"/> when a new one was saved. When
	/// one is replaced, it has the same name as <see cref="Added"/>, perhaps in another case.</summary>
	public SavedBlock? Removed { get; }
}
