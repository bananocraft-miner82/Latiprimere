using Latiprimere.Dialogs.Avalonia.Printing;
using Latiprimere.Dialogs.Avalonia.Resources;
using Latiprimere.Dialogs.Avalonia.Tests.Fakes;
using Xunit;

namespace Latiprimere.Dialogs.Avalonia.Tests.Printing;

/// <summary>
/// Making and writing the PDF, and what is left of the file when one of them fails.
/// </summary>
public sealed class PdfSaverTests
{
	/// <summary>A document's bytes, which nothing reads as a PDF.</summary>
	private static readonly byte[] Document = [1, 2, 3];

	[Theory]
	[InlineData("Invoice 1042", "Invoice 1042.pdf")]
	[InlineData("Invoice.PDF ", "Invoice.pdf")]
	[InlineData("report.docx", "report.docx.pdf")]
	[InlineData("2026/12: rent", "2026-12- rent.pdf")]
	public void GivenAJobsNameWhenAFileNameIsSuggestedThenItIsThatAsAPdf(string jobName, string expected)
	{
		// Arrange
		PdfSaver saver = new PdfSaver(MakeSource(), jobName);

		// Act
		string name = saver.SuggestedName;

		// Assert
		Assert.Equal(expected, name);
	}

	[Theory]
	[InlineData(null)]
	[InlineData(".pdf")]
	public void GivenNoNameWhenAFileNameIsSuggestedThenThereIsStillOne(string? jobName)
	{
		// Arrange
		PdfSaver saver = new PdfSaver(MakeSource(), jobName);

		// Act
		string name = saver.SuggestedName;

		// Assert
		Assert.Equal($"{DialogStrings.DocumentName}.pdf", name);
	}

	[Fact]
	public async Task GivenAPdfWhenSavedThenTheFileIsThatPdfAndTheJobSaysWhere()
	{
		// Arrange
		MemoryPdfFile file = new MemoryPdfFile();
		PdfSaver saver = new PdfSaver(MakeSource(), null);

		// Act
		PdfSaveResult result = await saver.SaveAsync(file, MediaSize.A4, null, TestContext.Current.CancellationToken);

		// Assert
		Assert.Null(result.Problem);
		Assert.Equal(PdfSaverTests.Document, file.Content);
		SavedPdf? saved = result.Job?.GetFeature<SavedPdf>();
		Assert.Equal((file.Name, file.LocalPath), (saved?.FileName, saved?.LocalPath));
	}

	[Fact]
	public async Task GivenADocumentTheAppMakesWhenSavedThenItIsGivenThePaperAndNoOtherSetting()
	{
		// Arrange
		List<PrintOptions> asked = [];

		PrintSource source = PrintSource.Create((options, _) =>
		{
			asked.Add(options);

			return Task.FromResult(PrintContent.FromPdf(new MemoryStream(PdfSaverTests.Document)));
		});

		// Act
		await new PdfSaver(source, "Invoice").SaveAsync(new MemoryPdfFile(), MediaSize.A5, null, TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(PrintOptions.Default with { JobName = "Invoice", MediaSize = MediaSize.A5 }, Assert.Single(asked));
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task GivenADocumentThatFailsWhenSavedThenTheOldFileIsLeftAlone(bool isOpened)
	{
		// Arrange — one the app can't make, or text Courier can't show
		PrintSource source = isOpened
			? PrintSource.FromContent(PrintContent.FromText("漢字"))
			: PrintSource.Create((_, _) => throw new InvalidOperationException("The invoice is gone."));

		MemoryPdfFile file = new MemoryPdfFile();

		// Act
		PdfSaveResult result = await new PdfSaver(source, null).SaveAsync(file, MediaSize.A4, null, TestContext.Current.CancellationToken);

		// Assert
		Assert.Null(result.Job);
		Assert.Equal(isOpened ? DialogStrings.FailureSaving : DialogStrings.FailureDocument, result.Problem?.Title);
		Assert.NotEmpty(result.Problem?.Detail ?? string.Empty);
		Assert.Equal((0, 2), (file.Opened, file.Content.Length));
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task GivenAFileThatFailsWhenSavedThenTheUserIsToldWhetherItIsSpoilt(bool isFull)
	{
		// Arrange — open in another program, or on a full disk
		MemoryPdfFile file = new MemoryPdfFile { OpenFailure = isFull ? null : new UnauthorizedAccessException("Not yours."), IsFull = isFull };

		// Act
		PdfSaveResult result = await new PdfSaver(MakeSource(), null).SaveAsync(file, MediaSize.A4, null, TestContext.Current.CancellationToken);

		// Assert
		Assert.Null(result.Job);
		Assert.Equal(isFull ? DialogStrings.FailureSavingPart : DialogStrings.FailureSaving, result.Problem?.Title);
	}

	[Fact]
	public async Task GivenACancelWhenTheFileIsAlreadyOpenThenItIsWrittenWhole()
	{
		// Arrange
		using CancellationTokenSource cancellation = new CancellationTokenSource();
		TaskCompletionSource opening = new TaskCompletionSource();
		MemoryPdfFile file = new MemoryPdfFile { Opening = opening.Task };
		Task<PdfSaveResult> saving = new PdfSaver(MakeSource(), null).SaveAsync(file, MediaSize.A4, null, cancellation.Token);

		while (file.Opened == 0)
		{
			await Task.Delay(5, TestContext.Current.CancellationToken);
		}

		// Act
		await cancellation.CancelAsync();
		opening.SetResult();
		PdfSaveResult result = await saving;

		// Assert
		Assert.NotNull(result.Job);
		Assert.Equal(PdfSaverTests.Document, file.Content);
	}

	[Fact]
	public async Task GivenACancelWhenTheDocumentIsStillBeingMadeThenTheFileIsLeftAlone()
	{
		// Arrange
		using CancellationTokenSource cancellation = new CancellationTokenSource();

		PrintSource slow = PrintSource.Create(async (_, cancellationToken) =>
		{
			await cancellation.CancelAsync();
			await Task.Delay(Timeout.Infinite, cancellationToken);

			return PrintContent.FromPdf(new MemoryStream());
		});

		MemoryPdfFile file = new MemoryPdfFile();

		// Act
		Exception? stopped = await Record.ExceptionAsync(() => new PdfSaver(slow, null).SaveAsync(file, MediaSize.A4, null, cancellation.Token));

		// Assert
		Assert.IsAssignableFrom<OperationCanceledException>(stopped);
		Assert.Equal(0, file.Opened);
	}

	/// <summary>Makes a document that is a PDF already.</summary>
	private static PrintSource MakeSource()
	{
		return PrintSource.FromContent(PrintContent.FromPdf(new MemoryStream(PdfSaverTests.Document)));
	}
}
