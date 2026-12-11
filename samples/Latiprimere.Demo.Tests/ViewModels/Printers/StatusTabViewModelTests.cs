using Latiprimere.Demo.Presentation;
using Latiprimere.Demo.Tests.Builders;
using Latiprimere.Demo.Tests.Fakes;
using Latiprimere.Demo.ViewModels.Printers;
using Xunit;

namespace Latiprimere.Demo.Tests.ViewModels.Printers;

public sealed class StatusTabViewModelTests
{
	[Fact]
	public async Task GivenAStatusWhenWatchedThenShowsItsStateReasonsAndSupplies()
	{
		// Arrange
		FakePrinter printer = TestPrinters.Printer("office");
		List<PrinterStatus> told = [];
		using StatusTabViewModel tab = new StatusTabViewModel(printer, told.Add);
		PrinterStatus status = TestPrinters.Status(PrinterState.Stopped, "media-empty-error", "toner-low-warning") with
		{
			StateMessage = "Load paper in tray 1",
			IsAcceptingJobs = true,
			Supplies =
			[
				new PrinterSupply { Name = "Black toner", Type = "toner", Level = 12, Colors = ["#000000"] },
				new PrinterSupply { Name = "Waste toner", Type = "waste-toner", Level = 80, IsReceptacle = true },
				new PrinterSupply { Name = "Staples", Type = "staples" },
			],
		};

		// Act
		tab.Activate();
		await printer.StatusFeed.Writer.WriteAsync(status, TestContext.Current.CancellationToken);
		await TestPrinters.WaitUntilAsync(() => tab.HasStatus);

		// Assert
		Assert.Equal("Stopped", tab.StateText);
		Assert.Equal("Load paper in tray 1", tab.MessageText);
		Assert.Equal("Yes", tab.AcceptingJobsText);
		Assert.Equal([ReasonSeverity.Error, ReasonSeverity.Warning], tab.Reasons.Select(reason => reason.Severity));
		Assert.Equal(["12% left", "80% full", "Level unknown"], tab.Supplies.Select(supply => supply.LevelText));
		Assert.Same(status, Assert.Single(told));
	}

	[Fact]
	public async Task GivenSeveralStatusesWhenWatchedThenListsThemNewestFirst()
	{
		// Arrange
		FakePrinter printer = TestPrinters.Printer("office");
		using StatusTabViewModel tab = new StatusTabViewModel(printer, _ => { });

		tab.Activate();

		// Act
		await printer.StatusFeed.Writer.WriteAsync(TestPrinters.Status(PrinterState.Idle), TestContext.Current.CancellationToken);
		await printer.StatusFeed.Writer.WriteAsync(TestPrinters.Status(PrinterState.Processing), TestContext.Current.CancellationToken);
		await TestPrinters.WaitUntilAsync(() => tab.Changes.Count == 2);

		// Assert
		Assert.Contains("Idle", tab.Changes[1].Text, StringComparison.Ordinal);
		Assert.Contains("Idle → Printing", tab.Changes[0].Text, StringComparison.Ordinal);
	}

	[Fact]
	public async Task GivenMoreStatusesThanItKeepsWhenWatchedThenKeepsTheNewest()
	{
		// Arrange
		FakePrinter printer = TestPrinters.Printer("office");
		using StatusTabViewModel tab = new StatusTabViewModel(printer, _ => { });

		tab.Activate();

		// Act
		for (int index = 0; index < StatusTabViewModel.MaxChanges + 5; index++)
		{
			PrinterState state = index % 2 == 0 ? PrinterState.Idle : PrinterState.Processing;

			await printer.StatusFeed.Writer.WriteAsync(TestPrinters.Status(state), TestContext.Current.CancellationToken);
		}

		await TestPrinters.WaitUntilAsync(() => printer.StatusFeed.Reader.Count == 0 && tab.Changes.Count == StatusTabViewModel.MaxChanges);

		// Assert
		Assert.Equal(StatusTabViewModel.MaxChanges, tab.Changes.Count);
	}

	[Fact]
	public async Task GivenAnOpenTabWhenClosedThenStopsFollowingThePrinter()
	{
		// Arrange
		FakePrinter printer = TestPrinters.Printer("office");
		using StatusTabViewModel tab = new StatusTabViewModel(printer, _ => { });

		tab.Activate();
		await TestPrinters.WaitUntilAsync(() => printer.WatchCount == 1);

		// Act
		tab.Deactivate();
		await tab.ActivationTask;

		// Assert
		Assert.True(printer.WatchEnded);
		Assert.Null(tab.Error);
	}

	[Fact]
	public async Task GivenAWatchThatFailsWhenOpenedThenShowsTheFailure()
	{
		// Arrange
		FakePrinter printer = TestPrinters.Printer("office");
		using StatusTabViewModel tab = new StatusTabViewModel(printer, _ => { });

		printer.Failure = new PrintException("The print system failed.");

		// Act
		tab.Activate();
		await tab.ActivationTask;

		// Assert
		Assert.Equal("The print system failed.", tab.Error?.Message);
	}

	[Fact]
	public void GivenReasonsAddedAndRemovedWhenDescribedThenNamesEach()
	{
		// Arrange
		PrinterStatus before = TestPrinters.Status(PrinterState.Idle, "toner-low-warning");
		PrinterStatus after = TestPrinters.Status(PrinterState.Idle, "media-empty-error");

		// Act
		string change = StatusTabViewModel.DescribeChange(before, after);

		// Assert
		Assert.Equal("+ media-empty-error; − toner-low-warning", change);
	}

	[Fact]
	public void GivenOnlySuppliesChangedWhenDescribedThenSaysSo()
	{
		// Arrange
		PrinterStatus before = TestPrinters.Status(PrinterState.Idle) with { Supplies = [new PrinterSupply { Name = "Ink", Type = "ink", Level = 50 }] };
		PrinterStatus after = before with { Supplies = [new PrinterSupply { Name = "Ink", Type = "ink", Level = 49 }] };

		// Act
		string change = StatusTabViewModel.DescribeChange(before, after);

		// Assert
		Assert.Equal("Supply levels changed", change);
	}
}
