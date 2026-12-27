namespace Latiprimere.Documents.Designer.Models;

/// <summary>
/// A format offered for a placeholder's value.
/// </summary>
/// <param name="Format">The format, empty for none, or <see langword="null"/> to type one.</param>
/// <param name="Description">What it gives, such as "1,234.50 (N2)".</param>
internal sealed record FormatChoice(string? Format, string Description);
