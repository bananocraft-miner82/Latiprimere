using Latiprimere.Demo.Printing;
using Latiprimere.Demo.Tests.Builders;
using Latiprimere.Demo.Tests.Fakes;
using Latiprimere.Demo.ViewModels.Printers;
using Latiprimere.Demo.ViewModels.Printing;
using Latiprimere.Dialogs.Avalonia;
using Xunit;

namespace Latiprimere.Demo.Tests.ViewModels.Printers;

/// <summary>
/// The Print tab's "Print with the dialog…": the document in Latiprimere's print dialog, and its job followed here
/// (ADR 0096, D12).
/// </summary>
public sealed class PrintTabDialogTests : IDisposable
{
	private readonly SessionJobs jobs = new SessionJobs();             // The jobs printed in the session
	private readonly FakePrintDialogs dialogs = new FakePrintDialogs(); // The dialog
	private readonly FakePrinterCatalog catalog = new FakePrinterCatalog(); // The printers there are

	/// <inheritdoc/>
	public void Dispose()
	{
		this.catalog.Dispose();
	}

	/// <summary>
	/// The job is listed with the printer the user chose, which needn't be the tab's, and may be gone since.
	/// </summary>
	/// <param name="printedOn">The printer chosen in the dialog.</param>
	/// <param name="name">Its name in the list.</param>
	[Theory]
	[InlineData("office", "office")]
	[InlineData("labels", "labels")]
	[InlineData("gone", "gone")]
	public async Task GivenAPrinterChosenInTheDialogWhenPrintedThenTheJobIsFollowedAndListedWithIt(string printedOn, string name)
	{
		// Arrange
		this.catalog.Printers.Add(TestPrinters.Printer("labels", "IPP"));
		this.dialogs.Job = new FakePrintJob("7", printedOn);
		using PrintTabViewModel tab = await this.OpenAsync("Hello");

		// Act
		await tab.PrintWithDialogCommand.ExecuteAsync(null);

		// Assert
		SessionJob job = Assert.Single(this.jobs.Jobs);
		Assert.Equal([("office", "Typed text")], this.dialogs.Shown);
		Assert.Equal((name, "Typed text"), (job.PrinterName, job.ContentName));
		Assert.Equal(printedOn == "labels" ? "IPP" : null, printedOn == "office" ? null : job.PrintSystemName);
		Assert.Equal("7", tab.LastJob?.JobId);
		Assert.True(tab.LastJob?.IsActive);
	}

	[Theory]
	[InlineData("/home/me/Hello.pdf", "Saved as /home/me/Hello.pdf. Nothing was printed.")]
	[InlineData(null, "Saved as Hello.pdf. Nothing was printed.")]
	public async Task GivenADocumentSavedInTheDialogWhenItClosesThenTheTabSaysWhereAndFollowsNoJob(string? path, string expected)
	{
		// Arrange
		this.dialogs.Job = new FakePrintJob("1", "pdf:file") { Saved = new SavedPdf { FileName = "Hello.pdf", LocalPath = path } };
		using PrintTabViewModel tab = await this.OpenAsync("Hello");

		// Act
		await tab.PrintWithDialogCommand.ExecuteAsync(null);
		string? outcome = tab.Outcome;
		this.dialogs.Job = null;
		await tab.PrintWithDialogCommand.ExecuteAsync(null);

		// Assert
		Assert.Equal((expected, null), (outcome, tab.Outcome));
		Assert.Empty(this.jobs.Jobs);
		Assert.Null(tab.LastJob);
	}

	[Fact]
	public async Task GivenTheDialogCancelledWhenItClosesThenThereIsNoJob()
	{
		// Arrange
		using PrintTabViewModel tab = await this.OpenAsync("Hello");

		// Act
		await tab.PrintWithDialogCommand.ExecuteAsync(null);

		// Assert
		Assert.Single(this.dialogs.Shown);
		Assert.Empty(this.jobs.Jobs);
		Assert.Null(tab.LastJob);
	}

	[Fact]
	public async Task GivenTheFormWhenItChangesThenTheDialogCanBeOpenedForOneDocumentThatIsReady()
	{
		// Arrange
		using PrintTabViewModel tab = await this.OpenAsync(string.Empty);

		// Act
		bool whenEmpty = tab.PrintWithDialogCommand.CanExecute(null);
		tab.Content.TypedText = "Hello";
		bool whenReady = tab.PrintWithDialogCommand.CanExecute(null);
		tab.AddToJobCommand.Execute(null);
		bool withJobDocuments = tab.PrintWithDialogCommand.CanExecute(null);

		// Assert
		Assert.Equal((false, true, false), (whenEmpty, whenReady, withJobDocuments));
	}

	/// <summary>
	/// Opens the Print tab of a printer called "office", with typed text.
	/// </summary>
	/// <param name="text">The text.</param>
	/// <returns>The tab.</returns>
	private async Task<PrintTabViewModel> OpenAsync(string text)
	{
		PrinterViewServices services = TestPrinters.ViewServices(new FakeViewServices(), this.jobs, new FakePrintServices(this.catalog)) with { PrintDialogs = this.dialogs };
		PrintTabViewModel tab = new PrintTabViewModel(TestPrinters.Printer("office"), services);

		tab.Activate();
		await tab.ActivationTask;
		tab.Content.SelectedKind = tab.Content.Kinds.Single(choice => (ContentKind)choice.Value! == ContentKind.Text);
		tab.Content.UseTypedText = true;
		tab.Content.TypedText = text;

		return tab;
	}
}
