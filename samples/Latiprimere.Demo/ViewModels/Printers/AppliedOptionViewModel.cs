namespace Latiprimere.Demo.ViewModels.Printers;

/// <summary>
/// One of <see cref="PrintOptions"/>' settings, and whether the printer's print system applies it
/// (<see cref="IPrinter.AppliedOptions"/>). A job that sets one it doesn't apply is refused.
/// </summary>
/// <param name="Name">The setting's name, as its <see cref="PrintOptionKinds"/> flag is.</param>
/// <param name="IsApplied">Whether the print system applies it.</param>
internal sealed record AppliedOptionViewModel(string Name, bool IsApplied);
