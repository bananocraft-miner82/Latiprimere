using Latiprimere.Abstractions.Tests.Fakes;
using Xunit;

namespace Latiprimere.Abstractions.Tests;

public sealed class StatusPollingTests
{
	[Fact]
	public async Task GivenAPrinterThatCantBeReadWhenWatchedThenItsUnknownStatusIsStampedByTheClockGiven()
	{
		// Arrange
		DateTimeOffset now = new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);
		FixedTimeProvider clock = new FixedTimeProvider(now);
		UnreachablePrinter printer = new UnreachablePrinter();
		PrinterStatus? first = null;

		// Act
		await foreach (PrinterStatus status in StatusPolling.WatchPrinterAsync(printer, TimeSpan.FromMilliseconds(1), clock, TestContext.Current.CancellationToken))
		{
			first = status;

			break;
		}

		// Assert
		Assert.NotNull(first);
		Assert.Equal((PrinterState.Unknown, "The printer didn't answer.", now), (first.State, first.StateMessage, first.Timestamp));
	}
}
