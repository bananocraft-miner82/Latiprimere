using Latiprimere.Testing.Fakes;
using Microsoft.Extensions.Logging;

namespace Latiprimere.CloudPrinting.Server.Tests.Fakes;

/// <summary>
/// Puts everything an application logs in one place.
/// </summary>
internal sealed class RecordingLoggerProvider : ILoggerProvider
{
	private readonly RecordingLogger logger;  // Where it goes

	/// <summary>
	/// Initialises a new instance of the <see cref="RecordingLoggerProvider"/> class.
	/// </summary>
	/// <param name="logger">Where it goes.</param>
	internal RecordingLoggerProvider(RecordingLogger logger)
	{
		this.logger = logger;
	}

	/// <inheritdoc/>
	public ILogger CreateLogger(string categoryName)
	{
		return this.logger;
	}

	/// <inheritdoc/>
	public void Dispose()
	{
	}
}
