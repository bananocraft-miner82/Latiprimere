namespace Latiprimere.Dialogs.Avalonia.Printing;

/// <summary>
/// The file the user chose to save a PDF in.
/// </summary>
internal interface IPdfFile
{
	/// <summary>Gets its name, without its folder.</summary>
	string Name { get; }

	/// <summary>Gets its path, or <see langword="null"/> where the system gives an app none.</summary>
	string? LocalPath { get; }

	/// <summary>
	/// Opens it for writing, which empties one that is already there.
	/// </summary>
	/// <returns>The stream. The caller disposes it.</returns>
	Task<Stream> OpenWriteAsync();
}
