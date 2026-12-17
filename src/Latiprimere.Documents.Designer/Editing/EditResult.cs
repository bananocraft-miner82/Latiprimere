namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// What an edit made: the new document, and what's chosen in it afterwards (ADR 0081, D5).
/// </summary>
/// <param name="Document">The new document.</param>
/// <param name="Selection">What's chosen: the element edited, inserted or moved, or what's nearest one deleted.</param>
internal sealed record EditResult(DesignDocument Document, OutlineTarget Selection);
