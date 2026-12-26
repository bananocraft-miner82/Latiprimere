using Latiprimere.Documents.Designer.Editing;

namespace Latiprimere.Documents.Designer.Canvas;

/// <summary>
/// Where elements dragged into a panel with absolute positioning would be if let go now, and what they line up with
/// there (ADR 0081 as amended on 2026-12-26, step 4).
/// </summary>
/// <param name="Elements">The elements, measured in the panel.</param>
/// <param name="Places">Each one's box in the panel, in millimetres, or <see langword="null"/> for one that stays.</param>
/// <param name="Boxes">The boxes to draw, in points from the page's top left.</param>
/// <param name="Guides">The lines to show, in points from the page's top left.</param>
internal sealed record CanvasLanding(Landing Elements, IReadOnlyList<PlacedBox?> Places, IReadOnlyList<(double X, double Y, double Width, double Height)> Boxes, IReadOnlyList<SnapGuide> Guides);
