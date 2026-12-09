using Latiprimere.Demo.Tests.Builders;
using Latiprimere.Demo.Tests.Fakes;
using Latiprimere.Demo.ViewModels.Printers;
using Xunit;

namespace Latiprimere.Demo.Tests.ViewModels.Printers;

public sealed class CapabilitiesTabViewModelTests
{
	private static readonly PageMargins FiveMillimetres = new PageMargins
	{
		TopMillimeters = 5,
		RightMillimeters = 5,
		BottomMillimeters = 5,
		LeftMillimeters = 5,
	};

	[Fact]
	public async Task GivenCapabilitiesWhenOpenedThenListsThemWithTheDefaultsMarked()
	{
		// Arrange
		FakePrinter printer = TestPrinters.Printer("office");

		printer.Capabilities = new PrinterCapabilities
		{
			ColorModes = [ColorMode.Monochrome, ColorMode.Color],
			DefaultColorMode = ColorMode.Color,
			DocumentFormats = [DocumentFormat.Pdf, DocumentFormat.Jpeg],
			MaxCopies = 99,
			SupportsPageRanges = true,
			SupportsHoldingJobs = true,
			SupportsJobPriority = false,
		};

		using CapabilitiesTabViewModel tab = new CapabilitiesTabViewModel(printer, new FakeViewServices());

		// Act
		tab.Activate();
		await tab.ActivationTask;

		// Assert
		Assert.Equal(LoadState.Loaded, tab.CapabilitiesState);
		Assert.Equal(["Monochrome", "Colour (default)"], tab.Lists.Single(list => list.Title == "Colour").Items);
		Assert.Equal(["PDF", "JPEG"], tab.Lists.Single(list => list.Title == "Document formats").Items);
		Assert.Equal("99", tab.MaxCopiesText);
		Assert.Equal("Yes", tab.PageRangesText);
		Assert.Equal("Yes", tab.HoldingText);
		Assert.Equal("No", tab.PriorityText);
		Assert.Equal("Not reported", tab.RestartingText);
	}

	[Fact]
	public async Task GivenNothingReportedWhenOpenedThenEveryListSaysSo()
	{
		// Arrange
		using CapabilitiesTabViewModel tab = new CapabilitiesTabViewModel(TestPrinters.Printer("office"), new FakeViewServices());

		// Act
		tab.Activate();
		await tab.ActivationTask;

		// Assert
		Assert.All(tab.Lists, list => Assert.False(list.IsReported));
		Assert.Empty(tab.PaperSizes);
		Assert.Null(tab.SelectedPaperSize);
		Assert.Equal("Not reported", tab.MaxCopiesText);
	}

	[Fact]
	public async Task GivenPaperSizesWhenOpenedThenChoosesTheDefaultWithItsPrintableArea()
	{
		// Arrange
		FakePrinter printer = TestPrinters.Printer("office");

		printer.Capabilities = new PrinterCapabilities
		{
			MediaSizes = [MediaSize.Letter, MediaSize.A4],
			DefaultMediaSize = MediaSize.A4,
			PrintableAreas = [new PrintableArea { Size = MediaSize.A4, Margins = CapabilitiesTabViewModelTests.FiveMillimetres, CanPrintBorderless = true }],
		};

		using CapabilitiesTabViewModel tab = new CapabilitiesTabViewModel(printer, new FakeViewServices());

		// Act
		tab.Activate();
		await tab.ActivationTask;

		// Assert
		Assert.Equal(MediaSize.A4, tab.SelectedPaperSize?.Size);
		Assert.Equal(CapabilitiesTabViewModelTests.FiveMillimetres, tab.SelectedPaperSize?.Margins);
		Assert.Equal("Yes", tab.SelectedPaperSize?.BorderlessText);
		Assert.Equal("Not reported", tab.PaperSizes[0].MarginsText);
	}

	[Fact]
	public async Task GivenCapabilitiesWithoutPrintableAreasWhenASizeIsChosenThenAsksThePrinterForIt()
	{
		// Arrange — as a Windows queue's capabilities list no printable areas, and its driver answers for one size
		FakePrinter printer = TestPrinters.Printer("windows:Office", "Windows");
		List<MediaSize> asked = [];

		printer.Capabilities = new PrinterCapabilities { MediaSizes = [MediaSize.A4, MediaSize.Letter], DefaultMediaSize = MediaSize.A4 };
		printer.PrintableAreaFor = size =>
		{
			asked.Add(size);

			return new PrintableArea { Size = size, Margins = CapabilitiesTabViewModelTests.FiveMillimetres };
		};

		using CapabilitiesTabViewModel tab = new CapabilitiesTabViewModel(printer, new FakeViewServices());

		tab.Activate();
		await tab.ActivationTask;
		await tab.PrintableAreaTask;

		// Act
		tab.SelectedPaperSize = tab.PaperSizes[1];
		await tab.PrintableAreaTask;
		tab.SelectedPaperSize = tab.PaperSizes[0];
		await tab.PrintableAreaTask;

		// Assert: each size asked for once, and shown in its row
		Assert.Equal([MediaSize.A4, MediaSize.Letter], asked);
		Assert.All(tab.PaperSizes, row => Assert.Equal(CapabilitiesTabViewModelTests.FiveMillimetres, row.Margins));
	}

	[Fact]
	public async Task GivenAPrintSystemWhenOpenedThenTicksTheSettingsItApplies()
	{
		// Arrange
		FakePrinter printer = TestPrinters.Printer("office");

		printer.AppliedOptions = PrintOptionKinds.Copies | PrintOptionKinds.Borderless;

		using CapabilitiesTabViewModel tab = new CapabilitiesTabViewModel(printer, new FakeViewServices());

		// Act
		tab.Activate();
		await tab.ActivationTask;

		// Assert
		Assert.Equal(["Copies", "Borderless"], tab.AppliedOptions.Where(option => option.IsApplied).Select(option => option.Name));
		Assert.DoesNotContain(tab.AppliedOptions, option => option.Name == nameof(PrintOptionKinds.None));
	}

	[Theory]
	[InlineData("100 x 150", 100, 150)]
	[InlineData("101.6×152.4mm", 101.6, 152.4)]
	[InlineData("iso_a5_148x210mm", 148, 210)]
	public void GivenASizeTypedWhenParsedThenGivesIt(string text, double width, double height)
	{
		// Arrange — text is a custom size in millimetres, or a PWG name

		// Act
		MediaSize? size = CapabilitiesTabViewModel.ParseSize(text);

		// Assert
		Assert.NotNull(size);
		Assert.Equal(width, size.WidthMillimeters, 1);
		Assert.Equal(height, size.HeightMillimeters, 1);
	}

	[Theory]
	[InlineData("")]
	[InlineData("a4")]
	[InlineData("0 x 100")]
	public void GivenSomethingThatIsNotASizeWhenParsedThenGivesNone(string text)
	{
		// Arrange — text is empty, not a PWG name, or a size of zero

		// Act
		MediaSize? size = CapabilitiesTabViewModel.ParseSize(text);

		// Assert
		Assert.Null(size);
	}

	[Fact]
	public async Task GivenACustomSizeWhenCheckedThenSaysWhichRangesTakeItAndWhereItPrints()
	{
		// Arrange
		FakePrinter printer = TestPrinters.Printer("labels");

		printer.Capabilities = new PrinterCapabilities
		{
			CustomMediaSizes =
			[
				new MediaSizeRange { MinWidthMillimeters = 50, MaxWidthMillimeters = 110, MinHeightMillimeters = 20, MaxHeightMillimeters = 500 },
				new MediaSizeRange { MinWidthMillimeters = 200, MaxWidthMillimeters = 300, MinHeightMillimeters = 200, MaxHeightMillimeters = 400 },
			],
		};
		printer.PrintableAreaFor = size => new PrintableArea { Size = size, Margins = CapabilitiesTabViewModelTests.FiveMillimetres };

		using CapabilitiesTabViewModel tab = new CapabilitiesTabViewModel(printer, new FakeViewServices());

		tab.Activate();
		await tab.ActivationTask;
		tab.SizeToCheck = "100 x 150";

		// Act
		await tab.CheckSizeCommand.ExecuteAsync(null);

		// Assert
		Assert.Contains("1 of the printer's 2 custom ranges take it.", tab.SizeCheckResult, StringComparison.Ordinal);
		Assert.Contains("Borderless: No", tab.SizeCheckResult, StringComparison.Ordinal);
	}

	[Fact]
	public async Task GivenAWindowsQueueWhenItsPrintCapabilitiesAreShownThenGivesTheDriversDocument()
	{
		// Arrange
		FakeWindowsPrinter printer = new FakeWindowsPrinter(TestPrinters.Info("windows:Office", "Windows"));
		FakeViewServices services = new FakeViewServices();
		using CapabilitiesTabViewModel tab = new CapabilitiesTabViewModel(printer, services);

		tab.Activate();
		await tab.ActivationTask;

		// Act
		await tab.LoadPrintCapabilitiesCommand.ExecuteAsync(null);
		await tab.CopyWindowsXmlCommand.ExecuteAsync(null);

		// Assert
		Assert.True(tab.IsWindows);
		Assert.Equal("windows:Office", tab.QueueName);
		Assert.Equal("<psf:PrintCapabilities />", tab.WindowsXml);
		Assert.Equal("<psf:PrintCapabilities />", services.Copied);
	}

	[Fact]
	public void GivenAPrinterThatIsNotAWindowsQueueWhenShownThenHasNoWindowsSection()
	{
		// Arrange
		FakePrinter printer = TestPrinters.Printer("cups:Office");

		// Act
		using CapabilitiesTabViewModel tab = new CapabilitiesTabViewModel(printer, new FakeViewServices());

		// Assert
		Assert.False(tab.IsWindows);
		Assert.Null(tab.QueueName);
	}
}
