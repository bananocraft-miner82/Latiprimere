using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Models;

namespace Latiprimere.Documents.Designer.ViewModels;

/// <summary>
/// What a <see cref="TypingViewModel"/> types into: a text in the designer's document.
/// </summary>
/// <param name="Text">The text as it starts.</param>
/// <param name="Around">The style around it.</param>
/// <param name="Alignment">How its lines are aligned.</param>
internal sealed record TypingTarget(TypedText Text, TextStyle Around, TextAlignment Alignment)
{
	/// <summary>Gets how the document now is found.</summary>
	public required Func<DesignDocument> Document { get; init; }

	/// <summary>Gets how the text is put in the document; it gives why it was refused, or <see langword="null"/>.</summary>
	public required Func<TypedText, string?> Apply { get; init; }

	/// <summary>Gets how the model's properties that fit in the text are found.</summary>
	public required Func<IReadOnlyList<PathOption>> Paths { get; init; }

	/// <summary>Gets how the status line is changed, which a screen reader reads out.</summary>
	public required Action<string> Say { get; init; }

	/// <summary>Gets how the editor for one of the style's properties is made.</summary>
	public required Func<DesignProperty, Func<Func<DesignDocument, DesignDocument>, string?>, PropertyEditorViewModel> Editor { get; init; }
}
