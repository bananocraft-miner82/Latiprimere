namespace Latiprimere.Demo.Settings;

/// <summary>
/// The settings read at start-up, and what happened when reading them.
/// </summary>
/// <param name="Settings">The settings to use: the saved ones, or the defaults.</param>
/// <param name="Outcome">Whether the saved settings were read, and if not, why.</param>
/// <param name="SetAsidePath">Where an unreadable file was moved to, when <paramref name="Outcome"/> is
/// <see cref="SettingsLoadOutcome.SetAside"/>.</param>
internal sealed record SettingsLoadResult(DemoSettings Settings, SettingsLoadOutcome Outcome, string? SetAsidePath = null);
