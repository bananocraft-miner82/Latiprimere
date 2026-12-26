using Latiprimere.Documents.Elements;

namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// The place and size an element gets in a panel with absolute positioning (ADR 0081 as amended on 2026-12-26, step 4).
/// </summary>
/// <param name="X">Its distance from the panel's left.</param>
/// <param name="Y">Its distance from the top.</param>
/// <param name="Width">Its width, or <see langword="null"/> for that of the size it comes in.</param>
/// <param name="Height">Its height, or <see langword="null"/> for that of the size it comes in, if any.</param>
/// <param name="WasPlaced">Whether it had a place and size in such a panel already, so it keeps exactly those sizes, and
/// its alignment inside them.</param>
internal sealed record Arrival(Length X, Length Y, ItemWidth? Width, Length? Height, bool WasPlaced);
