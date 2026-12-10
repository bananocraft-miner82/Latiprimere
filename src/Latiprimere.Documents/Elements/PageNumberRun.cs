namespace Latiprimere.Documents.Elements;

/// <summary>
/// The number of the page the text is on, and how many pages there are, such as "Page 2 of 5" (ADR 0078, D4).
/// </summary>
public sealed record PageNumberRun : TextRun
{
	/// <summary>
	/// Gets the format: <c>{0}</c> for the page's number, from 1, and <c>{1}</c> for how many pages there are, as
	/// <see cref="string.Format(IFormatProvider, string, object[])"/> takes them, in the invariant culture.
	/// </summary>
	public string Format { get; init; } = "{0}";
}
