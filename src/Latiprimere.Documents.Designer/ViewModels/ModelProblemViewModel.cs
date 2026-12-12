using Latiprimere.Documents.Designer.Editing;

namespace Latiprimere.Documents.Designer.ViewModels;

/// <summary>
/// A path the template uses that isn't in the model, as the model panel lists it (ADR 0081, D9): choosing it chooses
/// where it is.
/// </summary>
/// <param name="Text">What's wrong.</param>
/// <param name="Target">The element or the table's row that uses it.</param>
internal sealed record ModelProblemViewModel(string Text, OutlineTarget Target);
