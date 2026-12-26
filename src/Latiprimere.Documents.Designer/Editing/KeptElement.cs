using Latiprimere.Documents.Elements;

namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// An element copied or cut, to paste (ADR 0081, VD-7c and as amended on 2026-12-26).
/// </summary>
/// <param name="Element">The element, with its decorations.</param>
/// <param name="Item">The item it was in a panel with absolute positioning, whose place and size it takes in another;
/// <see langword="null"/> when it wasn't in one.</param>
internal sealed record KeptElement(DocumentElement Element, PanelItem? Item);
