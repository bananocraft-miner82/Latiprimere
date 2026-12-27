namespace Latiprimere.Documents.Designer.ViewModels;

/// <summary>
/// A file the person chose.
/// </summary>
/// <param name="Name">Its name, for messages.</param>
/// <param name="Bytes">Its bytes, or <see langword="null"/> when it holds more than may be read.</param>
internal sealed record PickedFile(string Name, byte[]? Bytes);
