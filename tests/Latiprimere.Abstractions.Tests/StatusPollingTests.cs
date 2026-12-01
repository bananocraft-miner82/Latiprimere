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

	[Fact]
	public void GivenAStatusWhoseOnlyChangeIsASuppliesLevelWhenComparedThenItHasChanged()
	{
		// Arrange
		PrinterStatus previous = StatusPollingTests.CreateStatus(new PrinterSupply { Name = "Black", Type = "toner", Level = 41 });
		PrinterStatus current = StatusPollingTests.CreateStatus(new PrinterSupply { Name = "Black", Type = "toner", Level = 40 });

		// Act
		bool hasChanged = StatusPolling.HasChanged(previous, current);

		// Assert
		Assert.True(hasChanged);
	}

	[Fact]
	public void GivenAStatusWithTheSameSuppliesReadAgainWhenComparedThenItHasNotChanged()
	{
		// Arrange — new lists of colours each read
		PrinterStatus previous = StatusPollingTests.CreateStatus(new PrinterSupply { Name = "Color", Type = "ink", Level = 80, Colors = ["#00FFFF", "#FF00FF"] });
		PrinterStatus current = StatusPollingTests.CreateStatus(new PrinterSupply { Name = "Color", Type = "ink", Level = 80, Colors = ["#00FFFF", "#FF00FF"] });

		// Act
		bool hasChanged = StatusPolling.HasChanged(previous, current);

		// Assert
		Assert.False(hasChanged);
	}

	/// <summary>
	/// Creates an idle printer's status with one supply.
	/// </summary>
	/// <param name="supply">The supply.</param>
	/// <returns>The status.</returns>
	private static PrinterStatus CreateStatus(PrinterSupply supply)
	{
		return new PrinterStatus { PrinterId = "ipp:office", State = PrinterState.Idle, Supplies = [supply], Timestamp = DateTimeOffset.UtcNow };
	}
}
