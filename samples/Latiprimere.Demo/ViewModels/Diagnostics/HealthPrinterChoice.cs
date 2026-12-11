namespace Latiprimere.Demo.ViewModels.Diagnostics;

/// <summary>
/// A printer the Health tab can check.
/// </summary>
/// <param name="Id">The printer's ID.</param>
/// <param name="Text">The printer's name, with its print system.</param>
internal sealed record HealthPrinterChoice(string Id, string Text);
