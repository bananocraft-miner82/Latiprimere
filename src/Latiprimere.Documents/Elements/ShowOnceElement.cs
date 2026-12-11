namespace Latiprimere.Documents.Elements;

/// <summary>
/// An element shown the first time what holds it is drawn, and not when it is repeated: in a header or footer, on the
/// first page only. Elsewhere it is always shown.
/// </summary>
public sealed record ShowOnceElement : DecorationElement;
