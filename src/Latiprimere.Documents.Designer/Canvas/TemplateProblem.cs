using Latiprimere.Documents.Designer.Editing;

namespace Latiprimere.Documents.Designer.Canvas;

/// <summary>
/// A path in the template that doesn't fit the model, where it is (ADR 0081, D9).
/// </summary>
/// <param name="Target">The element or the table's row that uses it.</param>
/// <param name="Run">For a placeholder in a text, which run it is; otherwise <see langword="null"/>.</param>
/// <param name="Path">The path.</param>
/// <param name="Message">What's wrong, as loading the template with the model would say.</param>
internal sealed record TemplateProblem(OutlineTarget Target, int? Run, string? Path, string Message);
