namespace Latiprimere.Demo.Settings;

/// <summary>
/// Reads and saves the demo's settings.
/// </summary>
internal interface ISettingsStore
{
	/// <summary>
	/// Reads the saved settings, or gives the defaults when there are none or they can't be read.
	/// </summary>
	/// <param name="cancellationToken">Cancels the read.</param>
	/// <returns>The settings, and whether they were read.</returns>
	Task<SettingsLoadResult> LoadAsync(CancellationToken cancellationToken);

	/// <summary>
	/// Saves the settings, replacing the saved ones in one step, so a crash leaves the old or the new, never half.
	/// </summary>
	/// <param name="settings">The settings to save.</param>
	/// <param name="cancellationToken">Cancels the save.</param>
	/// <returns>A task that completes once they are saved.</returns>
	Task SaveAsync(DemoSettings settings, CancellationToken cancellationToken);
}
