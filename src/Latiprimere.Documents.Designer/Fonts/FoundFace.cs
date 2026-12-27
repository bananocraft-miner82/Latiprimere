namespace Latiprimere.Documents.Designer.Fonts;

/// <summary>
/// A face of a font found in a file, by what its tables say of it.
/// </summary>
/// <param name="Path">The file.</param>
/// <param name="Index">Its number in the file: 0, or its place in a collection.</param>
/// <param name="Family">The family it says it's in, which has at most its four styles.</param>
/// <param name="IsBold">Whether it says it's bold.</param>
/// <param name="IsItalic">Whether it says it's italic or oblique.</param>
/// <param name="Weight">Its weight, from 1 to 1000: 400 regular, 700 bold.</param>
/// <param name="Refusal">Why its licence doesn't allow it to be embedded, or <see langword="null"/> if it does.</param>
internal sealed record FoundFace(string Path, int Index, string Family, bool IsBold, bool IsItalic, int Weight, string? Refusal);
