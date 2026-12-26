namespace Latiprimere.Documents.Designer.ViewModels;

/// <summary>
/// Asks the person for a PNG or JPEG, as <b>Choose image…</b> does: the system's own file picker in the designer, and
/// a stand-in in tests (ADR 0081, D7 as amended on 2026-12-20).
/// </summary>
internal interface IImagePicker
{
	/// <summary>
	/// Asks for a picture.
	/// </summary>
	/// <returns>Its bytes, or <see langword="null"/> when none was chosen.</returns>
	Task<byte[]?> PickAsync();
}
