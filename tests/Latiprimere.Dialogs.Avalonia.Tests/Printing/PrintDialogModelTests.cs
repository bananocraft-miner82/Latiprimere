using Latiprimere.Dialogs.Avalonia.Choices;
using Latiprimere.Dialogs.Avalonia.Printing;
using Latiprimere.Dialogs.Avalonia.Resources;
using Latiprimere.Dialogs.Avalonia.Tests.Fakes;
using Latiprimere.Dialogs.Avalonia.Tests.Fixtures;
using Xunit;

namespace Latiprimere.Dialogs.Avalonia.Tests.Printing;

/// <summary>
/// The dialog without its window: finding printers, changing them, sending, failing, cancelling and remembering.
/// </summary>
/// <param name="headless">Runs each test on Avalonia's UI thread.</param>
public sealed class PrintDialogModelTests(HeadlessSessionFixture headless)
{
	/// <summary>The document's bytes.</summary>
	private static readonly byte[] Document = [1, 2, 3];

	/// <summary>What the dialog keeps from one time to the next.</summary>
	private readonly DialogMemory memory = new DialogMemory();

	/// <summary>Gets each failure, and what the user is told.</summary>
	public static TheoryData<Exception, string> Failures
	{
		get
		{
			return new TheoryData<Exception, string>
			{
				{ new PrinterUnreachableException("Why."), DialogStrings.FailureUnreachable },
				{ new PrintAuthenticationException("Why."), DialogStrings.FailureSignIn },
				{ new PrintCertificateException("Why."), DialogStrings.FailureCertificate },
				{ new PrinterNotFoundException("Why."), DialogStrings.FailureNotFound },
				{ new PrintSystemUnavailableException("Why."), DialogStrings.FailureNoPrintSystem },
				{ new NotSupportedException("Why."), DialogStrings.FailureRefused },
				{ new ArgumentException("Why.", "options"), DialogStrings.FailureRefused },
				{ new PrintException("Why."), DialogStrings.FailurePrinting },
				{ new IOException("Why."), DialogStrings.FailurePrinting },

				// The print system's own time-out, not the user's Cancel
				{ new TaskCanceledException("Why."), DialogStrings.FailurePrinting }
			};
		}
	}

	[Fact]
	public async Task GivenASlowSearchWhenStartedThenTheDefaultPrinterCanBeUsedBeforeItEnds()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			TaskCompletionSource search = new TaskCompletionSource();
			SkippedPrintSystem skipped = new SkippedPrintSystem { PrintSystemName = "CUPS", Exception = new PrintException("No answer.") };

			OfficeCatalog catalog = new OfficeCatalog(MakePrinter("lobby"), MakePrinter("office", true))
			{
				Searching = search.Task,
				Skipped = [skipped]
			};

			PrintDialogModel model = this.MakeModel(catalog);

			// Act
			Task started = model.StartAsync();
			await WaitAsync(() => model.CanChange);
			(bool, string?, int) early = (model.IsSearching, model.Selected?.Info.Id, model.Printers.Count);
			search.SetResult();
			await started;

			// Assert
			Assert.Equal((true, "test:office", 1), early);
			Assert.False(model.IsSearching);
			Assert.Equal(["test:office", "test:lobby"], model.Printers.Select(printer => printer.Info.Id));
			Assert.Same(model.Printers[0], model.Selected);
			Assert.Equal(DialogStrings.FormatPrintersSkipped("CUPS", "No answer."), model.ListProblem);
			Assert.Null(model.PrinterProblem);
		});
	}

	[Theory]
	[InlineData("test:lobby", false, "test:lobby")]
	[InlineData("test:lobby", true, "test:lobby")]
	[InlineData("test:gone", false, "test:office")]
	public async Task GivenAPrinterIdWhenStartedThenThatPrinterIsChosenOrTheDefaultWithANotice(string wanted, bool isMissed, string expected)
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			OfficeCatalog catalog = new OfficeCatalog(MakePrinter("office", true), MakePrinter("lobby"));
			catalog.Missed.UnionWith(isMissed ? [wanted] : []);
			this.memory.PrinterId = wanted;
			PrintDialogModel model = this.MakeModel(catalog);

			// Act
			await StartAsync(model);

			// Assert
			Assert.Equal(expected, model.Selected?.Info.Id);
			Assert.Contains(model.Selected, model.Printers);
			Assert.Equal(wanted == expected ? null : DialogStrings.PrinterGoneDefault, model.PrinterProblem?.Title);
			Assert.True(model.SubmitCommand.CanExecute(null));
		});
	}

	[Theory]
	[InlineData(null)]
	[InlineData("test:gone")]
	public async Task GivenNoDefaultPrinterWhenStartedThenTheUserHasToChoose(string? wanted)
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			this.memory.PrinterId = wanted;
			PrintDialogModel model = this.MakeModel(new OfficeCatalog(MakePrinter("office"), MakePrinter("lobby")));

			// Act
			await StartAsync(model);

			// Assert
			Assert.Null(model.Selected);
			Assert.Equal(2, model.Printers.Count);
			Assert.Equal(wanted is null ? null : DialogStrings.PrinterGone, model.PrinterProblem?.Title);
			Assert.False(model.SubmitCommand.CanExecute(null));
		});
	}

	[Fact]
	public async Task GivenAPrinterStillBeingReadWhenAnotherIsChosenThenTheLastOneIsUsed()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			TaskCompletionSource answer = new TaskCompletionSource();
			OfficePrinter slow = MakePrinter("slow", true);
			slow.Answering = answer.Task;
			PrintDialogModel model = this.MakeModel(new OfficeCatalog(slow, MakePrinter("lobby")));
			await model.StartAsync();
			bool wasReading = model.IsReading;

			// Act
			model.Selected = model.Printers[1];
			model.Selected = null;
			await model.Reading;
			answer.SetResult();
			await Task.Delay(20, TestContext.Current.CancellationToken);

			// Assert — a list forgetting its choice, as it does while its printers are replaced, changes nothing
			Assert.True(wasReading);
			Assert.Equal("test:lobby", model.Selected?.Info.Id);
			Assert.Equal("test:lobby", model.Facts?.Printer.Info.Id);
			Assert.False(model.IsReading);
		});
	}

	[Fact]
	public async Task GivenSettingsWhenAnotherPrinterIsLookedAtThenNothingIsLost()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			VendorOption ink = new VendorOption { Key = "ipp:ink", DisplayName = "Ink", Kind = VendorOptionKind.Text };
			PrinterCapabilities able = new PrinterCapabilities { DuplexModes = [DuplexMode.OneSided, DuplexMode.LongEdge], VendorOptions = [ink] };
			OfficePrinter office = MakePrinter("office", true, able);
			OfficePrinter lobby = MakePrinter("lobby", false, new PrinterCapabilities { DuplexModes = [DuplexMode.OneSided], VendorOptions = [ink] });
			PrintDialogModel model = this.MakeModel(new OfficeCatalog(office, lobby), OptionGroups.Usual | PrintOptionKinds.VendorOptions);
			await StartAsync(model);
			PrintForm first = model.Form!;
			first.Main.Sides.Selected = first.Main.Sides.Choices.First(choice => Equals(choice.Value, DuplexMode.LongEdge));
			first.VendorSettings.Settings[0].Text = "black";

			// Act
			model.Selected = model.Printers[1];
			await model.Reading;
			PrintForm second = model.Form!;
			string? notice = second.Notice;
			PrintOptions onLobby = second.Build().Options!;
			second.Main.Copies.Number = 3;
			model.Selected = model.Printers[0];
			await model.Reading;
			PrintOptions back = model.Form!.Build().Options!;

			// Assert
			Assert.NotNull(notice);
			Assert.Equal(DuplexMode.PrinterDefault, onLobby.Duplex);
			Assert.Empty(onLobby.VendorOptions);
			Assert.Equal((DuplexMode.LongEdge, 3, "black"), (back.Duplex, back.Copies, back.VendorOptions["ipp:ink"]));
		});
	}

	[Fact]
	public async Task GivenPagesTypedWrongWhenAnotherPrinterIsChosenThenTheyAreStillThereAndNothingPrints()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			OfficePrinter office = MakePrinter("office", true);
			OfficePrinter lobby = MakePrinter("lobby");
			PrintDialogModel model = this.MakeModel(new OfficeCatalog(office, lobby));
			await StartAsync(model);
			model.Form!.Main.Pages.Text = "1-3x";
			model.Form.Main.Copies.Number = 2;

			// Act — the copies were typed after the mistake
			model.Selected = model.Printers[1];
			await model.Reading;
			(string pages, decimal? copies) = (model.Form.Main.Pages.Text, model.Form.Main.Copies.Number);
			await model.SubmitCommand.ExecuteAsync(null);
			DialogMessage? message = model.Message;
			model.Form.Main.Pages.Text = "1-3";
			model.Selected = model.Printers[0];
			await model.Reading;

			// Assert
			Assert.Equal(("1-3x", 2), (pages, copies));
			Assert.NotNull(message);
			Assert.Empty(lobby.Submitted);
			Assert.Equal("1-3", model.Form.Main.Pages.Text);
		});
	}

	[Fact]
	public async Task GivenAPinTypedWrongWhenAnotherPrinterIsChosenThenTheUserIsTold()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			PrinterCapabilities able = new PrinterCapabilities { MaxReleasePinLength = 4 };

			PrintDialogModel model = this.MakeModel
			(
				new OfficeCatalog(MakePrinter("office", true, able), MakePrinter("lobby", false, able)),
				OptionGroups.Usual | PrintOptionKinds.ReleasePin
			);

			await StartAsync(model);
			model.Form!.Office.Pin.Text = "12345";

			// Act
			model.Selected = model.Printers[1];
			await model.Reading;

			// Assert — it would otherwise print without waiting for one
			string expected = DialogStrings.FormatNoticeMistyped(OptionNames.GetTitles(PrintOptionKinds.ReleasePin));
			Assert.Equal(new DialogMessage(expected), model.Message);
			Assert.Null(model.Form.Build().Options?.ReleasePin);
		});
	}

	[Fact]
	public async Task GivenNoPrintersWhenSearchedThenTheUserIsToldUntilThereIsOne()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			TaskCompletionSource searching = new TaskCompletionSource();
			PrintDialogModel none = this.MakeModel(new OfficeCatalog { Searching = searching.Task });
			Task started = none.StartAsync();
			string? whileSearching = none.ListProblem;

			// Act
			searching.SetResult();
			await started;
			TaskCompletionSource finding = new TaskCompletionSource();
			OfficeCatalog missed = new OfficeCatalog(MakePrinter("office", true)) { FindingDefault = finding.Task };
			missed.Missed.Add("test:office");
			PrintDialogModel one = this.MakeModel(missed);
			Task startedOne = one.StartAsync();
			await WaitAsync(() => one.ListProblem is not null);
			string? beforeFound = one.ListProblem;
			finding.SetResult();
			await startedOne;
			await one.Reading;

			// Assert — the default printer can be used even if the search misses it
			Assert.Null(whileSearching);
			Assert.Equal((DialogStrings.PrintersNone, DialogStrings.PrintersNone), (none.ListProblem, beforeFound));
			Assert.False(none.SubmitCommand.CanExecute(null));
			Assert.Equal((1, null), (one.Printers.Count, one.ListProblem));
		});
	}

	[Fact]
	public async Task GivenAPrinterThatCannotBeAskedWhenChosenThenItCanStillBeTried()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			OfficePrinter off = new OfficePrinter
			{
				Info = new PrinterInfo { Id = "test:off", Name = "Off", IsDefault = true },
				Failure = new PrinterUnreachableException("It is off.")
			};

			PrintDialogModel model = this.MakeModel(new OfficeCatalog(off));

			// Act
			await StartAsync(model);
			DialogMessage? problem = model.PrinterProblem;
			await model.SubmitCommand.ExecuteAsync(null);

			// Assert
			Assert.Equal(new DialogMessage(DialogStrings.FailureUnreachable, DialogStrings.FormatPrinterUnread("It is off.")), problem);
			Assert.True(model.Form!.Main.Paper.IsOffered);
			Assert.Single(off.Submitted);
			Assert.NotNull(model.Job);
		});
	}

	[Fact]
	public async Task GivenPrintersThatCannotBeFoundWhenSearchedForAgainThenTheyAre()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			OfficeCatalog catalog = new OfficeCatalog(MakePrinter("office", true))
			{
				Failure = new PrintSystemUnavailableException("The spooler is off.")
			};

			PrintDialogModel model = this.MakeModel(catalog);
			await StartAsync(model);
			string? problem = model.ListProblem;

			// Act
			catalog.Failure = null;
			await model.SearchCommand.ExecuteAsync(null);
			await model.Reading;
			catalog.Failure = new PrinterUnreachableException("It is off.");
			model.Selected = new PrinterEntry(new PrinterInfo { Id = "test:other", Name = "Other" }, false, false);
			await model.Reading;
			(string? Title, bool CanPrint) failed = (model.PrinterProblem?.Title, model.SubmitCommand.CanExecute(null));
			catalog.Failure = null;
			model.Selected = model.Printers[0];
			await model.Reading;

			// Assert
			Assert.Equal(DialogStrings.FormatPrintersNotFound("The spooler is off."), problem);
			Assert.Equal((DialogStrings.FailureUnreachable, false), failed);
			Assert.Null(model.ListProblem);
			Assert.Null(model.PrinterProblem);
			Assert.True(model.SubmitCommand.CanExecute(null));
		});
	}

	[Fact]
	public async Task GivenAWindowsPrinterWhenThePaperChangesThenItIsAskedWhereItCanPrint()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange — its capabilities give no areas, as a Windows queue's don't
			PrintableArea area = new PrintableArea { Size = MediaSize.A4, Margins = PageMargins.None, CanPrintBorderless = true };

			OfficePrinter printer = new OfficePrinter
			{
				Info = new PrinterInfo { Id = "test:photo", Name = "Photo", IsDefault = true },
				Capabilities = new PrinterCapabilities { DefaultMediaSize = MediaSize.A4, MediaSizes = [MediaSize.A4, MediaSize.A5] },
				Area = area
			};

			PrintDialogModel model = this.MakeModel(new OfficeCatalog(printer));

			// Act
			await StartAsync(model);
			await model.ReadingArea;
			PrintableArea? first = model.Form!.Area;
			model.Form.Main.Paper.Selected = model.Form.Main.Paper.Choices[^1];
			await model.ReadingArea;

			// Assert
			Assert.Equal(area, first);
			Assert.Equal(2, printer.AreaReads);
		});
	}

	[Fact]
	public async Task GivenADocumentWhenPrintedThenItIsSentAndItsStreamDisposed()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			List<MemoryStream> streams = [];
			List<PrintOptions> asked = [];

			PrintSource source = PrintSource.Create((options, _) =>
			{
				asked.Add(options);
				streams.Add(new MemoryStream(PrintDialogModelTests.Document));

				return Task.FromResult(PrintContent.FromPdf(streams[^1]));
			});

			OfficePrinter office = MakePrinter("office", true);
			PrintDialogModel model = this.MakeModel(new OfficeCatalog(office), source: source, options: new PrintOptions { JobName = "Invoice" });
			int closed = 0;
			model.CloseRequested += (sender, e) => closed++;
			await StartAsync(model);
			model.Form!.Main.Copies.Number = 2;

			// Act
			await model.SubmitCommand.ExecuteAsync(null);

			// Assert — the document is made for the default paper, and the job leaves the paper to the printer
			(byte[] document, PrintOptions options) = Assert.Single(office.Submitted);
			Assert.Equal(PrintDialogModelTests.Document, document);
			Assert.Equal(("Invoice", 2, null), (options.JobName, options.Copies, options.MediaSize));
			Assert.Equal(MediaSize.A4, Assert.Single(asked).MediaSize);
			Assert.All(streams, stream => Assert.False(stream.CanRead));
			Assert.NotNull(model.Job);
			Assert.Equal((1, "test:office"), (closed, this.memory.PrinterId));
		});
	}

	[Theory]
	[MemberData(nameof(PrintDialogModelTests.Failures))]
	public async Task GivenAFailureWhenPrintedThenItIsExplainedAndCanBeTriedAgain(Exception failure, string title)
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			OfficePrinter office = MakePrinter("office", true);
			office.Submitting = _ => throw failure;
			PrintDialogModel model = this.MakeModel(new OfficeCatalog(office));
			int closed = 0;
			model.CloseRequested += (sender, e) => closed++;
			await StartAsync(model);

			// Act
			await model.SubmitCommand.ExecuteAsync(null);
			(DialogMessage? Message, int Closed, bool CanChange) failed = (model.Message, closed, model.CanChange);
			model.Form!.Main.Copies.Number = 2;
			DialogMessage? afterChange = model.Message;
			office.Submitting = null;
			await model.SubmitCommand.ExecuteAsync(null);

			// Assert — the whole document is sent the second time too
			Assert.Equal((new DialogMessage(title, "Why."), 0, true), failed);
			Assert.Null(afterChange);
			Assert.Equal(PrintDialogModelTests.Document, office.Submitted[1].Document);
			Assert.Equal((true, 1), (model.Job is not null, closed));
		});
	}

	[Fact]
	public async Task GivenADocumentThatCannotBeMadeWhenPrintedThenThePrinterIsNotBlamed()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			OfficePrinter office = MakePrinter("office", true);
			PrintSource broken = PrintSource.Create((_, _) => throw new InvalidOperationException("The invoice is gone."));
			PrintDialogModel model = this.MakeModel(new OfficeCatalog(office), source: broken);
			await StartAsync(model);

			// Act
			await model.SubmitCommand.ExecuteAsync(null);

			// Assert
			Assert.Equal(new DialogMessage(DialogStrings.FailureDocument, "The invoice is gone."), model.Message);
			Assert.Empty(office.Submitted);
		});
	}

	[Fact]
	public async Task GivenAJobBeingSentWhenCancelledThenItIsStoppedAndTheDialogCloses()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			OfficePrinter office = MakePrinter("office", true);

			office.Submitting = async cancellationToken =>
			{
				await Task.Delay(Timeout.Infinite, cancellationToken);

				return new OfficeJob();
			};

			PrintDialogModel model = this.MakeModel(new OfficeCatalog(office));
			int closed = 0;
			model.CloseRequested += (sender, e) => closed++;
			await StartAsync(model);
			Task sending = model.SubmitCommand.ExecuteAsync(null);
			await WaitAsync(() => office.Submitted.Count > 0);
			(bool, bool, bool, int) before = (model.IsSending, model.CanChange, model.CanChoosePrinter, closed);

			// Act
			model.CancelCommand.Execute(null);
			(bool, bool) during = (model.IsCancelling, model.CancelCommand.CanExecute(null));
			await sending;

			// Assert
			Assert.Equal((true, false, false, 0), before);
			Assert.Equal((true, false), during);
			Assert.Equal((1, null, null), (closed, model.Job, model.Message));
			Assert.Null(this.memory.Choices);
		});
	}

	[Theory]
	[InlineData(true, false)]
	[InlineData(false, true)]
	[InlineData(null, true)]
	public async Task GivenAJobTakenAnywayWhenCancelledThenItIsCancelledOrTheAppIsToldOfIt(bool? canCancel, bool isReturned)
	{
		await headless.RunAsync(async () =>
		{
			// Arrange — a printer that had the whole job before the cancel reached it
			TaskCompletionSource taken = new TaskCompletionSource();
			OfficeJob job = new OfficeJob { CanCancel = canCancel };
			OfficePrinter office = MakePrinter("office", true);

			office.Submitting = async _ =>
			{
				await taken.Task;

				return job;
			};

			PrintDialogModel model = this.MakeModel(new OfficeCatalog(office));
			int closed = 0;
			model.CloseRequested += (sender, e) => closed++;
			await StartAsync(model);
			Task sending = model.SubmitCommand.ExecuteAsync(null);
			await WaitAsync(() => office.Submitted.Count > 0);

			// Act
			model.CancelCommand.Execute(null);
			taken.SetResult();
			await sending;

			// Assert
			Assert.Equal((canCancel == true, 1), (job.IsCancelled, closed));
			Assert.Same(isReturned ? job : null, model.Job);
		});
	}

	[Fact]
	public async Task GivenAWrongSettingWhenPrintedThenItIsShownUntilItIsPutRight()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			OfficePrinter office = MakePrinter("office", true, new PrinterCapabilities { MaxReleasePinLength = 8 });
			PrintDialogModel model = this.MakeModel(new OfficeCatalog(office), OptionGroups.Usual | PrintOptionKinds.ReleasePin);
			List<PrintOptionKinds> found = [];
			model.ProblemFound += (sender, e) => found.Add(e);
			await StartAsync(model);

			// Act
			model.Form!.Main.Pages.Text = "3-1";
			DialogMessage? whileTyping = model.Message;
			await model.SubmitCommand.ExecuteAsync(null);
			bool isMoreOpen = model.IsMoreOpen;
			DialogMessage? wrong = model.Message;
			model.Form.Main.Pages.Text = "1-3";
			DialogMessage? right = model.Message;
			model.Form.Office.Pin.Text = "12\t34";
			await model.SubmitCommand.ExecuteAsync(null);

			// Assert — under More settings, which is opened to show it
			Assert.Null(whileTyping);
			Assert.NotNull(wrong);
			Assert.Null(right);
			Assert.Equal([PrintOptionKinds.PageRanges, PrintOptionKinds.ReleasePin], found);
			Assert.Equal((false, true), (isMoreOpen, model.IsMoreOpen));
			Assert.Empty(office.Submitted);
		});
	}

	[Fact]
	public async Task GivenADialogThatOnlyChoosesWhenDoneThenNothingIsSent()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			OfficePrinter office = MakePrinter("office", true);
			PrintDialogModel model = this.MakeModel(new OfficeCatalog(office), isPrinting: false);
			await StartAsync(model);
			model.Form!.Main.Copies.Number = 4;

			// Act
			await model.SubmitCommand.ExecuteAsync(null);

			// Assert
			Assert.Same(office, model.Choice?.Printer);
			Assert.Equal(4, model.Choice?.Options.Copies);
			Assert.Empty(office.Submitted);
			Assert.Null(model.Job);
		});
	}

	[Fact]
	public async Task GivenADialogUsedBeforeWhenOpenedAgainThenItStartsFromTheLastChoicesButOneJobsOwn()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			PrinterCapabilities able = new PrinterCapabilities
			{
				DuplexModes = [DuplexMode.OneSided, DuplexMode.LongEdge],
				MaxReleasePinLength = 8,
				DefaultMediaSize = MediaSize.A4
			};

			OfficeCatalog catalog = new OfficeCatalog(MakePrinter("office", true), MakePrinter("lobby", false, able));
			PrintOptionKinds offered = OptionGroups.Usual | PrintOptionKinds.ReleasePin;
			PrintDialogModel first = this.MakeModel(catalog, offered);
			await StartAsync(first);
			first.Selected = first.Printers[1];
			await first.Reading;
			PrintForm form = first.Form!;
			form.Main.Sides.Selected = form.Main.Sides.Choices.First(choice => Equals(choice.Value, DuplexMode.LongEdge));
			form.Main.Pages.Text = "2";
			form.Main.Copies.Number = 5;
			form.Office.Pin.Text = "1234";
			await first.SubmitCommand.ExecuteAsync(null);

			// Act — the printers are shown at once, while they are looked for again
			TaskCompletionSource search = new TaskCompletionSource();
			catalog.Searching = search.Task;
			PrintDialogModel second = this.MakeModel(catalog, offered);
			Task started = second.StartAsync();
			int listed = second.Printers.Count;
			await second.Reading;
			PrintOptions options = second.Form!.Build().Options!;
			search.SetResult();
			await started;

			// Assert
			Assert.Equal((2, "test:lobby"), (listed, second.Selected?.Info.Id));
			Assert.Equal((DuplexMode.LongEdge, 1, null), (options.Duplex, options.Copies, options.ReleasePin));
			Assert.Empty(options.PageRanges);
			Assert.Null(this.memory.Choices?.ReleasePin);
		});
	}

	/// <summary>Makes a printer that prints on A4.</summary>
	private static OfficePrinter MakePrinter(string name, bool isDefault = false, PrinterCapabilities? capabilities = null)
	{
		return new OfficePrinter
		{
			Info = new PrinterInfo { Id = $"test:{name}", Name = name, IsDefault = isDefault },
			Capabilities = capabilities ?? new PrinterCapabilities { DefaultMediaSize = MediaSize.A4 }
		};
	}

	/// <summary>Finds the printers and reads the one chosen.</summary>
	private static async Task StartAsync(PrintDialogModel model)
	{
		await model.StartAsync();
		await model.Reading;
	}

	/// <summary>Waits for something another thread does. The fixture limits how long.</summary>
	private static async Task WaitAsync(Func<bool> condition)
	{
		while (!condition())
		{
			await Task.Delay(5, TestContext.Current.CancellationToken);
		}
	}

	/// <summary>Makes the dialog, for a PDF unless given another document.</summary>
	private PrintDialogModel MakeModel
	(
		OfficeCatalog    catalog,
		PrintOptionKinds offered    = OptionGroups.Usual,
		PrintSource?     source     = null,
		PrintOptions?    options    = null,
		bool             isPrinting = true
	)
	{
		return new PrintDialogModel(new PrintDialogSetup
		{
			Catalog = catalog,
			Source = source ?? PrintSource.FromContent(PrintContent.FromPdf(new MemoryStream(PrintDialogModelTests.Document))),
			Options = options ?? PrintOptions.Default,
			Offered = offered,
			IsPrinting = isPrinting,
			Memory = this.memory
		});
	}
}
