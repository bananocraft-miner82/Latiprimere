using Latiprimere.Documents.Designer.ViewModels;

namespace Latiprimere.Documents.Designer.Tests.Fakes;

/// <summary>
/// Stands in for the system's file picker, giving the files it was made with in turn, or none as if cancelled.
/// </summary>
/// <param name="files">The files it gives.</param>
internal sealed class FakeFontPicker(params PickedFile?[] files) : IFontPicker
{
	/// <summary>Gets how many times it was asked.</summary>
	public int Asked { get; private set; }

	/// <inheritdoc/>
	public Task<PickedFile?> PickAsync()
	{
		return Task.FromResult(this.Asked < files.Length ? files[this.Asked++] : null);
	}
}
