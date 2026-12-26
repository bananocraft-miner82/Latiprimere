namespace Latiprimere.Documents.Designer.ViewModels;

/// <summary>
/// Asks the person for a font's file, as <b>Add font from file…</b> does: the system's own file picker in the
/// designer, and a stand-in in tests (ADR 0089, D10).
/// </summary>
internal interface IFontPicker
{
	/// <summary>
	/// Asks for a font.
	/// </summary>
	/// <returns>The file, or <see langword="null"/> when none was chosen.</returns>
	Task<PickedFile?> PickAsync();
}
