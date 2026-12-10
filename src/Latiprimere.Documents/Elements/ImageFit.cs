namespace Latiprimere.Documents.Elements;

/// <summary>
/// How an image fills its space (ADR 0078, D7).
/// </summary>
public enum ImageFit
{
	/// <summary>As large as fits in the space, keeping its shape: as wide as the space, or as tall where the space's
	/// height is fixed and the image would be taller.</summary>
	Contain = 0,

	/// <summary>Covering the whole space, keeping its shape, centred and cut at the space's edges.</summary>
	Cover = 1,

	/// <summary>Stretched to the space's width and height, its shape changed to fit.</summary>
	Stretch = 2,
}
