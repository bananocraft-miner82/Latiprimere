using Latiprimere.Dialogs.Avalonia.Printing;

namespace Latiprimere.Dialogs.Avalonia.Files;

/// <summary>
/// A file the user chose in the system's save window, whose extension was added to the name they typed.
/// </summary>
/// <param name="path">Its path.</param>
internal sealed class LocalPdfFile(string path) : IPdfFile
{
	/// <inheritdoc/>
	public string Name
	{
		get
		{
			return Path.GetFileName(path);
		}
	}

	/// <inheritdoc/>
	public string? LocalPath
	{
		get
		{
			return path;
		}
	}

	/// <inheritdoc/>
	/// <remarks>
	/// Only if it still isn't there, as nobody was asked about replacing it.
	/// </remarks>
	public Task<Stream> OpenWriteAsync()
	{
		return Task.FromResult<Stream>(new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None));
	}
}
