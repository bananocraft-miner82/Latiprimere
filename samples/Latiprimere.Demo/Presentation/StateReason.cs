namespace Latiprimere.Demo.Presentation;

/// <summary>
/// One of a printer's state reasons, as the demo shows it.
/// </summary>
/// <param name="Keyword">The IPP keyword, such as <c>media-empty-error</c>.</param>
/// <param name="Severity">How serious it is, from the keyword's suffix.</param>
/// <param name="Text">What it means in plain words, or the keyword when the demo doesn't know it.</param>
internal sealed record StateReason(string Keyword, ReasonSeverity Severity, string Text);
