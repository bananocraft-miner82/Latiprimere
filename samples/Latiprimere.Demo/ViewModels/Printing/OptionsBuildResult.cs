namespace Latiprimere.Demo.ViewModels.Printing;

/// <summary>
/// The options built from the form, or what is wrong with it.
/// </summary>
/// <param name="Options">The options, or null when the form has a mistake.</param>
/// <param name="Error">What is wrong, or null.</param>
internal sealed record OptionsBuildResult(PrintOptions? Options, string? Error);
