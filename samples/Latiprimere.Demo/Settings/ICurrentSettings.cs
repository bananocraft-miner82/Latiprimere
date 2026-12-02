namespace Latiprimere.Demo.Settings;

/// <summary>
/// The settings in use, shared by the pages: read once at start-up, and saved whenever a page changes them.
/// </summary>
internal interface ICurrentSettings
{
	/// <summary>Gets the settings in use: the defaults until <see cref="LoadAsync"/> has read the saved ones.</summary>
	DemoSettings Current { get; }

	/// <summary>
	/// Reads the saved settings and puts them in use.
	/// </summary>
	/// <param name="cancellationToken">Cancels the read.</param>
	/// <returns>The settings, and whether they were read.</returns>
	Task<SettingsLoadResult> LoadAsync(CancellationToken cancellationToken);

	/// <summary>
	/// Puts the settings in use at once, and saves them. A save that fails is logged, not thrown: the settings stay in
	/// use for this run.
	/// </summary>
	/// <param name="settings">The settings.</param>
	/// <param name="cancellationToken">Cancels the save.</param>
	/// <returns>A task that completes once they are saved, or the save has failed.</returns>
	Task SaveAsync(DemoSettings settings, CancellationToken cancellationToken);
}
