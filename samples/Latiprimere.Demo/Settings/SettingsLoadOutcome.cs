namespace Latiprimere.Demo.Settings;

/// <summary>
/// What happened when the settings were read.
/// </summary>
internal enum SettingsLoadOutcome
{
	/// <summary>The saved settings were read.</summary>
	Loaded = 0,

	/// <summary>There were none saved yet, so the defaults are in use.</summary>
	NoneSaved = 1,

	/// <summary>The file wasn't valid settings: it was renamed out of the way, and the defaults are in use.</summary>
	SetAside = 2,

	/// <summary>The file couldn't be opened, so the defaults are in use and the file was left alone.</summary>
	Unreadable = 3,
}
