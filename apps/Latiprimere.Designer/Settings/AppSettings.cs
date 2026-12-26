using System.Globalization;

namespace Latiprimere.Designer.Settings;

/// <summary>
/// What the app remembers between sessions: for now, whether the toolbox shows icons only (ADR 0081, D7 as amended on
/// 2026-12-18). Kept as lines of <c>name=value</c> in <c>settings.txt</c>, in the user's application data folder.
/// A file that can't be read, or a line the app doesn't know, is ignored, so a bad file only loses what it held.
/// </summary>
internal sealed class AppSettings
{
	/// <summary>The app's folder in the application data folder.</summary>
	private const string FolderName = "Latiprimere Designer";

	/// <summary>The settings file's name.</summary>
	private const string FileName = "settings.txt";

	/// <summary>The most of a settings file read, as it holds a line or two.</summary>
	private const int MaxLength = 64 * 1024;

	/// <summary>The name of the toolbox's setting.</summary>
	private const string ToolboxKey = "toolbox";

	/// <summary>The toolbox's value when it shows icons only.</summary>
	private const string Compact = "compact";

	/// <summary>The toolbox's value when it shows names too.</summary>
	private const string Named = "named";

	/// <summary>Gets or sets a value indicating whether the toolbox shows icons only.</summary>
	public bool IsToolboxCompact { get; set; }

	/// <summary>
	/// Gets the settings file's path for the current user: in <c>%APPDATA%</c> on Windows, <c>~/.config</c> on Linux
	/// and <c>~/Library/Application Support</c> on macOS, as the demo's are.
	/// </summary>
	/// <returns>The path.</returns>
	public static string PathForCurrentUser()
	{
		// .NET calls macOS's ~/Library/Application Support the local application data folder
		Environment.SpecialFolder folder = OperatingSystem.IsMacOS()
			? Environment.SpecialFolder.LocalApplicationData
			: Environment.SpecialFolder.ApplicationData;

		// Not verified, as .NET otherwise gives an empty path for a folder that doesn't exist, such as a new Linux
		// user's ~/.config, and the settings would go in whichever folder the app was started from
		string applicationData = Environment.GetFolderPath(folder, Environment.SpecialFolderOption.DoNotVerify);

		return Path.Combine(applicationData, AppSettings.FolderName, AppSettings.FileName);
	}

	/// <summary>
	/// Reads the settings from a file.
	/// </summary>
	/// <param name="path">The file.</param>
	/// <returns>What it holds, or the defaults when it's missing, too long or can't be read.</returns>
	public static AppSettings Load(string path)
	{
		ArgumentNullException.ThrowIfNull(path);

		AppSettings settings = new AppSettings();
		string text;

		try
		{
			FileInfo file = new FileInfo(path);

			if (!file.Exists || file.Length > AppSettings.MaxLength)
			{
				return settings;
			}

			text = File.ReadAllText(path);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			return settings;
		}

		foreach (string line in text.Split('\n'))
		{
			int equals = line.IndexOf('=', StringComparison.Ordinal);

			if (equals <= 0)
			{
				continue;
			}

			string key = line[..equals].Trim();
			string value = line[(equals + 1)..].Trim();

			if (string.Equals(key, AppSettings.ToolboxKey, StringComparison.OrdinalIgnoreCase))
			{
				settings.IsToolboxCompact = string.Equals(value, AppSettings.Compact, StringComparison.OrdinalIgnoreCase);
			}
		}

		return settings;
	}

	/// <summary>
	/// Writes the settings to a file, making its folder if need be. A file that can't be written is left as it was,
	/// as losing a setting isn't worth stopping the app for.
	/// </summary>
	/// <param name="path">The file.</param>
	/// <returns>Whether they were written.</returns>
	public bool Save(string path)
	{
		ArgumentNullException.ThrowIfNull(path);

		string text = string.Create
		(
			CultureInfo.InvariantCulture,
			$"{AppSettings.ToolboxKey}={(this.IsToolboxCompact ? AppSettings.Compact : AppSettings.Named)}{Environment.NewLine}"
		);

		try
		{
			Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
			File.WriteAllText(path, text);

			return true;
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			return false;
		}
	}
}
