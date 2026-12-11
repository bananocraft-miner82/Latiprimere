namespace Latiprimere.Documents.Templates;

/// <summary>
/// An image's bytes: a <c>byte[]</c>, <see cref="ReadOnlyMemory{T}"/> or <see cref="Memory{T}"/> of bytes, or
/// a <see cref="Stream"/>, read from where it is.
/// </summary>
/// <param name="value">The bytes.</param>
internal sealed class ImageModelNode(object value) : ModelNode
{
	/// <inheritdoc/>
	public override bool IsTruthy
	{
		get
		{
			return true;
		}
	}

	/// <inheritdoc/>
	public override DocumentImage? ToImage()
	{
		return value switch
		{
			byte[] bytes                 => DocumentImage.FromBytes(bytes),
			ReadOnlyMemory<byte> memory  => DocumentImage.FromBytes(memory.ToArray()),
			Memory<byte> memory          => DocumentImage.FromBytes(memory.ToArray()),
			Stream stream                => DocumentImage.FromStream(stream),
			_                            => null,
		};
	}
}
