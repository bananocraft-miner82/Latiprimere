using Latiprimere.Demo.Tests.Builders;
using Latiprimere.Demo.Tests.Fakes;
using Latiprimere.Demo.ViewModels.Printers;
using Xunit;

namespace Latiprimere.Demo.Tests.ViewModels.Printers;

public sealed class PrinterDetailViewModelTests
{
	[Fact]
	public async Task GivenAPrinterWhenOpenedThenReadsItsStatusIntoTheHeaderAndTheList()
	{
		// Arrange
		FakePrinter printer = TestPrinters.Printer("office");
		PrinterItemViewModel item = new PrinterItemViewModel(printer.Info);

		printer.Status = TestPrinters.Status(PrinterState.Stopped) with { IsAcceptingJobs = false };

		using PrinterDetailViewModel detail = new PrinterDetailViewModel(item, printer, TestPrinters.ViewServices(new FakeViewServices()));

		// Act
		detail.Activate();
		await detail.ActivationTask;

		// Assert
		Assert.Equal(PrinterState.Stopped, detail.State);
		Assert.Equal(PrinterState.Stopped, item.State);
		Assert.Equal("No", detail.AcceptingJobsText);
		Assert.IsType<OverviewTabViewModel>(detail.SelectedTab);
		Assert.True(detail.SelectedTab.IsActive);
	}

	[Fact]
	public async Task GivenTheStatusTabOpenWhenAStatusArrivesThenTheHeaderAndTheListFollowIt()
	{
		// Arrange
		FakePrinter printer = TestPrinters.Printer("office");
		PrinterItemViewModel item = new PrinterItemViewModel(printer.Info);
		using PrinterDetailViewModel detail = new PrinterDetailViewModel(item, printer, TestPrinters.ViewServices(new FakeViewServices()));

		detail.Activate();
		await detail.ActivationTask;
		detail.SelectedTab = detail.Tabs[1];

		// Act
		await printer.StatusFeed.Writer.WriteAsync(TestPrinters.Status(PrinterState.Processing), TestContext.Current.CancellationToken);
		await TestPrinters.WaitUntilAsync(() => item.State == PrinterState.Processing);

		// Assert
		Assert.Equal(PrinterState.Processing, detail.State);
		Assert.Equal("Printing", detail.StateText);
	}

	[Fact]
	public async Task GivenATabOpenWhenAnotherIsChosenThenTheFirstCloses()
	{
		// Arrange
		FakePrinter printer = TestPrinters.Printer("office");
		using PrinterDetailViewModel detail = new PrinterDetailViewModel(new PrinterItemViewModel(printer.Info), printer, TestPrinters.ViewServices(new FakeViewServices()));

		detail.Activate();
		await detail.ActivationTask;

		// Act
		detail.SelectedTab = detail.Tabs[2];

		// Assert
		Assert.False(detail.Tabs[0].IsActive);
		Assert.True(detail.Tabs[2].IsActive);
	}

	[Fact]
	public async Task GivenAnOpenPrinterWhenClosedThenItsTabCloses()
	{
		// Arrange
		FakePrinter printer = TestPrinters.Printer("office");
		using PrinterDetailViewModel detail = new PrinterDetailViewModel(new PrinterItemViewModel(printer.Info), printer, TestPrinters.ViewServices(new FakeViewServices()));

		detail.Activate();
		await detail.ActivationTask;

		// Act
		detail.Deactivate();

		// Assert
		Assert.All(detail.Tabs, tab => Assert.False(tab.IsActive));
	}

	[Fact]
	public async Task GivenAPrinterThatCannotSayItsStatusWhenOpenedThenKeepsTheListedState()
	{
		// Arrange
		FakePrinter printer = TestPrinters.Printer("office");
		using PrinterDetailViewModel detail = new PrinterDetailViewModel(new PrinterItemViewModel(printer.Info), printer, TestPrinters.ViewServices(new FakeViewServices()));

		printer.Failure = new PrintException("The printer is off.");

		// Act
		detail.Activate();
		await detail.ActivationTask;

		// Assert
		Assert.Equal(PrinterState.Idle, detail.State);
		Assert.Null(detail.Error);
	}
}
