namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// A part of a text's string that isn't printed as it's written: a placeholder, a page number or escaped braces.
/// </summary>
/// <param name="Start">Its first character.</param>
/// <param name="Length">How many it's written in.</param>
/// <param name="Part">What it is: a <see cref="Placeholder"/>, a <see cref="Elements.PageNumberRun"/>, or, for braces
/// printed as they are, a string.</param>
internal sealed record TextToken(int Start, int Length, object Part);
