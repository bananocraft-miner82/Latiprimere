namespace Latiprimere.Documents.Elements;

/// <summary>
/// Elements on top of each other in the same space, the first at the bottom, such as a watermark behind text
/// (ADR 0078, D1). The space is as tall as the tallest layer, and each layer's space is that tall. Layers aren't
/// split across pages.
/// </summary>
public sealed record LayersElement : DocumentElement
{
	/// <summary>
	/// Gets the layers, the bottom first.
	/// </summary>
	public IReadOnlyList<DocumentElement> Layers { get; init; } = [];
}
