namespace Latiprimere.Documents.Designer.ViewModels;

/// <summary>
/// How the canvas's zoom is chosen.
/// </summary>
internal enum CanvasFit
{
	/// <summary>The user chose it.</summary>
	None = 0,

	/// <summary>The widest page's width fits the space.</summary>
	Width = 1,

	/// <summary>The largest page fits the space.</summary>
	Page = 2,
}
