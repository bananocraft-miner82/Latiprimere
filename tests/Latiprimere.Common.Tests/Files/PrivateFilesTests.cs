using System.Security.AccessControl;
using System.Security.Principal;
using Xunit;

namespace Latiprimere.Common.Tests.Files;

/// <summary>
/// Tests that jobs kept on disk are the current user's alone.
/// </summary>
public sealed class PrivateFilesTests : IDisposable
{
	private readonly string root = Path.Combine(Path.GetTempPath(), $"latiprimere-private-{Guid.NewGuid():N}"); // The tests' own folder

	[Fact]
	public async Task GivenAFolderAndAFileWhenCreatedThenOnlyTheCurrentUserCanUseThem()
	{
		// Arrange
		string folder = Path.Combine(this.root, "above", "jobs");
		string file = Path.Combine(folder, "one.job");

		// Act
		PrivateFiles.CreateFolder(folder);
		await PrivateFiles.WriteAsync(file, new byte[] { 1, 2, 3 }, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal([1, 2, 3], await File.ReadAllBytesAsync(file, TestContext.Current.CancellationToken));

		if (OperatingSystem.IsWindows())
		{
			using WindowsIdentity identity = WindowsIdentity.GetCurrent();
			AuthorizationRuleCollection rules = new FileInfo(file).GetAccessControl().GetAccessRules(includeExplicit: true, includeInherited: true, typeof(SecurityIdentifier));
			Assert.Equal(identity.User, Assert.Single(rules.Cast<FileSystemAccessRule>()).IdentityReference);
		}
		else
		{
			Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute, File.GetUnixFileMode(folder));
			Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(file));
		}
	}

	[Fact]
	public async Task GivenAFileThatExistsWhenWrittenThenItIsLeftAsItIs()
	{
		// Arrange
		string file = Path.Combine(this.root, "one.job");
		PrivateFiles.CreateFolder(this.root);
		PrivateFiles.CreateFolder(this.root);
		await PrivateFiles.WriteAsync(file, new byte[] { 1 }, TestContext.Current.CancellationToken);

		// Act, Assert
		await Assert.ThrowsAsync<IOException>(() => PrivateFiles.WriteAsync(file, new byte[] { 2 }, TestContext.Current.CancellationToken));
		Assert.Equal([1], await File.ReadAllBytesAsync(file, TestContext.Current.CancellationToken));
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		if (Directory.Exists(this.root))
		{
			Directory.Delete(this.root, recursive: true);
		}
	}
}
