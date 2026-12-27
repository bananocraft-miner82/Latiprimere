namespace Latiprimere.Demo.Settings;

/// <summary>
/// Where the demo keeps its files.
/// </summary>
internal interface IDemoPaths
{
	/// <summary>Gets the folder holding the demo's files.</summary>
	string DataDirectory { get; }

	/// <summary>Gets the settings file's path.</summary>
	string SettingsFile { get; }

	/// <summary>Gets the folder of the designer's saved blocks.</summary>
	string BlocksDirectory { get; }
}
