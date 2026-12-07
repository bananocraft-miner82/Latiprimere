namespace Latiprimere.Documents.Commands;

/// <summary>
/// A column of an <see cref="EscPosReceipt"/>'s line, for <see cref="EscPosReceipt.Columns(IReadOnlyList{EscPosColumn}, ReadOnlySpan{string})"/>:
/// its width in characters, and where its text goes in it.
/// </summary>
/// <param name="Width">The width in characters, at least 1. Text longer than it is cut short.</param>
/// <param name="Alignment">Where the text goes in the column.</param>
public sealed record EscPosColumn(int Width, EscPosAlignment Alignment = EscPosAlignment.Left);
