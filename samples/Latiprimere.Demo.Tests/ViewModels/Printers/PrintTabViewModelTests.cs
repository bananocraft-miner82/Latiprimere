using System.Text;
using Latiprimere.Demo.Printing;
using Latiprimere.Demo.Tests.Builders;
using Latiprimere.Demo.Tests.Fakes;
using Latiprimere.Demo.ViewModels.Printers;
using Latiprimere.Demo.ViewModels.Printing;
using Latiprimere.Dialogs.Avalonia;
using Latiprimere.Rendering.Pdfium;
using Xunit;

namespace Latiprimere.Demo.Tests.ViewModels.Printers;

public sealed class PrintTabViewModelTests
{
	[Fact]
	public async Task GivenThePrintersCapabilitiesWhenOpenedThenBuildsTheOptionsFromThem()
	{
		// Arrange
		FakePrinter printer = PrintTabViewModelTests.Printer();
		using PrintTabViewModel tab = new PrintTabViewModel(printer, TestPrinters.ViewServices(new FakeViewServices()));

		// Act
		tab.Activate();
		await tab.ActivationTask;

		// Assert
		Assert.NotNull(tab.Options);
		Assert.Equal(["Printer default", "Monochrome"], tab.Options.ColorMode.Choices.Select(choice => choice.Label));
		Assert.True(tab.PrintTestPageCommand.CanExecute(null));
		Assert.False(tab.PrintCommand.CanExecute(null));
	}

	[Fact]
	public async Task GivenTypedTextWhenPrintedThenSubmitsItRecordsTheJobAndFollowsIt()
	{
		// Arrange
		FakePrinter printer = PrintTabViewModelTests.Printer();
		SessionJobs jobs = new SessionJobs();
		using PrintTabViewModel tab = new PrintTabViewModel(printer, TestPrinters.ViewServices(new FakeViewServices(), jobs));

		tab.Activate();
		await tab.ActivationTask;
		tab.Content.SelectedKind = tab.Content.Kinds.Single(choice => (ContentKind)choice.Value! == ContentKind.Text);
		tab.Content.UseTypedText = true;
		tab.Content.TypedText = "Hello";
		tab.Options!.Copies = 2;

		// Act
		await tab.PrintCommand.ExecuteAsync(null);

		// Assert
		SubmittedJob submitted = Assert.Single(printer.Submitted);

		Assert.Equal(DocumentFormat.Text, submitted.Format);
		Assert.Equal("Hello", Encoding.UTF8.GetString(submitted.Document));
		Assert.Equal(2, submitted.Options.Copies);
		Assert.Equal("Typed text", submitted.Options.JobName);
		Assert.Equal("1", tab.LastJob?.JobId);
		Assert.True(tab.LastJob?.IsActive);
		Assert.Equal("Typed text", Assert.Single(jobs.Jobs).ContentName);
		Assert.Null(tab.PrintError);
	}

	[Fact]
	public async Task GivenOptionsChosenWhenATestPageIsPrintedThenItHasThoseOptions()
	{
		// Arrange
		FakePrinter printer = PrintTabViewModelTests.Printer();
		using PrintTabViewModel tab = new PrintTabViewModel(printer, TestPrinters.ViewServices(new FakeViewServices()));

		tab.Activate();
		await tab.ActivationTask;
		tab.Options!.PaperSize.Selected = tab.Options.PaperSize.Choices.Single(choice => MediaSize.Letter.Equals(choice.Value));

		// Act
		await tab.PrintTestPageCommand.ExecuteAsync(null);

		// Assert
		PrintOptions options = Assert.Single(printer.TestPages);

		Assert.Equal(MediaSize.Letter, options.MediaSize);
		Assert.Equal("Test page", options.JobName);
	}

	[Fact]
	public async Task GivenOptionsThatAreWrongWhenPrintedThenSaysWhyAndSubmitsNothing()
	{
		// Arrange
		FakePrinter printer = PrintTabViewModelTests.Printer();
		using PrintTabViewModel tab = new PrintTabViewModel(printer, TestPrinters.ViewServices(new FakeViewServices()));

		tab.Activate();
		await tab.ActivationTask;
		tab.Options!.PageRangesText = "4-2";

		// Act
		await tab.PrintTestPageCommand.ExecuteAsync(null);

		// Assert
		Assert.Empty(printer.TestPages);
		Assert.Equal("Check the options", tab.PrintError?.Title);
	}

	[Fact]
	public async Task GivenAPrinterThatRefusesWhenPrintedThenExplainsWhy()
	{
		// Arrange
		FakePrinter printer = PrintTabViewModelTests.Printer();
		using PrintTabViewModel tab = new PrintTabViewModel(printer, TestPrinters.ViewServices(new FakeViewServices()));

		printer.SubmitFailure = new NotSupportedException("The printer can't apply Finishings.");
		tab.Activate();
		await tab.ActivationTask;

		// Act
		await tab.PrintTestPageCommand.ExecuteAsync(null);

		// Assert
		Assert.Equal("Not supported", tab.PrintError?.Title);
		Assert.Contains("Finishings", tab.PrintError?.Message, StringComparison.Ordinal);
		Assert.Null(tab.LastJob);
		Assert.False(tab.IsPrinting);
	}

	[Fact]
	public async Task GivenAFileGoneSinceItWasChosenWhenPrintedThenSaysItCannotBeRead()
	{
		// Arrange
		FakePrinter printer = PrintTabViewModelTests.Printer();
		using PrintTabViewModel tab = new PrintTabViewModel(printer, TestPrinters.ViewServices(new FakeViewServices()));

		tab.Activate();
		await tab.ActivationTask;
		tab.Content.SetFile(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".pdf"));

		// Act
		await tab.PrintCommand.ExecuteAsync(null);

		// Assert
		Assert.Equal("The file can't be read", tab.PrintError?.Title);
		Assert.Empty(printer.Submitted);
	}

	[Fact]
	public async Task GivenAPaperTheCapabilitiesGiveNoAreaForWhenChosenThenAsksThePrinter()
	{
		// Arrange — as for a Windows queue, whose driver answers for one size at a time
		FakePrinter printer = PrintTabViewModelTests.Printer();
		using PrintTabViewModel tab = new PrintTabViewModel(printer, TestPrinters.ViewServices(new FakeViewServices()));

		printer.PrintableAreaFor = size => new PrintableArea { Size = size, Margins = PageMargins.None, CanPrintBorderless = true };
		tab.Activate();
		await tab.ActivationTask;

		// Act
		tab.Options!.PaperSize.Selected = tab.Options.PaperSize.Choices.Single(choice => MediaSize.Letter.Equals(choice.Value));
		await tab.AreaTask;

		// Assert
		Assert.Equal(MediaSize.Letter, tab.Options.Area?.Size);
		Assert.True(tab.Options.BorderlessAllowed);
	}

	[Fact]
	public async Task GivenRawDataChosenWhenTheFormIsShownThenWarnsAndTurnsPagesOff()
	{
		// Arrange
		FakePrinter printer = PrintTabViewModelTests.Printer();
		using PrintTabViewModel tab = new PrintTabViewModel(printer, TestPrinters.ViewServices(new FakeViewServices()));

		tab.Activate();
		await tab.ActivationTask;

		// Act
		tab.Content.SelectedKind = tab.Content.Kinds.Single(choice => (ContentKind)choice.Value! == ContentKind.Raw);

		// Assert
		Assert.NotNull(tab.FormatWarning);
		Assert.False(tab.Options!.PageRangesEnabled);
	}

	[Fact]
	public async Task GivenADocumentSentAsZplWhenPrintedThenTheLabelGoesRawWithPagesOff()
	{
		// Arrange
		FakePrinter printer = PrintTabViewModelTests.Printer();
		FakePrintServices printServices = new FakePrintServices { Rasterizer = new PdfiumRasterizer() };
		using PrintTabViewModel tab = new PrintTabViewModel(printer, TestPrinters.ViewServices(new FakeViewServices(), printServices: printServices));

		tab.Activate();
		await tab.ActivationTask;
		tab.Content.SelectedKind = tab.Content.Kinds.Single(choice => (ContentKind)choice.Value! == ContentKind.Document);
		tab.Content.SelectedDocumentSource = tab.Content.DocumentSources.Single(choice => (string?)choice.Value == DocumentSamples.ShippingLabel);

		// Act
		tab.Content.SelectedDocumentOutput = tab.Content.DocumentOutputs[1];
		await tab.PrintCommand.ExecuteAsync(null);

		// Assert
		SubmittedJob job = Assert.Single(printer.Submitted);
		Assert.Null(tab.PrintError);
		Assert.False(tab.Options!.PageRangesEnabled);
		Assert.Equal(DocumentFormat.Raw, job.Format);
		Assert.Equal("^XA"u8.ToArray(), job.Document[..3]);
	}

	[Fact]
	public async Task GivenADocumentPreviewedWhenAnOptionChangesThenThePageStaysAndAnotherDocumentStartsAgain()
	{
		// Arrange
		FakePrinter printer = PrintTabViewModelTests.Printer();
		using PrintTabViewModel tab = await PrintTabViewModelTests.OpenAsync(printer);
		tab.Content.SelectedKind = tab.Content.Kinds.Single(choice => (ContentKind)choice.Value! == ContentKind.Text);
		tab.Content.UseTypedText = true;
		tab.Content.TypedText = "Hello";
		await tab.PreviewTask;
		PrintSource? first = tab.Preview.Source;

		// Act
		tab.Options!.PageRangesText = "2";
		await tab.PreviewTask;
		(PrintSource? Source, IReadOnlyList<PageRange> Pages) afterOption = (tab.Preview.Source, tab.Preview.Options.PageRanges);
		tab.Options.PageRangesText = "2-";
		tab.Options.PageRangesText = "2-1";
		await tab.PreviewTask;
		IReadOnlyList<PageRange> afterMistake = tab.Preview.Options.PageRanges;
		tab.Content.TypedText = "Hello again";
		tab.Options.PageRangesText = string.Empty;
		await tab.PreviewTask;

		// Assert
		Assert.NotNull(first);
		Assert.Same(printer, tab.Preview.Printer);
		Assert.Same(first, afterOption.Source);
		Assert.Equal([new PageRange(2, 2)], afterOption.Pages);
		Assert.NotEmpty(afterMistake);
		Assert.NotNull(tab.Preview.Source);
		Assert.NotSame(first, tab.Preview.Source);
		Assert.Empty(tab.Preview.Options.PageRanges);
	}

	[Fact]
	public async Task GivenADocumentSentAsZplWhenPreviewedThenItIsShownOnItsOwnPaperRatherThanThePrinters()
	{
		// Arrange
		using PrintTabViewModel tab = await PrintTabViewModelTests.OpenAsync(PrintTabViewModelTests.Printer());
		tab.Content.SelectedKind = tab.Content.Kinds.Single(choice => (ContentKind)choice.Value! == ContentKind.Document);
		tab.Content.SelectedDocumentSource = tab.Content.DocumentSources.First(source => source.Value is string);

		// Act
		tab.Content.SelectedDocumentOutput = tab.Content.DocumentOutputs[1];
		await tab.PreviewTask;

		// Assert
		Assert.NotNull(tab.Content.RawPaper);
		Assert.Equal(tab.Content.RawPaper, tab.Preview.Options.MediaSize);
		Assert.Null(tab.Preview.Printer);
		Assert.NotNull(tab.Preview.Source);
	}

	/// <summary>
	/// Opens a printer's Print tab, with PDFium.
	/// </summary>
	/// <param name="printer">The printer.</param>
	/// <returns>The tab.</returns>
	private static async Task<PrintTabViewModel> OpenAsync(FakePrinter printer)
	{
		FakePrintServices printServices = new FakePrintServices { Rasterizer = new PdfiumRasterizer() };
		PrintTabViewModel tab = new PrintTabViewModel(printer, TestPrinters.ViewServices(new FakeViewServices(), printServices: printServices));

		tab.Activate();
		await tab.ActivationTask;

		return tab;
	}

	private static FakePrinter Printer()
	{
		FakePrinter printer = TestPrinters.Printer("office");

		printer.AppliedOptions = (PrintOptionKinds)0x7FFFF;
		printer.Capabilities = new PrinterCapabilities
		{
			MediaSizes = [MediaSize.A4, MediaSize.Letter],
			DefaultMediaSize = MediaSize.A4,
			PrintableAreas = [new PrintableArea { Size = MediaSize.A4, Margins = PageMargins.None }],
			ColorModes = [ColorMode.Monochrome],
			DocumentFormats = [DocumentFormat.Pdf],
		};

		return printer;
	}
}
