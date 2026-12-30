namespace Latiprimere.Dialogs.Avalonia.Choices;

/// <summary>
/// Something that has to be put right before the job can be sent.
/// </summary>
/// <param name="Kind">The setting it is about, or <see cref="PrintOptionKinds.None"/> when it isn't one setting's.</param>
/// <param name="Message">What is wrong, in words for the user.</param>
internal sealed record OptionProblem(PrintOptionKinds Kind, string Message);
