using System.Runtime.InteropServices;

namespace Latiprimere.Documents.Templates;

/// <summary>
/// An image's bytes: a <c>byte[]</c>, <see cref="ReadOnlyMemory{T}"/> or <see cref="Memory{T}"/> of bytes, or
/// a <see cref="Stream"/>, read from where it is.
/// </summary>
/// <param name="value">The bytes.</param>
internal sealed class ImageModelNode(object value) : ModelNode
{
	/// <inheritdoc/>
	public override object? ImageSource
	{
		get
		{
			// An array or stream by reference; a memory by the part of the array it is, which compares by value
			return value switch
			{
				byte[] or Stream                                                                                  => value,
				ReadOnlyMemory<byte> memory when MemoryMarshal.TryGetArray(memory, out ArraySegment<byte> segment) => segment,
				Memory<byte> memory when MemoryMarshal.TryGetArray((ReadOnlyMemory<byte>)memory, out ArraySegment<byte> segment) => segment,
				_                                                                                                 => null,
			};
		}
	}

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
