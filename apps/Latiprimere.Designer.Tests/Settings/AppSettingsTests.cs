using Latiprimere.Designer.Settings;
using Xunit;

namespace Latiprimere.Designer.Tests.Settings;

/// <summary>
/// What the app remembers between sessions (ADR 0081, D7 as amended on 2026-12-18): written and read back, with a
/// missing, long or odd file giving the defaults.
/// </summary>
public sealed class AppSettingsTests : IDisposable
{
	private readonly string folder = Path.Combine(Path.GetTempPath(), "Latiprimere.Designer.Tests", Guid.NewGuid().ToString("N"));

	public void Dispose()
	{
		if (Directory.Exists(this.folder))
		{
			Directory.Delete(this.folder, recursive: true);
		}
	}

	[Fact]
	public void GivenSettingsWhenSavedThenTheyAreReadBackAndTheFolderIsMade()
	{
		// Arrange
		string path = Path.Combine(this.folder, "nested", "settings.txt");

		// Act
		bool saved = new AppSettings { IsToolboxCompact = true }.Save(path);
		AppSettings compact = AppSettings.Load(path);
		new AppSettings { IsToolboxCompact = false }.Save(path);
		AppSettings named = AppSettings.Load(path);

		// Assert
		Assert.True(saved);
		Assert.True(compact.IsToolboxCompact);
		Assert.False(named.IsToolboxCompact);
	}

	[Theory]
	[InlineData(null)]
	[InlineData("")]
	[InlineData("toolbox")]
	[InlineData("=compact\nother=compact\ntoolbox=sideways")]
	public void GivenNoFileOrOneWithoutTheSettingWhenReadThenTheDefaultsAreGiven(string? text)
	{
		// Arrange
		Directory.CreateDirectory(this.folder);
		string path = Path.Combine(this.folder, "settings.txt");

		if (text is not null)
		{
			File.WriteAllText(path, text);
		}

		// Act
		AppSettings settings = AppSettings.Load(path);

		// Assert
		Assert.False(settings.IsToolboxCompact);
	}

	[Fact]
	public void GivenAFileTooLongWhenReadThenItIsIgnored()
	{
		// Arrange
		Directory.CreateDirectory(this.folder);
		string path = Path.Combine(this.folder, "settings.txt");
		File.WriteAllText(path, "toolbox=compact\n" + new string('x', 70_000));

		// Act
		AppSettings settings = AppSettings.Load(path);
		AppSettings spaced = AppSettings.Load(this.Write(" Toolbox = COMPACT \r\n"));

		// Assert
		Assert.False(settings.IsToolboxCompact);
		Assert.True(spaced.IsToolboxCompact);
	}

	[Fact]
	public void GivenAFolderInTheWayWhenSavedThenNothingIsWrittenAndNothingThrows()
	{
		// Arrange: a folder where the file would be
		string path = Path.Combine(this.folder, "settings.txt");
		Directory.CreateDirectory(path);

		// Act
		bool saved = new AppSettings { IsToolboxCompact = true }.Save(path);

		// Assert
		Assert.False(saved);
		Assert.False(AppSettings.Load(path).IsToolboxCompact);
	}

	[Fact]
	public void GivenALinuxUserWithNoConfigFolderYetWhenThePathIsReadThenItIsStillInIt()
	{
		Assert.SkipUnless(OperatingSystem.IsLinux(), "Only Linux takes the folder from XDG_CONFIG_HOME.");

		// Arrange: as for a new user, whose ~/.config nothing has made yet
		string? previous = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME");
		Environment.SetEnvironmentVariable("XDG_CONFIG_HOME", this.folder);

		try
		{
			// Act
			string path = AppSettings.PathForCurrentUser();

			// Assert
			Assert.Equal(Path.Combine(this.folder, "Latiprimere Designer", "settings.txt"), path);
		}
		finally
		{
			Environment.SetEnvironmentVariable("XDG_CONFIG_HOME", previous);
		}
	}

	/// <summary>
	/// Writes a settings file.
	/// </summary>
	/// <param name="text">What it holds.</param>
	/// <returns>Its path.</returns>
	private string Write(string text)
	{
		string path = Path.Combine(this.folder, "other.txt");
		File.WriteAllText(path, text);

		return path;
	}
}
