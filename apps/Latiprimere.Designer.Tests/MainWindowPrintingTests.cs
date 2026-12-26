using Latiprimere.Designer.Printing;
using Latiprimere.Designer.Tests.Fakes;
using Latiprimere.Documents;
using Xunit;

namespace Latiprimere.Designer.Tests;

/// <summary>
/// Exporting and printing from the main window (ADR 0081, D11): the document as it's shown, filled or with its
/// placeholders, written as PDF or sent to the print dialog, and why not when it can't be.
/// </summary>
public sealed class MainWindowPrintingTests : IDisposable
{
	/// <summary>A folder of the test's own.</summary>
	private readonly string folder = Path.Combine(Path.GetTempPath(), "Latiprimere.Designer.Tests", Guid.NewGuid().ToString("N"));

	/// <summary>
	/// Initialises a new instance of the <see cref="MainWindowPrintingTests"/> class.
	/// </summary>
	public MainWindowPrintingTests()
	{
		Directory.CreateDirectory(this.folder);
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		Directory.Delete(this.folder, recursive: true);
	}

	/// <summary>
	/// The PDF is the document as the pages show it.
	/// </summary>
	/// <param name="filled">Whether the pages are shown filled.</param>
	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public async Task GivenTheDocumentShownWhenExportedThenAPdfOfItIsWritten(bool filled)
	{
		// Arrange
		string path = Path.Combine(this.folder, "slip.pdf");
		FakeDesignerSurface designer = new FakeDesignerSurface { IsFilled = filled };
		FakeDialogs dialogs = new FakeDialogs { PdfPath = path };
		MainWindowViewModel window = new MainWindowViewModel(designer, dialogs);

		// Act
		await window.ExportPdfCommand.ExecuteAsync(null);

		// Assert
		Assert.Equal([filled], designer.Made);
		Assert.Equal("Untitled.pdf", dialogs.PdfSuggested);
		Assert.StartsWith("%PDF-", System.Text.Encoding.ASCII.GetString(File.ReadAllBytes(path), 0, 5), StringComparison.Ordinal);
		Assert.Null(window.Error);
	}

	[Fact]
	public async Task GivenTheExportCancelledWhenExportedThenNothingIsMade()
	{
		// Arrange
		FakeDesignerSurface designer = new FakeDesignerSurface();
		MainWindowViewModel window = new MainWindowViewModel(designer, new FakeDialogs());

		// Act
		await window.ExportPdfCommand.ExecuteAsync(null);

		// Assert
		Assert.Empty(designer.Made);
		Assert.Empty(Directory.GetFiles(this.folder));
	}

	[Fact]
	public async Task GivenDataThatDoesntFillWhenExportedThenItSaysWhyAndWritesNothing()
	{
		// Arrange
		string path = Path.Combine(this.folder, "slip.pdf");
		FakeDesignerSurface designer = new FakeDesignerSurface { IsFilled = true, FillFails = "Lines isn't a list." };
		MainWindowViewModel window = new MainWindowViewModel(designer, new FakeDialogs { PdfPath = path });

		// Act
		await window.ExportPdfCommand.ExecuteAsync(null);

		// Assert
		Assert.Contains("Lines isn't a list.", window.Error, StringComparison.Ordinal);
		Assert.False(File.Exists(path));
	}

	[Fact]
	public async Task GivenADocumentThatFitsNoPageWhenExportedThenItSaysWhyAndTheFileThereIsKept()
	{
		// Arrange — a page with 1 mm between its margins, too little for a line of text
		string path = Path.Combine(this.folder, "slip.pdf");
		File.WriteAllText(path, "The last export");
		FakeDesignerSurface designer = new FakeDesignerSurface { Page = PageSettings.For(MediaSize.Custom(80, 21)) };
		MainWindowViewModel window = new MainWindowViewModel(designer, new FakeDialogs { PdfPath = path });

		// Act
		await window.ExportPdfCommand.ExecuteAsync(null);

		// Assert
		Assert.Contains("slip.pdf", window.Error, StringComparison.Ordinal);
		Assert.Equal("The last export", File.ReadAllText(path));
	}

	[Fact]
	public async Task GivenADocumentThatFitsNoPageWhenPrintedThenItSaysWhyAndNoDialogOpens()
	{
		// Arrange
		FakeDesignerSurface designer = new FakeDesignerSurface { Page = PageSettings.For(MediaSize.Custom(80, 21)) };
		FakeDialogs dialogs = new FakeDialogs();
		MainWindowViewModel window = new MainWindowViewModel(designer, dialogs, () => new FakePrinting());

		// Act
		await window.PrintCommand.ExecuteAsync(null);

		// Assert
		Assert.NotNull(window.Error);
		Assert.Empty(dialogs.PrintShown);
	}

	[Fact]
	public void GivenNoPrintingWhenAskedThenPrintIsOff()
	{
		// Arrange
		MainWindowViewModel window = new MainWindowViewModel(new FakeDesignerSurface(), new FakeDialogs());

		// Act
		bool canPrint = window.PrintCommand.CanExecute(null);

		// Assert
		Assert.False(canPrint);
	}

	[Fact]
	public async Task GivenPrintingWhenPrintedThenTheDialogGetsThePdfAndPrintingIsMadeOnce()
	{
		// Arrange
		FakeDesignerSurface designer = new FakeDesignerSurface { IsFilled = true };
		FakeDialogs dialogs = new FakeDialogs();
		int made = 0;
		FakePrinting printing = new FakePrinting();
		printing.Printers.Add(FakePrinting.Printer("Office"));
		MainWindowViewModel window = new MainWindowViewModel(designer, dialogs, () =>
		{
			made++;

			return printing;
		});

		// Act
		await window.PrintCommand.ExecuteAsync(null);
		await window.PrintCommand.ExecuteAsync(null);

		// Assert
		Assert.Equal(2, dialogs.PrintShown.Count);
		Assert.Equal(1, made);
		Assert.Equal([true, true], designer.Made);
		PrintDialogViewModel dialog = dialogs.PrintShown[0];
		Assert.Equal("Untitled", dialog.JobName);
		await dialog.LoadAsync(TestContext.Current.CancellationToken);
		Assert.Equal("Office", dialog.SelectedPrinter?.Id);
	}

	[Fact]
	public async Task GivenARollWhenPrintedThenThePaperChosenIsAsLongAsItsPage()
	{
		// Arrange — the printer has the paper this page comes to
		FakeDesignerSurface designer = new FakeDesignerSurface { Page = PageSettings.ForRoll(Length.FromMillimeters(80)) };
		MediaSize paper = designer.ToDocument(false).GetPaper();
		FakeDialogs dialogs = new FakeDialogs();
		FakePrinting printing = new FakePrinting { Paper = { ["Till"] = [MediaSize.A4, paper] } };
		printing.Printers.Add(FakePrinting.Printer("Till"));
		MainWindowViewModel window = new MainWindowViewModel(designer, dialogs, () => printing);

		// Act
		await window.PrintCommand.ExecuteAsync(null);
		await dialogs.PrintShown[0].LoadAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.InRange(paper.HeightMillimeters, 10, 20);
		Assert.Equal(paper, dialogs.PrintShown[0].SelectedPaper);
	}

	[Fact]
	public async Task GivenDataThatDoesntFillWhenPrintedThenItSaysWhyAndNoDialogOpens()
	{
		// Arrange
		FakeDesignerSurface designer = new FakeDesignerSurface { IsFilled = true, FillFails = "Lines isn't a list." };
		FakeDialogs dialogs = new FakeDialogs();
		MainWindowViewModel window = new MainWindowViewModel(designer, dialogs, () => new FakePrinting());

		// Act
		await window.PrintCommand.ExecuteAsync(null);

		// Assert
		Assert.Empty(dialogs.PrintShown);
		Assert.Contains("Lines isn't a list.", window.Error, StringComparison.Ordinal);
	}
}
