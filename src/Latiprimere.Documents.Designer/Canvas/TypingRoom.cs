namespace Latiprimere.Documents.Designer.Canvas;

/// <summary>
/// The width a text being typed in can have, in points on its page, and which way it grows to it.
/// </summary>
/// <param name="X">The left of the widest it can be.</param>
/// <param name="Width">Its width then.</param>
/// <param name="Grows">Where its box stays as it grows, or <see langword="null"/> for a box as wide as its space
/// already, whatever is in it.</param>
internal sealed record TypingRoom(double X, double Width, TextAlignment? Grows);
