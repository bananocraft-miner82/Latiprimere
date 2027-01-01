using Avalonia.Platform.Storage;
using Latiprimere.Dialogs.Avalonia.Printing;

namespace Latiprimere.Dialogs.Avalonia.Files;

/// <summary>
/// A file the user chose in the system's save window.
/// </summary>
/// <param name="file">The file, as Avalonia gives it.</param>
internal sealed class StoragePdfFile(IStorageFile file) : IPdfFile
{
	/// <inheritdoc/>
	public string Name
	{
		get
		{
			return file.Name;
		}
	}

	/// <inheritdoc/>
	public string? LocalPath
	{
		get
		{
			return file.TryGetLocalPath();
		}
	}

	/// <inheritdoc/>
	public Task<Stream> OpenWriteAsync()
	{
		return file.OpenWriteAsync();
	}
}
