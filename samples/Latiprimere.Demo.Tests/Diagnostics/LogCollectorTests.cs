using Latiprimere.Demo.Diagnostics;
using Latiprimere.Demo.Hosting;
using Latiprimere.Demo.Settings;
using Latiprimere.Demo.Tests.Fixtures;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Latiprimere.Demo.Tests.Diagnostics;

public sealed class LogCollectorTests
{
	[Fact]
	public void GivenTheDemosLoggingWhenLatiprimereAndOthersLogThenCollectsDebugAndUpForLatiprimereAndWarningAndUpForTheRest()
	{
		// Arrange: the demo's own host, with its logging's filters
		using TemporaryDirectory folder = new TemporaryDirectory();
		using IHost host = DemoHost.Create(new DemoPaths(folder.FullPath));
		ILoggerFactory factory = host.Services.GetRequiredService<ILoggerFactory>();
		LogCollector collector = host.Services.GetRequiredService<LogCollector>();
		ILogger library = factory.CreateLogger("Latiprimere.Ipp.IppPrintSystem");
		ILogger demo = factory.CreateLogger("Latiprimere.Demo.Settings.CurrentSettings");
		ILogger other = factory.CreateLogger("Microsoft.Hosting.Lifetime");

		// Act
		LogCollectorTests.Write(library, LogLevel.Debug, "library debug");
		LogCollectorTests.Write(demo, LogLevel.Information, "demo information");
		LogCollectorTests.Write(other, LogLevel.Information, "other information");
		LogCollectorTests.Write(other, LogLevel.Warning, "other warning");

		// Assert
		IReadOnlyList<LogEntry> entries = collector.Entries.ReadAfter(0).Entries;

		Assert.Equal(["library debug", "demo information", "other warning"], entries.Select(entry => entry.Message));
		Assert.Equal(LogLevel.Debug, entries[0].Level);
		Assert.Equal("Latiprimere.Ipp.IppPrintSystem", entries[0].Category);
	}

	[Fact]
	public void GivenAnEntryWithAnExceptionWhenLoggedThenKeepsItsTypeAndMessage()
	{
		// Arrange
		LogCollector collector = new LogCollector();
		ILogger logger = collector.CreateLogger("Latiprimere.Test");

		// Act
		LogCollectorTests.Write(logger, LogLevel.Warning, "Looked up ipp:gone", new PrinterNotFoundException("The printer has gone."));

		// Assert
		LogEntry entry = Assert.Single(collector.Entries.ReadAfter(0).Entries);

		Assert.Equal("Looked up ipp:gone", entry.Message);
		Assert.Equal(typeof(PrinterNotFoundException).FullName, entry.ExceptionType);
		Assert.Equal("The printer has gone.", entry.ExceptionMessage);
		Assert.Contains("Latiprimere.PrinterNotFoundException: The printer has gone.", entry.ToText(), StringComparison.Ordinal);
	}

	private static void Write(ILogger logger, LogLevel level, string message, Exception? exception = null)
	{
		// As a LoggerMessage method logs: the message already formatted
		logger.Log(level, new EventId(1), message, exception, (state, _) => state);
	}
}
