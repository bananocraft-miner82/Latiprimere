using Microsoft.Extensions.Logging;

namespace Latiprimere.Demo.Diagnostics;

/// <summary>
/// Keeps the last log entries, from the demo's start, for the Diagnostics page (ADR 0068, D12 and "DA-6 in detail").
/// </summary>
/// <remarks>
/// It is the demo's own log provider: registered with the demo's logging, which Latiprimere's print systems log
/// through, it hears what the logging's filters let through, Debug and up for Latiprimere and the demo, Warning and
/// up for the rest (<see cref="Hosting.DemoHost"/>).
/// </remarks>
internal sealed class LogCollector : ILoggerProvider
{
	/// <summary>How many entries are kept.</summary>
	public const int Capacity = 1000;

	/// <summary>
	/// Gets the entries kept, oldest first.
	/// </summary>
	public CappedLog<LogEntry> Entries { get; } = new CappedLog<LogEntry>(LogCollector.Capacity);

	/// <inheritdoc/>
	public ILogger CreateLogger(string categoryName)
	{
		ArgumentNullException.ThrowIfNull(categoryName);

		return new CollectingLogger(this.Entries, categoryName);
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		// Nothing held: the entries stay readable until the demo closes
	}

	/// <summary>
	/// A logger for one category, adding each entry the logging's filters let through.
	/// </summary>
	private sealed class CollectingLogger : ILogger
	{
		private readonly CappedLog<LogEntry> entries; // Where entries go
		private readonly string category;             // The category logged under

		/// <summary>
		/// Initialises a new instance of the <see cref="CollectingLogger"/> class.
		/// </summary>
		/// <param name="entries">Where entries go.</param>
		/// <param name="category">The category logged under.</param>
		public CollectingLogger(CappedLog<LogEntry> entries, string category)
		{
			this.entries = entries;
			this.category = category;
		}

		/// <inheritdoc/>
		public IDisposable? BeginScope<TState>(TState state)
			where TState : notnull
		{
			// Scopes aren't shown
			return null;
		}

		/// <inheritdoc/>
		public bool IsEnabled(LogLevel logLevel)
		{
			// The logging's filters choose the levels; this logger takes whatever they let through
			return logLevel != LogLevel.None;
		}

		/// <inheritdoc/>
		public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
		{
			ArgumentNullException.ThrowIfNull(formatter);

			if (!this.IsEnabled(logLevel))
			{
				return;
			}

			this.entries.Add(new LogEntry(
				DateTimeOffset.Now,
				logLevel,
				this.category,
				formatter(state, exception),
				exception?.GetType().FullName,
				exception?.Message));
		}
	}
}
