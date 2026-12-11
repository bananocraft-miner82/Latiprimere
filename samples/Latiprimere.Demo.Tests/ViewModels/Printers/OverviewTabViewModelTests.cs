using Latiprimere.Demo.Tests.Builders;
using Latiprimere.Demo.Tests.Fakes;
using Latiprimere.Demo.ViewModels.Printers;
using Xunit;

namespace Latiprimere.Demo.Tests.ViewModels.Printers;

public sealed class OverviewTabViewModelTests
{
	private static readonly Uri WebPage = new Uri("http://printer.local/");
	private static readonly Uri SuppliesPage = new Uri("http://printer.local/supplies");

	[Fact]
	public async Task GivenDetailsWhenOpenedThenShowsTheirPagesFirmwareAndIdentifyActions()
	{
		// Arrange
		FakePrinter printer = OverviewTabViewModelTests.PrinterWithDetails();
		using OverviewTabViewModel tab = new OverviewTabViewModel(printer, TestPrinters.ViewServices(new FakeViewServices()));

		// Act
		tab.Activate();
		await tab.ActivationTask;

		// Assert
		Assert.Equal(LoadState.Loaded, tab.DetailsState);
		Assert.Equal(OverviewTabViewModelTests.WebPage, tab.WebPage);
		Assert.Equal(OverviewTabViewModelTests.SuppliesPage, tab.SuppliesWebPage);
		Assert.Equal("1.2.3", Assert.Single(tab.Firmware).Version);
		Assert.Equal(["Shows a message", "Makes a sound"], tab.IdentifyActions);
		Assert.False(tab.HasNoDetails);
		Assert.Equal("CUPS", tab.PrintSystemName);
	}

	[Fact]
	public async Task GivenThreeIconsWhenOpenedThenFetchesTheMiddleOne()
	{
		// Arrange
		FakePrinter printer = OverviewTabViewModelTests.PrinterWithDetails();
		FakeViewServices services = new FakeViewServices { Icon = [1, 2, 3] };
		using OverviewTabViewModel tab = new OverviewTabViewModel(printer, TestPrinters.ViewServices(services));

		// Act
		tab.Activate();
		await tab.ActivationTask;

		// Assert
		Assert.Equal(new Uri("http://printer.local/icon-128.png"), Assert.Single(services.IconsLoaded));
		Assert.Equal([1, 2, 3], tab.Icon);
	}

	[Fact]
	public async Task GivenNoDetailsWhenOpenedThenSaysSo()
	{
		// Arrange
		FakePrinter printer = TestPrinters.Printer("office");
		using OverviewTabViewModel tab = new OverviewTabViewModel(printer, TestPrinters.ViewServices(new FakeViewServices()));

		// Act
		tab.Activate();
		await tab.ActivationTask;

		// Assert
		Assert.True(tab.HasNoDetails);
		Assert.False(tab.IdentifyCommand.CanExecute(null));
	}

	[Fact]
	public async Task GivenDetailsThatFailWhenOpenedThenShowsTheFailure()
	{
		// Arrange
		FakePrinter printer = TestPrinters.Printer("office");
		using OverviewTabViewModel tab = new OverviewTabViewModel(printer, TestPrinters.ViewServices(new FakeViewServices()));

		printer.Failure = new PrintException("The printer didn't answer.");

		// Act
		tab.Activate();
		await tab.ActivationTask;

		// Assert
		Assert.Equal(LoadState.Failed, tab.DetailsState);
		Assert.Equal("The printer didn't answer.", tab.Error?.Message);
	}

	[Fact]
	public async Task GivenAMessageWhenIdentifiedThenAsksThePrinterWithIt()
	{
		// Arrange
		FakePrinter printer = OverviewTabViewModelTests.PrinterWithDetails();
		using OverviewTabViewModel tab = new OverviewTabViewModel(printer, TestPrinters.ViewServices(new FakeViewServices()));

		tab.Activate();
		await tab.ActivationTask;
		tab.IdentifyMessage = "This is Office Laser";

		// Act
		await tab.IdentifyCommand.ExecuteAsync(null);

		// Assert
		Assert.Equal(["This is Office Laser"], printer.IdentifyMessages);
		Assert.NotNull(tab.IdentifyResult);
	}

	[Fact]
	public async Task GivenNoMessageWhenIdentifiedThenAsksWithoutOne()
	{
		// Arrange
		FakePrinter printer = OverviewTabViewModelTests.PrinterWithDetails();
		using OverviewTabViewModel tab = new OverviewTabViewModel(printer, TestPrinters.ViewServices(new FakeViewServices()));

		tab.Activate();
		await tab.ActivationTask;

		// Act
		await tab.IdentifyCommand.ExecuteAsync(null);

		// Assert
		Assert.Equal([null], printer.IdentifyMessages);
	}

	[Theory]
	[InlineData(127, true)]
	[InlineData(128, false)]
	public async Task GivenAMessageOfSomeLengthWhenTypedThenIdentifyingIsAllowedOnlyWithinTheLimit(int bytes, bool allowed)
	{
		// Arrange — bytes is the message's length in UTF-8, either side of the 127-byte limit
		FakePrinter printer = OverviewTabViewModelTests.PrinterWithDetails();
		using OverviewTabViewModel tab = new OverviewTabViewModel(printer, TestPrinters.ViewServices(new FakeViewServices()));

		tab.Activate();
		await tab.ActivationTask;

		// Act
		tab.IdentifyMessage = new string('a', bytes);

		// Assert
		Assert.Equal(allowed, tab.IdentifyCommand.CanExecute(null));
		Assert.Equal(allowed, tab.IdentifyMessageError == null);
	}

	[Fact]
	public async Task GivenAWebPageWhenOpenedThenTheBrowserIsAskedToOpenIt()
	{
		// Arrange
		FakeViewServices services = new FakeViewServices();
		using OverviewTabViewModel tab = new OverviewTabViewModel(OverviewTabViewModelTests.PrinterWithDetails(), TestPrinters.ViewServices(services));

		// Act
		await tab.OpenLinkCommand.ExecuteAsync(OverviewTabViewModelTests.WebPage);

		// Assert
		Assert.Equal([OverviewTabViewModelTests.WebPage], services.LinksOpened);
	}

	[Fact]
	public async Task GivenThePrinterWhenItsIdIsCopiedThenTheClipboardHasIt()
	{
		// Arrange
		FakeViewServices services = new FakeViewServices();
		using OverviewTabViewModel tab = new OverviewTabViewModel(TestPrinters.Printer("cups:Office"), TestPrinters.ViewServices(services));

		// Act
		await tab.CopyIdCommand.ExecuteAsync(null);

		// Assert
		Assert.Equal("cups:Office", services.Copied);
	}

	private static FakePrinter PrinterWithDetails()
	{
		FakePrinter printer = TestPrinters.Printer("office");

		printer.Details = new PrinterDetails
		{
			PrinterId = "office",
			WebPage = OverviewTabViewModelTests.WebPage,
			SuppliesWebPage = OverviewTabViewModelTests.SuppliesPage,
			Icons =
			[
				new Uri("http://printer.local/icon-48.png"),
				new Uri("http://printer.local/icon-128.png"),
				new Uri("http://printer.local/icon-512.png"),
			],
			Firmware = [new PrinterFirmware { Name = "Main", Version = "1.2.3" }],
			IdentifyActions = [IdentifyAction.Display, IdentifyAction.Sound],
		};

		return printer;
	}
}
