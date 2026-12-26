using Microsoft.Extensions.Logging;

namespace Latiprimere.Testing.Fakes;

/// <summary>
/// A logger that keeps every entry in memory, so tests can check what an adapter logged, and wait for an entry logged
/// from another thread, such as by a job being sent.
/// </summary>
public sealed class RecordingLogger : ILogger
{
	private readonly Lock gate = new Lock();                                                    // Guards the entries
	private readonly List<(LogLevel Level, string Message, Exception? Exception)> entries = []; // Entries, in order

	/// <summary>Gets the entries logged so far, in order.</summary>
	public IReadOnlyList<(LogLevel Level, string Message, Exception? Exception)> Entries
	{
		get
		{
			lock (this.gate)
			{
				return this.entries.ToList();
			}
		}
	}

	/// <summary>Scopes are not recorded.</summary>
	/// <typeparam name="TState">The scope state type.</typeparam>
	/// <param name="state">The scope state.</param>
	/// <returns>Always <see langword="null"/>.</returns>
	public IDisposable? BeginScope<TState>(TState state)
		where TState : notnull
	{
		return null;
	}

	/// <summary>Every level is enabled.</summary>
	/// <param name="logLevel">The level.</param>
	/// <returns>Always <see langword="true"/>.</returns>
	public bool IsEnabled(LogLevel logLevel)
	{
		return true;
	}

	/// <summary>Records the entry.</summary>
	/// <typeparam name="TState">The state type.</typeparam>
	/// <param name="logLevel">The level.</param>
	/// <param name="eventId">The event ID.</param>
	/// <param name="state">The state.</param>
	/// <param name="exception">The exception, if any.</param>
	/// <param name="formatter">Formats the message.</param>
	public void Log<TState>
	(
		LogLevel                         logLevel,
		EventId                          eventId,
		TState                           state,
		Exception?                       exception,
		Func<TState, Exception?, string> formatter
	)
	{
		ArgumentNullException.ThrowIfNull(formatter);
		string message = formatter(state, exception);

		lock (this.gate)
		{
			this.entries.Add((logLevel, message, exception));
		}
	}

	/// <summary>
	/// Waits until an entry whose message holds some text has been logged.
	/// </summary>
	/// <param name="text">The text, compared ordinally.</param>
	/// <param name="timeout">The longest wait.</param>
	/// <param name="cancellationToken">A token to stop waiting.</param>
	/// <returns>The first such entry.</returns>
	/// <exception cref="TimeoutException">None was logged in time.</exception>
	public async Task<(LogLevel Level, string Message, Exception? Exception)> WaitForEntryAsync(string text, TimeSpan timeout, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(text);
		DateTime giveUpAt = DateTime.UtcNow + timeout;

		while (true)
		{
			foreach ((LogLevel Level, string Message, Exception? Exception) entry in this.Entries)
			{
				if (entry.Message.Contains(text, StringComparison.Ordinal))
				{
					return entry;
				}
			}

			if (DateTime.UtcNow > giveUpAt)
			{
				throw new TimeoutException($"Nothing holding \"{text}\" was logged in {timeout}.");
			}

			await Task.Delay(20, cancellationToken).ConfigureAwait(false);
		}
	}
}
