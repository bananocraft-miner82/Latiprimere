namespace Latiprimere.Documents.Templates;

/// <summary>
/// One thing wrong with a template: where it is, the path concerned, and what's wrong (ADR 0079, T4).
/// </summary>
/// <param name="Location">Where it is: a file in the template, such as <c>document.json</c>, and the place in it, such
/// as <c>content.children[2].runs[0]</c>, as the JSON nests it.</param>
/// <param name="Path">The placeholder's, repetition's or condition's path, or <see langword="null"/> for none.</param>
/// <param name="Message">What's wrong.</param>
public sealed record DocumentTemplateProblem(string Location, string? Path, string Message)
{
	/// <summary>
	/// Gives the problem as one line: where, then what.
	/// </summary>
	/// <returns>The line.</returns>
	public override string ToString()
	{
		return $"{this.Location}: {this.Message}";
	}
}
