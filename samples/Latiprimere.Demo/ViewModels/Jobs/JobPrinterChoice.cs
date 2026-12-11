namespace Latiprimere.Demo.ViewModels.Jobs;

/// <summary>
/// A printer to find a job on, as "Find a job" offers it.
/// </summary>
/// <param name="Id">The printer's ID.</param>
/// <param name="Text">The printer's name, with its print system.</param>
internal sealed record JobPrinterChoice(string Id, string Text);
