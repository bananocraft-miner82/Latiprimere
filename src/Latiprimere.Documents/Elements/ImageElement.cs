namespace Latiprimere.Documents.Elements;

/// <summary>
/// A JPEG or PNG image (ADR 0078, D7). It is as wide as its space and as tall as its shape makes it, unless
/// <see cref="Fit"/> says otherwise; a decoration such as <see cref="SizeElement"/> sets its size. An image doesn't
/// split across pages.
/// </summary>
public sealed record ImageElement : DocumentElement
{
	/// <summary>
	/// Gets the image, or <see langword="null"/> in a template whose <see cref="ImagePlaceholder"/> gives it.
	/// </summary>
	public DocumentImage? Image { get; init; }

	/// <summary>
	/// Gets the placeholder for the image, in a template: the path of the bytes of a JPEG or PNG in its model, a
	/// <c>byte[]</c>, <see cref="ReadOnlyMemory{T}"/> of bytes or <see cref="Stream"/> (ADR 0079, T3). A
	/// missing image shows nothing. <see langword="null"/> for an image of its own.
	/// </summary>
	public Placeholder? ImagePlaceholder { get; init; }

	/// <summary>
	/// Gets how the image fills its space: <see cref="ImageFit.Contain"/> unless given.
	/// </summary>
	public ImageFit Fit { get; init; }
}
