using Xunit;

namespace Latiprimere.Common.Tests.Status;

/// <summary>
/// A status watch reports a status only when something in it other than its timestamp has changed, for jobs and for
/// printers, on every print system.
/// </summary>
public sealed class StatusChangesTests
{
	[Theory]
	[InlineData(nameof(PrintJobStatus.State))]
	[InlineData(nameof(PrintJobStatus.IsEndUnknown))]
	[InlineData(nameof(PrintJobStatus.StateMessage))]
	[InlineData(nameof(PrintJobStatus.StateReasons))]
	[InlineData(nameof(PrintJobStatus.PagesCompleted))]
	[InlineData(nameof(PrintJobStatus.ImpressionsCompleted))]
	[InlineData(nameof(PrintJobStatus.SheetsCompleted))]
	[InlineData(nameof(PrintJobStatus.ColorImpressionsCompleted))]
	[InlineData(nameof(PrintJobStatus.MonochromeImpressionsCompleted))]
	public void GivenAJobStatusWhoseOnlyChangeIsOneThingWhenComparedThenItHasChanged(string property)
	{
		// Arrange — the counts among them, reported as they grow (ADR 0084) (provided by InlineData above)
		PrintJobStatus previous = StatusChangesTests.CreateJobStatus();
		PrintJobStatus current = property switch
		{
			nameof(PrintJobStatus.State)                     => previous with { State = PrintJobState.Completed },
			nameof(PrintJobStatus.IsEndUnknown)              => previous with { IsEndUnknown = true },
			nameof(PrintJobStatus.StateMessage)              => previous with { StateMessage = "Printing page 2" },
			nameof(PrintJobStatus.StateReasons)              => previous with { StateReasons = ["job-printing"] },
			nameof(PrintJobStatus.PagesCompleted)            => previous with { PagesCompleted = 2 },
			nameof(PrintJobStatus.ImpressionsCompleted)      => previous with { ImpressionsCompleted = 2 },
			nameof(PrintJobStatus.SheetsCompleted)           => previous with { SheetsCompleted = 1 },
			nameof(PrintJobStatus.ColorImpressionsCompleted) => previous with { ColorImpressionsCompleted = 1 },
			_                                                => previous with { MonochromeImpressionsCompleted = 1 }
		};

		// Act
		bool hasChanged = StatusChanges.HasChanged(previous, current with { Timestamp = DateTimeOffset.UnixEpoch.AddSeconds(1) });

		// Assert
		Assert.True(hasChanged);
	}

	[Fact]
	public void GivenAJobStatusWhoseOnlyChangeIsItsTimestampWhenComparedThenItHasNotChanged()
	{
		// Arrange — read again, with new lists of reasons
		PrintJobStatus previous = StatusChangesTests.CreateJobStatus() with { StateReasons = ["job-printing"] };
		PrintJobStatus current = previous with { StateReasons = ["job-printing"], Timestamp = DateTimeOffset.UnixEpoch.AddSeconds(1) };

		// Act
		bool hasChanged = StatusChanges.HasChanged(previous, current);

		// Assert
		Assert.False(hasChanged);
	}

	[Fact]
	public void GivenNoStatusBeforeWhenAJobStatusIsComparedThenItHasChanged()
	{
		// Arrange — the first read is always reported
		PrintJobStatus current = StatusChangesTests.CreateJobStatus();

		// Act
		bool hasChanged = StatusChanges.HasChanged(null, current);

		// Assert
		Assert.True(hasChanged);
	}

	[Theory]
	[InlineData(nameof(PrinterStatus.State))]
	[InlineData(nameof(PrinterStatus.StateMessage))]
	[InlineData(nameof(PrinterStatus.StateReasons))]
	[InlineData(nameof(PrinterStatus.IsAcceptingJobs))]
	[InlineData(nameof(PrinterStatus.Supplies))]
	public void GivenAPrinterStatusWhoseOnlyChangeIsOneThingWhenComparedThenItHasChanged(string property)
	{
		// Arrange — a supply's level among them (provided by InlineData above)
		PrinterStatus previous = StatusChangesTests.CreatePrinterStatus(new PrinterSupply { Name = "Black", Type = "toner", Level = 41 });
		PrinterStatus current = property switch
		{
			nameof(PrinterStatus.State)           => previous with { State = PrinterState.Processing },
			nameof(PrinterStatus.StateMessage)    => previous with { StateMessage = "Warming up" },
			nameof(PrinterStatus.StateReasons)    => previous with { StateReasons = ["toner-low-warning"] },
			nameof(PrinterStatus.IsAcceptingJobs) => previous with { IsAcceptingJobs = false },
			_                                     => StatusChangesTests.CreatePrinterStatus(new PrinterSupply { Name = "Black", Type = "toner", Level = 40 })
		};

		// Act
		bool hasChanged = StatusChanges.HasChanged(previous, current);

		// Assert
		Assert.True(hasChanged);
	}

	[Fact]
	public void GivenAPrinterStatusWithTheSameSuppliesReadAgainWhenComparedThenItHasNotChanged()
	{
		// Arrange — new lists of colours each read
		PrinterStatus previous = StatusChangesTests.CreatePrinterStatus(new PrinterSupply { Name = "Color", Type = "ink", Level = 80, Colors = ["#00FFFF", "#FF00FF"] });
		PrinterStatus current = StatusChangesTests.CreatePrinterStatus(new PrinterSupply { Name = "Color", Type = "ink", Level = 80, Colors = ["#00FFFF", "#FF00FF"] });

		// Act
		bool hasChanged = StatusChanges.HasChanged(previous, current);

		// Assert
		Assert.False(hasChanged);
	}

	[Fact]
	public void GivenNoStatusBeforeWhenAPrinterStatusIsComparedThenItHasChanged()
	{
		// Arrange
		PrinterStatus current = StatusChangesTests.CreatePrinterStatus(new PrinterSupply { Name = "Black", Type = "toner", Level = 41 });

		// Act
		bool hasChanged = StatusChanges.HasChanged(null, current);

		// Assert
		Assert.True(hasChanged);
	}

	/// <summary>
	/// Creates a printing job's status.
	/// </summary>
	/// <returns>The status.</returns>
	private static PrintJobStatus CreateJobStatus()
	{
		return new PrintJobStatus { JobId = "1", State = PrintJobState.Processing, Timestamp = DateTimeOffset.UnixEpoch };
	}

	/// <summary>
	/// Creates an idle printer's status with one supply.
	/// </summary>
	/// <param name="supply">The supply.</param>
	/// <returns>The status.</returns>
	private static PrinterStatus CreatePrinterStatus(PrinterSupply supply)
	{
		return new PrinterStatus { PrinterId = "ipp:office", State = PrinterState.Idle, IsAcceptingJobs = true, Supplies = [supply], Timestamp = DateTimeOffset.UnixEpoch };
	}
}
