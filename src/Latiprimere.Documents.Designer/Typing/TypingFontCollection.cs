using Avalonia.Media.Fonts;

namespace Latiprimere.Documents.Designer.Typing;

/// <summary>
/// One of a document's embedded fonts, for the text box on the pages.
/// </summary>
/// <param name="key">The name it's found by.</param>
internal sealed class TypingFontCollection(Uri key) : FontCollectionBase
{
	/// <inheritdoc/>
	public override Uri Key { get; } = key;
}
