using Latiprimere.Documents.Designer.ViewModels;

namespace Latiprimere.Documents.Designer.Tests.Fakes;

/// <summary>
/// Stands in for the system's file picker, giving the bytes it was made with, or none as if cancelled.
/// </summary>
/// <param name="bytes">The bytes it gives, or <see langword="null"/>.</param>
internal sealed class FakeImagePicker(byte[]? bytes) : IImagePicker
{
	/// <summary>Gets how many times it was asked.</summary>
	public int Asked { get; private set; }

	/// <inheritdoc/>
	public Task<byte[]?> PickAsync()
	{
		this.Asked++;

		return Task.FromResult(bytes);
	}
}
