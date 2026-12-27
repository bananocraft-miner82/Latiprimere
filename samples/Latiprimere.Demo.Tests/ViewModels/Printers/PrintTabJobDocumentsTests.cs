using System.Text;
using Latiprimere.Demo.Printing;
using Latiprimere.Demo.Tests.Builders;
using Latiprimere.Demo.Tests.Fakes;
using Latiprimere.Demo.ViewModels.Printers;
using Latiprimere.Demo.ViewModels.Printing;
using Xunit;

namespace Latiprimere.Demo.Tests.ViewModels.Printers;

/// <summary>
/// Several documents in one job on the Print tab: each added to the job as it is set up, then printed together
/// (ADR 0087).
/// </summary>
public sealed class PrintTabJobDocumentsTests
{
	[Fact]
	public async Task GivenTwoDocumentsAddedWhenPrintedThenOneJobCarriesBothInOrder()
	{
		// Arrange
		FakePrinter printer = PrintTabJobDocumentsTests.Printer();
		SessionJobs jobs = new SessionJobs();
		using PrintTabViewModel tab = await PrintTabJobDocumentsTests.OpenAsync(printer, jobs);

		PrintTabJobDocumentsTests.TypeText(tab, "Cover");
		tab.AddToJobCommand.Execute(null);
		PrintTabJobDocumentsTests.TypeText(tab, "Report");
		tab.AddToJobCommand.Execute(null);

		// Act
		await tab.PrintCommand.ExecuteAsync(null);

		// Assert
		IReadOnlyList<SubmittedJob> submitted = Assert.Single(printer.SubmittedTogether);
		Assert.Equal(["Cover", "Report"], submitted.Select(document => Encoding.UTF8.GetString(document.Document)));
		Assert.Empty(printer.Submitted);
		Assert.Equal("2 documents", submitted[0].Options.JobName);
		Assert.Equal("2 documents", tab.LastJob?.ContentName);
		Assert.Equal("2 documents", Assert.Single(jobs.Jobs).ContentName);
		Assert.Null(tab.PrintError);
	}

	[Fact]
	public async Task GivenADocumentAddedWhenTheContentChangesAfterwardsThenTheJobKeepsWhatWasAdded()
	{
		// Arrange
		FakePrinter printer = PrintTabJobDocumentsTests.Printer();
		using PrintTabViewModel tab = await PrintTabJobDocumentsTests.OpenAsync(printer);

		PrintTabJobDocumentsTests.TypeText(tab, "First");
		tab.AddToJobCommand.Execute(null);
		PrintTabJobDocumentsTests.TypeText(tab, "Second");
		tab.AddToJobCommand.Execute(null);

		// Act
		tab.Content.TypedText = "Changed";
		await tab.PrintCommand.ExecuteAsync(null);

		// Assert
		Assert.Equal(["First", "Second"], Assert.Single(printer.SubmittedTogether).Select(document => Encoding.UTF8.GetString(document.Document)));
	}

	[Fact]
	public async Task GivenADocumentAddedWhenListedThenItIsNamedAsTheContentWas()
	{
		// Arrange
		using PrintTabViewModel tab = await PrintTabJobDocumentsTests.OpenAsync(PrintTabJobDocumentsTests.Printer());
		PrintTabJobDocumentsTests.TypeText(tab, "Cover");

		// Act
		tab.AddToJobCommand.Execute(null);

		// Assert
		JobDocumentViewModel added = Assert.Single(tab.JobDocuments);
		Assert.Equal("Typed text", added.Name);
		Assert.Equal(DocumentFormat.Text, added.Format);
		Assert.True(tab.HasJobDocuments);
	}

	[Fact]
	public async Task GivenOneDocumentAddedWhenPrintedThenItGoesAsOneDocument()
	{
		// Arrange
		FakePrinter printer = PrintTabJobDocumentsTests.Printer();
		using PrintTabViewModel tab = await PrintTabJobDocumentsTests.OpenAsync(printer);
		PrintTabJobDocumentsTests.TypeText(tab, "Alone");
		tab.AddToJobCommand.Execute(null);
		PrintTabJobDocumentsTests.TypeText(tab, "Not added");

		// Act
		await tab.PrintCommand.ExecuteAsync(null);

		// Assert: what was added, not what is in the Content column now
		Assert.Equal("Alone", Encoding.UTF8.GetString(Assert.Single(printer.Submitted).Document));
		Assert.Empty(printer.SubmittedTogether);
	}

	[Fact]
	public async Task GivenDocumentsAddedWhenOneIsRemovedThenTheRestArePrinted()
	{
		// Arrange
		FakePrinter printer = PrintTabJobDocumentsTests.Printer();
		using PrintTabViewModel tab = await PrintTabJobDocumentsTests.OpenAsync(printer);

		foreach (string text in new[] { "One", "Two", "Three" })
		{
			PrintTabJobDocumentsTests.TypeText(tab, text);
			tab.AddToJobCommand.Execute(null);
		}

		// Act
		tab.RemoveFromJobCommand.Execute(tab.JobDocuments[1]);
		await tab.PrintCommand.ExecuteAsync(null);

		// Assert
		Assert.Equal(["One", "Three"], Assert.Single(printer.SubmittedTogether).Select(document => Encoding.UTF8.GetString(document.Document)));
	}

	[Fact]
	public async Task GivenDocumentsAddedWhenTheJobIsClearedThenTheContentColumnIsPrintedAgain()
	{
		// Arrange
		FakePrinter printer = PrintTabJobDocumentsTests.Printer();
		using PrintTabViewModel tab = await PrintTabJobDocumentsTests.OpenAsync(printer);
		PrintTabJobDocumentsTests.TypeText(tab, "Added");
		tab.AddToJobCommand.Execute(null);
		PrintTabJobDocumentsTests.TypeText(tab, "Current");

		// Act
		tab.ClearJobCommand.Execute(null);
		await tab.PrintCommand.ExecuteAsync(null);

		// Assert
		Assert.False(tab.HasJobDocuments);
		Assert.Equal("Current", Encoding.UTF8.GetString(Assert.Single(printer.Submitted).Document));
	}

	[Fact]
	public async Task GivenDocumentsAddedWhenTheContentColumnIsEmptyThenTheJobCanStillBePrinted()
	{
		// Arrange
		using PrintTabViewModel tab = await PrintTabJobDocumentsTests.OpenAsync(PrintTabJobDocumentsTests.Printer());
		PrintTabJobDocumentsTests.TypeText(tab, "Added");
		tab.AddToJobCommand.Execute(null);

		// Act
		tab.Content.TypedText = string.Empty;

		// Assert
		Assert.False(tab.AddToJobCommand.CanExecute(null));
		Assert.True(tab.PrintCommand.CanExecute(null));
	}

	[Fact]
	public async Task GivenAPrinterThatCantTakeSeveralWhenOpenedThenNothingCanBeAddedAndItSaysWhy()
	{
		// Arrange
		FakePrinter printer = PrintTabJobDocumentsTests.Printer(supportsMultipleDocuments: false);
		using PrintTabViewModel tab = await PrintTabJobDocumentsTests.OpenAsync(printer);

		// Act
		PrintTabJobDocumentsTests.TypeText(tab, "Cover");

		// Assert
		Assert.False(tab.AddToJobCommand.CanExecute(null));
		Assert.NotNull(tab.JobDocumentsHint);
	}

	[Fact]
	public async Task GivenAPrinterThatDoesntSayWhenOpenedThenDocumentsCanBeAdded()
	{
		// Arrange: the printer refuses the job when printed, if it must
		using PrintTabViewModel tab = await PrintTabJobDocumentsTests.OpenAsync(PrintTabJobDocumentsTests.Printer(supportsMultipleDocuments: null));

		// Act
		PrintTabJobDocumentsTests.TypeText(tab, "Cover");

		// Assert
		Assert.True(tab.AddToJobCommand.CanExecute(null));
		Assert.Null(tab.JobDocumentsHint);
	}

	/// <summary>
	/// Opens the Print tab and waits for its options.
	/// </summary>
	/// <param name="printer">The printer.</param>
	/// <param name="jobs">The session's jobs, or <see langword="null"/> for new ones.</param>
	/// <returns>The tab, which the caller disposes.</returns>
	private static async Task<PrintTabViewModel> OpenAsync(FakePrinter printer, SessionJobs? jobs = null)
	{
		PrintTabViewModel tab = new PrintTabViewModel(printer, TestPrinters.ViewServices(new FakeViewServices(), jobs ?? new SessionJobs()));

		tab.Activate();
		await tab.ActivationTask;

		return tab;
	}

	/// <summary>
	/// Sets the Content column to typed text.
	/// </summary>
	/// <param name="tab">The tab.</param>
	/// <param name="text">The text.</param>
	private static void TypeText(PrintTabViewModel tab, string text)
	{
		tab.Content.SelectedKind = tab.Content.Kinds.Single(choice => (ContentKind)choice.Value! == ContentKind.Text);
		tab.Content.UseTypedText = true;
		tab.Content.TypedText = text;
	}

	/// <summary>
	/// Makes a printer that takes PDF, and says whether it takes several documents in one job.
	/// </summary>
	/// <param name="supportsMultipleDocuments">What its capabilities say.</param>
	/// <returns>The printer.</returns>
	private static FakePrinter Printer(bool? supportsMultipleDocuments = true)
	{
		FakePrinter printer = TestPrinters.Printer("office");

		printer.AppliedOptions = (PrintOptionKinds)0x7FFFF;
		printer.Capabilities = new PrinterCapabilities
		{
			MediaSizes = [MediaSize.A4],
			DefaultMediaSize = MediaSize.A4,
			PrintableAreas = [new PrintableArea { Size = MediaSize.A4, Margins = PageMargins.None }],
			DocumentFormats = [DocumentFormat.Pdf, DocumentFormat.Text],
			SupportsMultipleDocuments = supportsMultipleDocuments,
		};

		return printer;
	}
}
