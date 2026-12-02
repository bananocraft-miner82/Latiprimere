using Microsoft.Extensions.Logging;

namespace Latiprimere.Demo.Settings;

/// <summary>
/// The settings in use, kept in memory and saved through the settings store.
/// </summary>
internal sealed partial class CurrentSettings : ICurrentSettings
{
	private readonly ISettingsStore store;            // Where the settings are saved
	private readonly ILogger<CurrentSettings> logger; // Diagnostic logger

	/// <summary>
	/// Initialises a new instance of the <see cref="CurrentSettings"/> class, with the defaults in use.
	/// </summary>
	/// <param name="store">Where the settings are saved.</param>
	/// <param name="logger">The logger.</param>
	public CurrentSettings(ISettingsStore store, ILogger<CurrentSettings> logger)
	{
		ArgumentNullException.ThrowIfNull(store);
		ArgumentNullException.ThrowIfNull(logger);

		this.store = store;
		this.logger = logger;
	}

	/// <inheritdoc/>
	public DemoSettings Current { get; private set; } = new DemoSettings();

	/// <inheritdoc/>
	public async Task<SettingsLoadResult> LoadAsync(CancellationToken cancellationToken)
	{
		SettingsLoadResult result = await this.store.LoadAsync(cancellationToken).ConfigureAwait(false);

		this.Current = result.Settings;

		return result;
	}

	/// <inheritdoc/>
	public async Task SaveAsync(DemoSettings settings, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(settings);

		// In use at once, whether or not the save works
		this.Current = settings;

		try
		{
			await this.store.SaveAsync(settings, cancellationToken).ConfigureAwait(false);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			CurrentSettings.LogSaveFailed(this.logger, exception);
		}
	}

	/// <summary>Logs that the settings couldn't be saved.</summary>
	/// <param name="logger">The logger.</param>
	/// <param name="exception">Why.</param>
	[LoggerMessage(EventId = 3, Level = LogLevel.Warning, Message = "The settings couldn't be saved; they stay in use until the demo closes.")]
	private static partial void LogSaveFailed(ILogger logger, Exception exception);
}
