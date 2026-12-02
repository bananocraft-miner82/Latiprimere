namespace Latiprimere.Demo.Tests.Fixtures;

/// <summary>
/// A new, empty folder for one test, deleted when the test ends.
/// </summary>
internal sealed class TemporaryDirectory : IDisposable
{
	private const string ParentFolderName = "Latiprimere.Demo.Tests"; // Groups the tests' folders in the temp folder

	/// <summary>
	/// Initialises a new instance of the <see cref="TemporaryDirectory"/> class, creating the folder.
	/// </summary>
	public TemporaryDirectory()
	{
		this.FullPath = Path.Combine(Path.GetTempPath(), TemporaryDirectory.ParentFolderName, Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(this.FullPath);
	}

	/// <summary>Gets the folder's full path.</summary>
	public string FullPath { get; }

	/// <inheritdoc/>
	public void Dispose()
	{
		// A file still open elsewhere mustn't fail the test; the temp folder is cleared eventually anyway
		try
		{
			Directory.Delete(this.FullPath, recursive: true);
		}
		catch (IOException)
		{
		}
		catch (UnauthorizedAccessException)
		{
		}
	}
}
