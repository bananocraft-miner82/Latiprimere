namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// A line showing what a dragged item lines up with (ADR 0081 as amended on 2026-12-26, step 3).
/// </summary>
/// <param name="IsUpright">Whether it goes down the page, for a left, a right or a centre across, rather than across
/// it.</param>
/// <param name="At">Where it is: how far right for an upright one, and how far down for the other.</param>
/// <param name="From">Where it starts, the other way.</param>
/// <param name="To">Where it ends.</param>
internal readonly record struct SnapGuide(bool IsUpright, double At, double From, double To);
