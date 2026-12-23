using Latiprimere.Abstractions.Tests.Fakes;
using Xunit;

namespace Latiprimere.Abstractions.Tests;

public sealed class StatusPollingTests
{
	[Theory]
	[InlineData(nameof(PrintJobStatus.ImpressionsCompleted))]
	[InlineData(nameof(PrintJobStatus.SheetsCompleted))]
	[InlineData(nameof(PrintJobStatus.ColorImpressionsCompleted))]
	[InlineData(nameof(PrintJobStatus.MonochromeImpressionsCompleted))]
	public void GivenAJobStatusWhoseOnlyChangeIsACountWhenComparedThenItHasChanged(string count)
	{
		// Arrange — what a job used, reported as it grows (ADR 0084) (provided by InlineData above)
		PrintJobStatus previous = new PrintJobStatus { JobId = "1", State = PrintJobState.Processing, Timestamp = DateTimeOffset.UnixEpoch };
		PrintJobStatus current = count switch
		{
			nameof(PrintJobStatus.ImpressionsCompleted)      => previous with { ImpressionsCompleted = 2 },
			nameof(PrintJobStatus.SheetsCompleted)           => previous with { SheetsCompleted = 1 },
			nameof(PrintJobStatus.ColorImpressionsCompleted) => previous with { ColorImpressionsCompleted = 1 },
			_                                                => previous with { MonochromeImpressionsCompleted = 1 },
		};

		// Act
		bool hasChanged = StatusPolling.HasChanged(previous, current with { Timestamp = DateTimeOffset.UnixEpoch.AddSeconds(1) });

		// Assert
		Assert.True(hasChanged);
		Assert.False(StatusPolling.HasChanged(previous, previous with { Timestamp = DateTimeOffset.UnixEpoch.AddSeconds(1) }));
	}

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
