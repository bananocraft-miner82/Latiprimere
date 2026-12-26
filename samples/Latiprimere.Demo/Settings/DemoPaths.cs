namespace Latiprimere.Demo.Settings;

/// <summary>
/// Where the demo keeps its files: a folder of its own in the user's application data folder.
/// </summary>
internal sealed class DemoPaths : IDemoPaths
{
	private const string FolderName = "Latiprimere.Demo";       // The demo's folder in the application data folder
	private const string SettingsFileName = "settings.json";    // The settings file in it
	private const string BlocksFolderName = "Blocks";            // The designer's saved blocks' folder in it

	/// <summary>
	/// Initialises a new instance of the <see cref="DemoPaths"/> class.
	/// </summary>
	/// <param name="dataDirectory">The folder holding the demo's files.</param>
	public DemoPaths(string dataDirectory)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(dataDirectory);

		this.DataDirectory = dataDirectory;
	}

	/// <inheritdoc/>
	public string DataDirectory { get; }

	/// <inheritdoc/>
	public string SettingsFile
	{
		get
		{
			return Path.Combine(this.DataDirectory, DemoPaths.SettingsFileName);
		}
	}

	/// <inheritdoc/>
	public string BlocksDirectory
	{
		get
		{
			return Path.Combine(this.DataDirectory, DemoPaths.BlocksFolderName);
		}
	}

	/// <summary>
	/// Gives the paths in the current user's application data folder: <c>%APPDATA%</c> on Windows,
	/// <c>~/.config</c> on Linux and <c>~/Library/Application Support</c> on macOS.
	/// </summary>
	/// <returns>The paths.</returns>
	public static DemoPaths ForCurrentUser()
	{
		// .NET calls macOS's ~/Library/Application Support the local application data folder, and gives ~/.config for
		// the other on macOS too, which Mac apps don't use
		Environment.SpecialFolder folder = OperatingSystem.IsMacOS()
			? Environment.SpecialFolder.LocalApplicationData
			: Environment.SpecialFolder.ApplicationData;

		// Not verified, as .NET otherwise gives an empty path for a folder that doesn't exist, such as a new Linux
		// user's ~/.config, and the demo's files would go in whichever folder it was started from
		string applicationData = Environment.GetFolderPath(folder, Environment.SpecialFolderOption.DoNotVerify);

		return new DemoPaths(Path.Combine(applicationData, DemoPaths.FolderName));
	}
}
