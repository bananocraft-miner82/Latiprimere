using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;

namespace Latiprimere;

/// <summary>
/// Creates folders and files that only the current user can use, for jobs kept on disk.
/// </summary>
internal static class PrivateFiles
{
	private const UnixFileMode FolderMode = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;
	private const UnixFileMode FileMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;

	/// <summary>
	/// Creates a folder, and any above it, so only the current user can use it: on Windows with an access list of its
	/// own that inherits nothing, elsewhere with mode 700. A folder that exists is left as it is.
	/// </summary>
	/// <param name="folder">The folder, as a full path.</param>
	internal static void CreateFolder(string folder)
	{
		if (Directory.Exists(folder))
		{
			return;
		}

		string? parent = Path.GetDirectoryName(folder);

		if (parent is not null)
		{
			Directory.CreateDirectory(parent);
		}

		if (OperatingSystem.IsWindows())
		{
			PrivateFiles.CreateFolderOnWindows(folder);
		}
		else
		{
			Directory.CreateDirectory(folder, PrivateFiles.FolderMode);
		}
	}

	/// <summary>
	/// Creates a new file, readable by the current user only where the system has modes.
	/// </summary>
	/// <param name="path">The file.</param>
	/// <returns>The file, open for writing.</returns>
	internal static FileStream CreateFile(string path)
	{
		FileStreamOptions options = new FileStreamOptions
		{
			Mode       = System.IO.FileMode.CreateNew,
			Access     = FileAccess.Write,
			Share      = FileShare.None,
			Options    = FileOptions.Asynchronous,
			BufferSize = 81920
		};

		if (!OperatingSystem.IsWindows())
		{
			options.UnixCreateMode = PrivateFiles.FileMode;
		}

		return new FileStream(path, options);
	}

	/// <summary>
	/// Writes a new file and flushes it to the disk.
	/// </summary>
	/// <param name="path">The file.</param>
	/// <param name="bytes">What it holds.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>A task that completes once it is on disk.</returns>
	internal static async Task WriteAsync(string path, ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken)
	{
		FileStream file = PrivateFiles.CreateFile(path);

		await using (file.ConfigureAwait(false))
		{
			await file.WriteAsync(bytes, cancellationToken).ConfigureAwait(false);
			file.Flush(flushToDisk: true);
		}
	}

	/// <summary>
	/// Creates a folder on Windows whose access list gives the current user alone full control, inheriting nothing
	/// from the folder above, and passing it on to everything inside.
	/// </summary>
	/// <param name="folder">The folder.</param>
	[SupportedOSPlatform("windows")]
	private static void CreateFolderOnWindows(string folder)
	{
		using WindowsIdentity identity = WindowsIdentity.GetCurrent();
		SecurityIdentifier user = identity.User ?? throw new InvalidOperationException("The current user has no security identifier.");

		DirectorySecurity security = new DirectorySecurity();
		security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
		security.AddAccessRule(new FileSystemAccessRule(user, FileSystemRights.FullControl, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));

		new DirectoryInfo(folder).Create(security);
	}
}
