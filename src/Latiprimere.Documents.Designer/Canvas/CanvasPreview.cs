using Latiprimere.Documents.Designer.Editing;

namespace Latiprimere.Documents.Designer.Canvas;

/// <summary>
/// Where a placed item being dragged would be if let go now, snapped, and what it lines up with there, so the pages
/// show it before it's done (ADR 0081 as amended on 2026-12-26, step 3).
/// </summary>
/// <param name="Left">How far right its left edge moves, in points.</param>
/// <param name="Top">How far down its top edge moves.</param>
/// <param name="Right">How far right its right edge moves.</param>
/// <param name="Bottom">How far down its bottom edge moves.</param>
/// <param name="Guides">The lines to show, in points from the top left of its box as it was.</param>
internal sealed record CanvasPreview(double Left, double Top, double Right, double Bottom, IReadOnlyList<SnapGuide> Guides);
