using Latiprimere.Documents.Layout;

namespace Latiprimere.Documents.Rendering;

/// <summary>
/// A document laid out for a printer's dots, everything but its images already on them.
/// </summary>
/// <param name="Document">The document.</param>
/// <param name="Dot">The size of a dot, in points.</param>
/// <param name="Width">Each page's width, in dots, before it is turned.</param>
/// <param name="Heights">Each page's height, in dots, before it is turned: all the same, but on a roll.</param>
/// <param name="Pages">The pages, each a whole number of dots high.</param>
internal sealed record DotLayout(Document Document, double Dot, int Width, IReadOnlyList<int> Heights, IReadOnlyList<PageLayout> Pages);
