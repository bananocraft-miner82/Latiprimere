using Latiprimere.Documents.Designer.Editing;

namespace Latiprimere.Documents.Designer.ViewModels;

/// <summary>
/// A text being typed in, and what's selected in it, kept to undo what's typed.
/// </summary>
/// <param name="Text">The text.</param>
/// <param name="Anchor">Where the selection starts.</param>
/// <param name="Caret">Where it ends, with the caret, before <paramref name="Anchor"/> when it was selected
/// backwards.</param>
internal sealed record TypedState(TypedText Text, int Anchor, int Caret);
