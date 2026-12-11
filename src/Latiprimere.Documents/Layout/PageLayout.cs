namespace Latiprimere.Documents.Layout;

/// <summary>
/// A page, laid out: what to draw on it, in order, the first underneath.
/// </summary>
/// <param name="Number">Its number, from 1.</param>
/// <param name="Commands">What to draw.</param>
internal sealed record PageLayout(int Number, IReadOnlyList<DrawCommand> Commands);
