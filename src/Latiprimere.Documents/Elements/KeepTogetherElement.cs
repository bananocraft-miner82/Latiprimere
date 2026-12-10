namespace Latiprimere.Documents.Elements;

/// <summary>
/// An element moved to the next page whole rather than split across the end of this one, such as a heading with its
/// first paragraph. One taller than a whole page still splits, from the top of a page.
/// </summary>
public sealed record KeepTogetherElement : DecorationElement;
