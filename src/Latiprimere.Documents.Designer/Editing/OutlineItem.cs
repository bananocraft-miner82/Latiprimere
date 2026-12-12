namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// An item in the outline of a document (ADR 0081, D7): what it shows, what it stands for, and the items below it.
/// </summary>
/// <param name="Title">Its title, such as an element's kind or "Header".</param>
/// <param name="Summary">A short summary of what it holds, or an empty string.</param>
/// <param name="Target">What it stands for.</param>
/// <param name="Children">The items below it.</param>
internal sealed record OutlineItem(string Title, string Summary, OutlineTarget Target, IReadOnlyList<OutlineItem> Children);
