namespace Latiprimere.Dialogs.Avalonia.Choices;

/// <summary>
/// What a <see cref="PrintForm"/> makes: the job's options, or what is wrong with them.
/// </summary>
/// <param name="Options">The options, or <see langword="null"/> when something is wrong.</param>
/// <param name="Problems">What is wrong; empty when there are options.</param>
internal sealed record PrintFormResult(PrintOptions? Options, IReadOnlyList<OptionProblem> Problems);
