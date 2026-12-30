namespace Latiprimere.Dialogs.Avalonia.Printing;

/// <summary>
/// What became of saving a PDF: one of the two is <see langword="null"/>.
/// </summary>
/// <param name="Job">The finished job, with the file, if it was saved.</param>
/// <param name="Problem">What to tell the user, if it wasn't.</param>
/// <param name="IsFileIncomplete">Whether the file may be spoilt, as writing it failed partway.</param>
internal sealed record PdfSaveResult(IPrintJob? Job, DialogMessage? Problem, bool IsFileIncomplete = false);
