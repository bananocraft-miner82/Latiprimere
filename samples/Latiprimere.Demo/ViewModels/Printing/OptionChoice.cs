namespace Latiprimere.Demo.ViewModels.Printing;

/// <summary>
/// One choice in a list, such as a colour mode or a paper size, with what it stands for.
/// </summary>
/// <param name="Label">What the list shows.</param>
/// <param name="Value">The value it stands for, or null for the printer's default.</param>
internal sealed record OptionChoice(string Label, object? Value);
