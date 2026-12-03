namespace Latiprimere.Demo.ViewModels.Diagnostics;

/// <summary>
/// A log category the Logs tab can show, or every category.
/// </summary>
/// <param name="Category">The category, or null for every one.</param>
/// <param name="Text">How the list names it.</param>
internal sealed record CategoryChoice(string? Category, string Text);
