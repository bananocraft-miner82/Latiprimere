using Latiprimere.Demo.Settings;

namespace Latiprimere.Demo.Tests.Fakes;

/// <summary>
/// A settings store that gives what the test sets, and records what it is asked to save.
/// </summary>
internal sealed class FakeSettingsStore : ISettingsStore
{
	/// <summary>Gets or sets what reading the settings gives.</summary>
	public SettingsLoadResult LoadResult { get; set; } = new SettingsLoadResult(new DemoSettings(), SettingsLoadOutcome.NoneSaved);

	/// <summary>Gets the settings saved, in order.</summary>
	public List<DemoSettings> Saved { get; } = [];

	/// <inheritdoc/>
	public Task<SettingsLoadResult> LoadAsync(CancellationToken cancellationToken)
	{
		return Task.FromResult(this.LoadResult);
	}

	/// <inheritdoc/>
	public Task SaveAsync(DemoSettings settings, CancellationToken cancellationToken)
	{
		this.Saved.Add(settings);

		return Task.CompletedTask;
	}
}
