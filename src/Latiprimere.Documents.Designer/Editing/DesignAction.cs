namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// What a button in the properties panel does (ADR 0081, D7 as amended on 2026-12-20).
/// </summary>
internal enum DesignAction
{
	/// <summary>Chooses a PNG or JPEG for an image, embedded in the template.</summary>
	ChooseImage = 0,

	/// <summary>Takes an image's picture away, putting back the placeholder a new image has.</summary>
	RemoveImage = 1,
}
