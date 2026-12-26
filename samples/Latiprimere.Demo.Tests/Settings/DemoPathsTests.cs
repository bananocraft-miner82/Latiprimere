using Latiprimere.Demo.Settings;
using Xunit;

namespace Latiprimere.Demo.Tests.Settings;

public sealed class DemoPathsTests
{
	[Fact]
	public void GivenADataFolderWhenSettingsFileReadThenIsSettingsJsonInIt()
	{
		// Arrange
		string dataDirectory = Path.Combine(Path.GetTempPath(), "demo");
		DemoPaths paths = new DemoPaths(dataDirectory);

		// Act
		string settingsFile = paths.SettingsFile;

		// Assert
		Assert.Equal(Path.Combine(dataDirectory, "settings.json"), settingsFile);
	}

	[Theory]
	[InlineData("")]
	[InlineData("   ")]
	public void GivenABlankDataFolderWhenCreatedThenThrowsArgumentException(string dataDirectory)
	{
		// Arrange — dataDirectory is empty or whitespace (provided by InlineData above)
		Func<DemoPaths> create = () => new DemoPaths(dataDirectory);

		// Act
		Exception? exception = Record.Exception(create);

		// Assert
		Assert.IsType<ArgumentException>(exception);
	}

	[Fact]
	public void GivenTheCurrentUserWhenPathsReadThenAreInAFolderNamedAfterTheDemo()
	{
		// Arrange
		DemoPaths paths = DemoPaths.ForCurrentUser();

		// Act
		string folderName = Path.GetFileName(paths.DataDirectory);

		// Assert
		Assert.Equal("Latiprimere.Demo", folderName);
		Assert.True(Path.IsPathFullyQualified(paths.DataDirectory));
	}

	[Fact]
	public void GivenALinuxUserWithNoConfigFolderYetWhenPathsReadThenAreStillInIt()
	{
		Assert.SkipUnless(OperatingSystem.IsLinux(), "Only Linux takes the folder from XDG_CONFIG_HOME.");

		// Arrange — as for a new user, whose ~/.config nothing has made yet
		string? previous = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME");
		string configFolder = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
		Environment.SetEnvironmentVariable("XDG_CONFIG_HOME", configFolder);

		try
		{
			// Act
			DemoPaths paths = DemoPaths.ForCurrentUser();

			// Assert
			Assert.Equal(Path.Combine(configFolder, "Latiprimere.Demo"), paths.DataDirectory);
		}
		finally
		{
			Environment.SetEnvironmentVariable("XDG_CONFIG_HOME", previous);
		}
	}
}
