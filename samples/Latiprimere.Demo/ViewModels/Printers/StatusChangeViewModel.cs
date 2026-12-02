namespace Latiprimere.Demo.ViewModels.Printers;

/// <summary>
/// One status the watch gave, with what changed since the one before.
/// </summary>
/// <param name="Time">When the status was read, in local time, as shown.</param>
/// <param name="Text">What changed.</param>
internal sealed record StatusChangeViewModel(string Time, string Text);
