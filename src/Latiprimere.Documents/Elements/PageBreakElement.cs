namespace Latiprimere.Documents.Elements;

/// <summary>
/// The end of a page: what follows in the column starts on the next (ADR 0078, D1). Only a column that flows across
/// pages breaks; elsewhere, such as in a row or a header, it does nothing.
/// </summary>
public sealed record PageBreakElement : DocumentElement;
