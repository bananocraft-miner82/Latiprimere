using Latiprimere.Documents.Designer.Editing;

namespace Latiprimere.Documents.Designer.ViewModels;

/// <summary>
/// A property that's a font family, each named in its own face.
/// </summary>
/// <param name="property">The property, whose choices are the families' names.</param>
/// <param name="change">Makes a change to the document, giving why it was refused.</param>
internal sealed class FontPropertyEditorViewModel(ChoiceDesignProperty property, Func<Func<DesignDocument, DesignDocument>, string?> change)
	: ChoicePropertyEditorViewModel(property, change)
{
	/// <summary>Gets the families.</summary>
	public IReadOnlyList<FontChoice> Fonts { get; } = property.Choices.Select(FontChoice.For).ToList();
}
