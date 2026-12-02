namespace Latiprimere.Demo.Presentation;

/// <summary>
/// Something that went wrong, as the demo shows it.
/// </summary>
/// <param name="Title">What went wrong, in a few words.</param>
/// <param name="Message">The details, from the exception.</param>
/// <param name="Fix">What the user can do about it, offered beside it, or null.</param>
internal sealed record ErrorInfo(string Title, string Message, ErrorFix? Fix = null);
