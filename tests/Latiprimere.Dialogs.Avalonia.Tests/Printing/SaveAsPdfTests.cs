using Latiprimere.Dialogs.Avalonia.Choices;
using Latiprimere.Dialogs.Avalonia.Printing;
using Latiprimere.Dialogs.Avalonia.Resources;
using Latiprimere.Dialogs.Avalonia.Tests.Fakes;
using Latiprimere.Dialogs.Avalonia.Tests.Fixtures;
using Xunit;

namespace Latiprimere.Dialogs.Avalonia.Tests.Printing;

/// <summary>
/// The dialog without its window, saving instead of printing: when it is offered, what it uses of the settings, and what
/// happens after (ADR 0098).
/// </summary>
/// <param name="headless">Runs each test on Avalonia's UI thread.</param>
public sealed class SaveAsPdfTests(HeadlessSessionFixture headless)
{
	/// <summary>The document's bytes.</summary>
	private static readonly byte[] Document = [1, 2, 3];

	/// <summary>What the dialog keeps from one time to the next.</summary>
	private readonly DialogMemory memory = new DialogMemory();

	/// <summary>The save window.</summary>
	private readonly MemoryPdfFilePicker picker = new MemoryPdfFilePicker();

	/// <summary>The papers the document was made for.</summary>
	private readonly List<MediaSize?> papers = [];

	/// <summary>The printer.</summary>
	private readonly OfficePrinter office = new OfficePrinter
	{
		Info = new PrinterInfo { Id = "test:office", Name = "Office", IsDefault = true },
		Capabilities = new PrinterCapabilities
		{
			MediaSizes = [MediaSize.A4, MediaSize.A3],
			DefaultMediaSize = MediaSize.A4,
			CustomMediaSizes = [new MediaSizeRange { MinWidthMillimeters = 50, MaxWidthMillimeters = 300, MinHeightMillimeters = 50, MaxHeightMillimeters = 500 }]
		}
	};

	[Theory]
	[InlineData(DocumentFormat.Pdf, true, true, true, true)]
	[InlineData(DocumentFormat.Text, true, true, true, true)]
	[InlineData(DocumentFormat.Raw, true, true, true, false)]
	[InlineData(DocumentFormat.Pdf, false, true, true, false)]
	[InlineData(DocumentFormat.Pdf, true, false, true, false)]
	[InlineData(DocumentFormat.Pdf, true, true, false, false)]
	public async Task GivenADialogWhenOpenedThenSavingIsOfferedWhereItCanBeDone(DocumentFormat format, bool isPrinting, bool isOffered, bool canPick, bool expected)
	{
		await headless.RunAsync(() =>
		{
			// Arrange
			PrintSource source = PrintSource.FromContent(PrintContents.Create(format, new MemoryStream(SaveAsPdfTests.Document)));

			PrintDialogModel model = new PrintDialogModel(new PrintDialogSetup
			{
				Catalog = new OfficeCatalog(),
				Source = source,
				Offered = OptionGroups.Usual,
				IsPrinting = isPrinting,
				OffersSaveAsPdf = isOffered,
				Memory = this.memory
			});

			// Act
			model.FilePicker = new MemoryPdfFilePicker { CanPick = canPick };

			// Assert — before any printer is found
			Assert.Equal((expected, expected), (model.HasSavePdf, model.SavePdfCommand.CanExecute(null)));

			return Task.CompletedTask;
		});
	}

	[Fact]
	public async Task GivenNoPrinterWhenSavedThenTheDialogClosesWithAFinishedJob()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange — the printer used before is away
			this.memory.PrinterId = "test:away";
			PrintDialogModel model = this.MakeModel(new OfficeCatalog(), new PrintOptions { JobName = "Invoice" });
			int closed = 0;
			model.CloseRequested += (sender, e) => closed++;
			await model.StartAsync();

			// Act
			await model.SavePdfCommand.ExecuteAsync(null);

			// Assert
			Assert.Equal(1, closed);
			Assert.Equal("Invoice.pdf", Assert.Single(this.picker.Suggested));
			Assert.Equal(SaveAsPdfTests.Document, this.picker.File!.Content);
			Assert.NotNull(model.Job?.GetFeature<SavedPdf>());
			Assert.Equal("test:away", this.memory.PrinterId);
			Assert.Equal(UsualPaper.GetForThisComputer(), Assert.Single(this.papers));
		});
	}

	[Fact]
	public async Task GivenAPrinterStillBeingReadWhenSavedThenTheAppsPaperIsUsed()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			TaskCompletionSource answer = new TaskCompletionSource();
			this.office.Answering = answer.Task;
			PrintDialogModel model = this.MakeModel(new OfficeCatalog(this.office), new PrintOptions { MediaSize = MediaSize.A5 });
			Task started = model.StartAsync();

			// Act
			await model.SavePdfCommand.ExecuteAsync(null);
			answer.SetResult();
			await started;
			await model.Reading;

			// Assert
			Assert.Equal(MediaSize.A5, Assert.Single(this.papers));
			Assert.NotNull(model.Job);
		});
	}

	[Fact]
	public async Task GivenSettingsWhenSavedThenOnlyThePaperIsUsedAndTheyAreRemembered()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange — pages that would stop it printing
			PrintDialogModel model = await this.StartAsync();
			ListOption paper = model.Form!.Main.Paper;
			paper.Selected = paper.Choices.First(choice => MediaSize.A3.Equals(choice.Value));
			model.Form.Main.Pages.Text = "3-1";

			// Act
			await model.SavePdfCommand.ExecuteAsync(null);

			// Assert
			Assert.Equal(MediaSize.A3, Assert.Single(this.papers));
			Assert.NotNull(model.Job);
			Assert.Empty(this.office.Submitted);
			Assert.Equal(("test:office", MediaSize.A3), (this.memory.PrinterId, this.memory.Choices?.MediaSize));
		});
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public async Task GivenAPaperTypedWrongWhenSavedThenItMattersOnlyToADocumentWithoutItsOwn(bool isMadeForPaper)
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			PrintSource pdf = PrintSource.FromContent(PrintContent.FromPdf(new MemoryStream(SaveAsPdfTests.Document)));
			PrintDialogModel model = await this.StartAsync(isMadeForPaper ? null : pdf);
			List<PrintOptionKinds> found = [];
			model.ProblemFound += (sender, e) => found.Add(e);
			PaperOption paper = model.Form!.Main.Paper;
			paper.Selected = paper.Choices[^1];
			paper.CustomWidth = 1;
			paper.CustomHeight = 1;

			// Act
			await model.SavePdfCommand.ExecuteAsync(null);
			DialogMessage? wrong = model.Message;
			paper.CustomWidth = 100;

			// Assert
			Assert.Equal(isMadeForPaper ? [PrintOptionKinds.MediaSize] : [], found);
			Assert.Equal(isMadeForPaper, wrong is not null);
			Assert.Equal(isMadeForPaper ? 0 : 1, this.picker.Suggested.Count);
			Assert.Null(model.Message);
		});
	}

	[Fact]
	public async Task GivenTheSaveWindowWhenCancelledThenTheDialogIsAsItWas()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			TaskCompletionSource picking = new TaskCompletionSource();
			this.picker.File = null;
			this.picker.Picking = picking.Task;
			PrintDialogModel model = await this.StartAsync();
			int closed = 0;
			model.CloseRequested += (sender, e) => closed++;

			// Act
			Task saving = model.SavePdfCommand.ExecuteAsync(null);
			(bool, bool, bool) during = (model.CanChange, model.SubmitCommand.CanExecute(null), model.IsWorking);
			picking.SetResult();
			await saving;

			// Assert — nothing is being saved while the user is asked where
			Assert.Equal((false, false, false), during);
			Assert.Equal((true, true, 0), (model.CanChange, model.SubmitCommand.CanExecute(null), closed));
			Assert.Equal((null, null), (model.Job, model.Message));
			Assert.Empty(this.papers);
		});
	}

	[Fact]
	public async Task GivenAFailureWhenSavedThenItIsShownAndCanBeTriedAgain()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			this.picker.File = new MemoryPdfFile { OpenFailure = new IOException("It is open in another program.") };
			PrintDialogModel model = await this.StartAsync();

			// Act
			await model.SavePdfCommand.ExecuteAsync(null);
			(DialogMessage?, IPrintJob?, bool) failed = (model.Message, model.Job, model.CanChange);
			this.picker.File = new MemoryPdfFile();
			await model.SavePdfCommand.ExecuteAsync(null);

			// Assert
			Assert.Equal((new DialogMessage(DialogStrings.FailureSaving, "It is open in another program."), null, true), failed);
			Assert.Null(model.Message);
			Assert.NotNull(model.Job);
		});
	}

	[Fact]
	public async Task GivenASaveWindowThatFailsWhenSavedThenTheDialogSaysSo()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			this.picker.Picking = Task.FromException(new InvalidOperationException("No portal."));
			PrintDialogModel model = await this.StartAsync();

			// Act
			await model.SavePdfCommand.ExecuteAsync(null);

			// Assert
			Assert.Equal(new DialogMessage(DialogStrings.FailureSaving, "No portal."), model.Message);
			Assert.False(model.IsSaving);
		});
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task GivenASaveUnderWayWhenCancelledThenTheDialogClosesWithoutAJob(bool isStopped)
	{
		await headless.RunAsync(async () =>
		{
			// Arrange — the save window is still open, as when the app closes the dialog
			this.picker.Picking = new TaskCompletionSource().Task;
			PrintDialogModel model = await this.StartAsync();
			int closed = 0;
			model.CloseRequested += (sender, e) => closed++;
			Task saving = model.SavePdfCommand.ExecuteAsync(null);

			// Act
			if (isStopped)
			{
				model.Stop();
			}
			else
			{
				model.CancelCommand.Execute(null);
			}

			await saving;

			// Assert
			Assert.Equal((1, null, null), (closed, model.Job, model.Message));
		});
	}

	[Fact]
	public async Task GivenAFileBeingWrittenWhenCancelledThenTheAppIsToldOfIt()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			TaskCompletionSource opening = new TaskCompletionSource();
			this.picker.File = new MemoryPdfFile { Opening = opening.Task };
			PrintDialogModel model = await this.StartAsync();
			int closed = 0;
			model.CloseRequested += (sender, e) => closed++;
			Task saving = model.SavePdfCommand.ExecuteAsync(null);

			while (this.picker.File.Opened == 0)
			{
				await Task.Delay(5, TestContext.Current.CancellationToken);
			}

			string text = model.ProgressText;

			// Act
			model.CancelCommand.Execute(null);
			string cancelling = model.ProgressText;
			opening.SetResult();
			await saving;

			// Assert
			Assert.Equal((DialogStrings.Saving, DialogStrings.Cancelling), (text, cancelling));
			Assert.Equal(1, closed);
			Assert.NotNull(model.Job);
		});
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task GivenAFileLeftIncompleteWhenCancelledMeanwhileThenTheUserIsToldUnlessTheAppCloses(bool isByApp)
	{
		await headless.RunAsync(async () =>
		{
			// Arrange — the disk fills up after the user has cancelled
			TaskCompletionSource opening = new TaskCompletionSource();
			this.picker.File = new MemoryPdfFile { Opening = opening.Task, IsFull = true };
			PrintDialogModel model = await this.StartAsync();
			int closed = 0;
			model.CloseRequested += (sender, e) => closed++;
			Task saving = model.SavePdfCommand.ExecuteAsync(null);

			while (this.picker.File.Opened == 0)
			{
				await Task.Delay(5, TestContext.Current.CancellationToken);
			}

			// Act
			if (isByApp)
			{
				model.AbandonForApp();
			}
			else
			{
				model.Abandon();
			}

			opening.SetResult();
			await saving;
			int closedAtFirst = closed;
			model.CancelCommand.Execute(null);

			// Assert
			Assert.Equal(DialogStrings.FailureSavingPart, model.Message?.Title);
			Assert.Equal((isByApp ? 1 : 0, false), (closedAtFirst, model.IsCancelling));
			Assert.Equal(closedAtFirst + 1, closed);
			Assert.Null(model.Job);
		});
	}

	[Fact]
	public async Task GivenAFileThatCannotBeOpenedWhenCancelledMeanwhileThenTheDialogCloses()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			TaskCompletionSource opening = new TaskCompletionSource();
			this.picker.File = new MemoryPdfFile { Opening = opening.Task, OpenFailure = new UnauthorizedAccessException("Not yours.") };
			PrintDialogModel model = await this.StartAsync();
			int closed = 0;
			model.CloseRequested += (sender, e) => closed++;
			Task saving = model.SavePdfCommand.ExecuteAsync(null);

			while (this.picker.File.Opened == 0)
			{
				await Task.Delay(5, TestContext.Current.CancellationToken);
			}

			// Act
			model.CancelCommand.Execute(null);
			opening.SetResult();
			await saving;

			// Assert: the old file is as it was
			Assert.Equal(1, closed);
		});
	}

	/// <summary>Makes the dialog, and reads its printer.</summary>
	private async Task<PrintDialogModel> StartAsync(PrintSource? source = null)
	{
		PrintDialogModel model = this.MakeModel(new OfficeCatalog(this.office), PrintOptions.Default, source);
		await model.StartAsync();
		await model.Reading;

		return model;
	}

	/// <summary>Makes the dialog, for a document made for each paper unless given another.</summary>
	private PrintDialogModel MakeModel(OfficeCatalog catalog, PrintOptions options, PrintSource? source = null)
	{
		PrintSource made = PrintSource.Create((asked, _) =>
		{
			this.papers.Add(asked.MediaSize);

			return Task.FromResult(PrintContent.FromPdf(new MemoryStream(SaveAsPdfTests.Document)));
		});

		return new PrintDialogModel(new PrintDialogSetup
		{
			Catalog = catalog,
			Source = source ?? made,
			Options = options,
			Offered = OptionGroups.Usual,
			IsPrinting = true,
			Memory = this.memory
		})
		{
			FilePicker = this.picker
		};
	}
}
