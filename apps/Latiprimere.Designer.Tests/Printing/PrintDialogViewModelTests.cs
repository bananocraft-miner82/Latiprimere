using Latiprimere.Designer.Printing;
using Latiprimere.Designer.Tests.Fakes;
using Xunit;

namespace Latiprimere.Designer.Tests.Printing;

/// <summary>
/// The print dialog (ADR 0081, D11): the printers found, the paper of the one chosen, the copies and pages checked,
/// and the job sent, or why it wasn't.
/// </summary>
public sealed class PrintDialogViewModelTests
{
	/// <summary>A PDF to send; its bytes aren't read.</summary>
	private static readonly byte[] Pdf = [0x25, 0x50, 0x44, 0x46];

	/// <summary>
	/// Pages are read as ranges in order, and anything else is refused.
	/// </summary>
	/// <param name="text">What the user typed.</param>
	/// <param name="expected">The ranges, as first-last pairs joined by commas, or <see langword="null"/> if refused.</param>
	[Theory]
	[InlineData("", "")]
	[InlineData("  ", "")]
	[InlineData("3", "3-3")]
	[InlineData("1-3, 5", "1-3,5-5")]
	[InlineData(" 2 - 4 ,7-9", "2-4,7-9")]
	[InlineData("0", null)]
	[InlineData("3-1", null)]
	[InlineData("5, 2", null)]
	[InlineData("1-3, 3", null)]
	[InlineData("1-2-3", null)]
	[InlineData("a", null)]
	[InlineData("-2", null)]
	[InlineData("+2", null)]
	public void GivenPagesTypedWhenReadThenTheyAreRangesInOrderOrRefused(string text, string? expected)
	{
		// Act
		IReadOnlyList<PageRange>? ranges = PrintDialogViewModel.ParsePages(text);

		// Assert
		Assert.Equal(expected, ranges is null ? null : string.Join(',', ranges.Select(range => range.First + "-" + range.Last)));
	}

	[Fact]
	public async Task GivenPrintersWhenLoadedThenTheFirstIsChosenWithThePaperTheDocumentWasDesignedOn()
	{
		// Arrange
		FakePrinting printing = new FakePrinting();
		printing.Printers.AddRange([FakePrinting.Printer("Office"), FakePrinting.Printer("Labels")]);
		printing.Paper["Office"] = [MediaSize.Letter, MediaSize.A4, MediaSize.A5];
		PrintDialogViewModel dialog = new PrintDialogViewModel(printing, PrintDialogViewModelTests.Pdf, MediaSize.A4, "Slip");

		// Act
		await dialog.LoadAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(["Office", "Labels"], dialog.Printers.Select(printer => printer.Id));
		Assert.Equal("Office", dialog.SelectedPrinter?.Id);
		Assert.Equal(3, dialog.Papers.Count);
		Assert.Equal(MediaSize.A4.Name, dialog.SelectedPaper?.Name);
		Assert.Null(dialog.Error);
		Assert.True(dialog.PrintCommand.CanExecute(null));
	}

	[Fact]
	public async Task GivenNoPrintersWhenLoadedThenItSaysSoAndCantPrint()
	{
		// Arrange
		PrintDialogViewModel dialog = new PrintDialogViewModel(new FakePrinting(), PrintDialogViewModelTests.Pdf, MediaSize.A4, "Slip");

		// Act
		await dialog.LoadAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.NotNull(dialog.Error);
		Assert.Null(dialog.SelectedPrinter);
		Assert.False(dialog.PrintCommand.CanExecute(null));
	}

	[Fact]
	public async Task GivenAnotherPrinterChosenWhenItsPaperIsReadThenItsOwnIsOfferedAndTheFirstChosenIfNoneMatches()
	{
		// Arrange
		FakePrinting printing = new FakePrinting();
		printing.Printers.AddRange([FakePrinting.Printer("Office"), FakePrinting.Printer("Labels")]);
		printing.Paper["Office"] = [MediaSize.A4];
		printing.Paper["Labels"] = [MediaSize.Photo4x6, MediaSize.Photo5x7];
		PrintDialogViewModel dialog = new PrintDialogViewModel(printing, PrintDialogViewModelTests.Pdf, MediaSize.A4, "Slip");
		await dialog.LoadAsync(TestContext.Current.CancellationToken);

		// Act
		dialog.SelectedPrinter = dialog.Printers[1];
		await dialog.PaperTask;

		// Assert
		Assert.Equal([MediaSize.Photo4x6.Name, MediaSize.Photo5x7.Name], dialog.Papers.Select(size => size.Name));
		Assert.Equal(MediaSize.Photo4x6.Name, dialog.SelectedPaper?.Name);
	}

	[Fact]
	public async Task GivenCopiesAndPagesWhenPrintedThenTheJobCarriesThemAndTheDialogCloses()
	{
		// Arrange
		FakePrinting printing = new FakePrinting();
		printing.Printers.Add(FakePrinting.Printer("Office"));
		printing.Paper["Office"] = [MediaSize.A4];
		PrintDialogViewModel dialog = new PrintDialogViewModel(printing, PrintDialogViewModelTests.Pdf, MediaSize.A4, "Slip");
		await dialog.LoadAsync(TestContext.Current.CancellationToken);
		dialog.Copies = 3;
		dialog.Pages = "1-2, 4";

		// Act
		await dialog.PrintCommand.ExecuteAsync(null);

		// Assert
		(string printerId, byte[] pdf, PrintOptions options) = Assert.Single(printing.Sent);
		Assert.Equal("Office", printerId);
		Assert.Same(PrintDialogViewModelTests.Pdf, pdf);
		Assert.Equal("Slip", options.JobName);
		Assert.Equal(3, options.Copies);
		Assert.Equal([new PageRange(1, 2), new PageRange(4, 4)], options.PageRanges);
		Assert.Equal(MediaSize.A4.Name, options.MediaSize?.Name);
		Assert.True(dialog.IsPrinted);
		Assert.Null(dialog.Error);
	}

	/// <summary>
	/// Pages or copies that can't be printed aren't sent, and the dialog says why.
	/// </summary>
	/// <param name="pages">The pages typed.</param>
	/// <param name="copies">The copies chosen, or <see langword="null"/> when cleared.</param>
	[Theory]
	[InlineData("4-2", 1.0)]
	[InlineData("", 0.0)]
	[InlineData("", 1000.0)]
	[InlineData("", 1.5)]
	[InlineData("", null)]
	public async Task GivenPagesOrCopiesThatCantBePrintedWhenPrintedThenNothingIsSentAndItSaysWhy(string pages, double? copies)
	{
		// Arrange
		FakePrinting printing = new FakePrinting();
		printing.Printers.Add(FakePrinting.Printer("Office"));
		PrintDialogViewModel dialog = new PrintDialogViewModel(printing, PrintDialogViewModelTests.Pdf, MediaSize.A4, "Slip");
		await dialog.LoadAsync(TestContext.Current.CancellationToken);
		dialog.Pages = pages;
		dialog.Copies = copies is double value ? (decimal)value : null;

		// Act
		await dialog.PrintCommand.ExecuteAsync(null);

		// Assert
		Assert.Empty(printing.Sent);
		Assert.NotNull(dialog.Error);
		Assert.False(dialog.IsPrinted);
	}

	[Fact]
	public async Task GivenAPrinterThatRefusesWhenPrintedThenItSaysWhyAndStaysOpen()
	{
		// Arrange
		FakePrinting printing = new FakePrinting { PrintFails = "Out of paper." };
		printing.Printers.Add(FakePrinting.Printer("Office"));
		PrintDialogViewModel dialog = new PrintDialogViewModel(printing, PrintDialogViewModelTests.Pdf, MediaSize.A4, "Slip");
		await dialog.LoadAsync(TestContext.Current.CancellationToken);

		// Act
		await dialog.PrintCommand.ExecuteAsync(null);

		// Assert
		Assert.Contains("Out of paper.", dialog.Error, StringComparison.Ordinal);
		Assert.False(dialog.IsPrinted);
		Assert.False(dialog.IsBusy);
	}
}
