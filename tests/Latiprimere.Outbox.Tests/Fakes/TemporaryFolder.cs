namespace Latiprimere.Outbox.Tests.Fakes;

/// <summary>
/// A folder of a test's own, deleted when the test ends.
/// </summary>
internal sealed class TemporaryFolder : IDisposable
{
	/// <summary>
	/// Initialises a new instance of the <see cref="TemporaryFolder"/> class: a path under the system's temporary
	/// folder, not yet created, as an outbox creates its own.
	/// </summary>
	public TemporaryFolder()
	{
		this.Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "latiprimere-outbox-tests", Guid.NewGuid().ToString("N"));
	}

	/// <summary>
	/// Gets the folder's path.
	/// </summary>
	public string Path { get; }

	/// <inheritdoc/>
	public void Dispose()
	{
		if (Directory.Exists(this.Path))
		{
			Directory.Delete(this.Path, recursive: true);
		}
	}
}
