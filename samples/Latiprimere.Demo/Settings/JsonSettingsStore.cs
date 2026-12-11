using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace Latiprimere.Demo.Settings;

/// <summary>
/// Keeps the settings as a JSON file in the demo's folder.
/// </summary>
/// <remarks>
/// A file that isn't valid settings is renamed with <c>.bad</c> added, so the user can look at it, and the defaults
/// are used. A file that can't be opened at all, such as one another program has locked, is left alone.
/// </remarks>
internal sealed partial class JsonSettingsStore : ISettingsStore
{
	private const string TemporarySuffix = ".tmp";      // Added to the file being written, before it replaces the old
	private const string SetAsideSuffix = ".bad";       // Added to a file that couldn't be read, when it's moved aside

	private readonly IDemoPaths paths;                  // Where the settings file is
	private readonly ILogger<JsonSettingsStore> logger; // Diagnostic logger

	/// <summary>
	/// Initialises a new instance of the <see cref="JsonSettingsStore"/> class.
	/// </summary>
	/// <param name="paths">Where the settings file is.</param>
	/// <param name="logger">The logger.</param>
	public JsonSettingsStore(IDemoPaths paths, ILogger<JsonSettingsStore> logger)
	{
		ArgumentNullException.ThrowIfNull(paths);
		ArgumentNullException.ThrowIfNull(logger);

		this.paths = paths;
		this.logger = logger;
	}

	/// <inheritdoc/>
	public async Task<SettingsLoadResult> LoadAsync(CancellationToken cancellationToken)
	{
		string path = this.paths.SettingsFile;

		// Nothing saved yet: the first start
		if (!File.Exists(path))
		{
			return new SettingsLoadResult(new DemoSettings(), SettingsLoadOutcome.NoneSaved);
		}

		try
		{
			// Read the file; a JSON null is no settings at all, so unreadable too
			DemoSettings? settings;

			await using (FileStream stream = JsonSettingsStore.OpenForReading(path))
			{
				settings = await JsonSerializer
					.DeserializeAsync(stream, DemoSettingsJsonContext.Default.DemoSettings, cancellationToken)
					.ConfigureAwait(false);
			}

			if (settings != null)
			{
				return new SettingsLoadResult(settings, SettingsLoadOutcome.Loaded);
			}

			JsonSettingsStore.LogSettingsInvalid(this.logger, path, null);
		}
		catch (JsonException exception)
		{
			JsonSettingsStore.LogSettingsInvalid(this.logger, path, exception);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			// Couldn't even open it: leave it be, as moving it would most likely fail the same way
			JsonSettingsStore.LogSettingsUnreadable(this.logger, path, exception);

			return new SettingsLoadResult(new DemoSettings(), SettingsLoadOutcome.Unreadable);
		}

		// Not valid settings: keep it aside for the user to look at, and start again from the defaults
		string setAsidePath = path + JsonSettingsStore.SetAsideSuffix;

		File.Move(path, setAsidePath, overwrite: true);

		return new SettingsLoadResult(new DemoSettings(), SettingsLoadOutcome.SetAside, setAsidePath);
	}

	/// <inheritdoc/>
	public async Task SaveAsync(DemoSettings settings, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(settings);

		string path = this.paths.SettingsFile;
		string temporaryPath = path + JsonSettingsStore.TemporarySuffix;

		Directory.CreateDirectory(this.paths.DataDirectory);

		// Write a new file beside the old one, then swap it in with one move, so the saved settings are always whole
		await using (FileStream stream = new FileStream(
			temporaryPath,
			FileMode.Create,
			FileAccess.Write,
			FileShare.None,
			bufferSize: 4096,
			FileOptions.Asynchronous))
		{
			await JsonSerializer
				.SerializeAsync(stream, settings, DemoSettingsJsonContext.Default.DemoSettings, cancellationToken)
				.ConfigureAwait(false);
		}

		File.Move(temporaryPath, path, overwrite: true);
	}

	/// <summary>
	/// Opens the settings file to read it asynchronously.
	/// </summary>
	/// <param name="path">The settings file.</param>
	/// <returns>The open file.</returns>
	private static FileStream OpenForReading(string path)
	{
		return new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, bufferSize: 4096, FileOptions.Asynchronous);
	}

	/// <summary>Logs that the settings file isn't valid settings, and will be moved aside.</summary>
	/// <param name="logger">The logger.</param>
	/// <param name="path">The settings file.</param>
	/// <param name="exception">What the JSON reader found wrong, if anything.</param>
	[LoggerMessage(EventId = 1, Level = LogLevel.Warning, Message = "The settings in {Path} aren't valid, so the defaults are used.")]
	private static partial void LogSettingsInvalid(ILogger logger, string path, Exception? exception);

	/// <summary>Logs that the settings file couldn't be opened.</summary>
	/// <param name="logger">The logger.</param>
	/// <param name="path">The settings file.</param>
	/// <param name="exception">Why it couldn't be opened.</param>
	[LoggerMessage(EventId = 2, Level = LogLevel.Warning, Message = "The settings in {Path} couldn't be opened, so the defaults are used.")]
	private static partial void LogSettingsUnreadable(ILogger logger, string path, Exception exception);
}
