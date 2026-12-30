namespace Latiprimere.Scanning.Dialogs.Avalonia.Scans;

/// <summary>
/// How the backs come out of a scanner in a second pass, which depends on its feeder and on how the user puts the stack
/// back (ADR 0102, D3).
/// </summary>
/// <param name="IsFirstSheetFirst">Whether the first sheet's back comes first. A stack put back as a whole starts with its
/// last sheet.</param>
/// <param name="IsUpsideDown">Whether they are upside down.</param>
internal sealed record BacksPlacement(bool IsFirstSheetFirst = false, bool IsUpsideDown = false);
