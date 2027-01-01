using Latiprimere.Rendering;
using Latiprimere.Scanning.Dialogs.Avalonia.Choices;
using Latiprimere.Scanning.Dialogs.Avalonia.Scans;
using Latiprimere.Scanning.Dialogs.Avalonia.Tests.Fakes;
using Latiprimere.Scanning.Dialogs.Avalonia.Tests.Fixtures;
using Xunit;

namespace Latiprimere.Scanning.Dialogs.Avalonia.Tests.Scans;

/// <summary>
/// <see cref="ScanDialogModel"/>: finding scanners, scanning, and every way that ends.
/// </summary>
/// <param name="headless">Runs each test on a UI thread.</param>
public sealed class ScanDialogModelTests(HeadlessSessionFixture headless)
{
	[Fact]
	public async Task GivenOneScannerWhenStartedThenItIsChosenAndRead()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			ScanDialogModel model = ScanDialogModelTests.MakeModel(new OfficeScannerCatalog(new OfficeScanner()));

			// Act
			await ScanDialogModelTests.StartAsync(model);

			// Assert
			Assert.Equal("Office", model.Selected?.Name);
			Assert.NotNull(model.Form);
			Assert.True(model.ScanCommand.CanExecute(null));
			Assert.False(model.DoneCommand.CanExecute(null));
			Assert.Equal((null, null, null), (model.ListProblem, model.ScannerProblem, model.Message));
		});
	}

	[Fact]
	public async Task GivenSeveralScannersWhenStartedThenTheUserChooses()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			ScanDialogModel model = ScanDialogModelTests.MakeModel
			(
				new OfficeScannerCatalog(new OfficeScanner(), new OfficeScanner("test:hall", "Hall"))
			);

			// Act
			await ScanDialogModelTests.StartAsync(model);
			(ScannerEntry?, bool) before = (model.Selected, model.ScanCommand.CanExecute(null));
			model.Selected = model.Scanners[1];
			await model.Reading;

			// Assert
			Assert.Equal((null, false), before);
			Assert.True(model.ScanCommand.CanExecute(null));
			Assert.Null(model.ScannerProblem);
		});
	}

	[Fact]
	public async Task GivenTheScannerUsedLastWhenTheSearchIsSlowThenItIsReadyBeforeIt()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			TaskCompletionSource search = new TaskCompletionSource();
			OfficeScannerCatalog catalog = new OfficeScannerCatalog(new OfficeScanner("test:hall", "Hall"), new OfficeScanner()) { Search = search.Task };
			ScanDialogModel model = ScanDialogModelTests.MakeModel(catalog, new ScanDialogMemory { ScannerId = "test:office" });

			// Act
			Task starting = model.StartAsync();
			await ScanDialogModelTests.WaitAsync(() => model.Form is not null);
			(string?, bool) early = (model.Selected?.Name, model.IsSearching);
			search.SetResult();
			await starting;

			// Assert
			Assert.Equal(("Office", true), early);
			Assert.Equal(["Hall", "Office"], model.Scanners.Select(entry => entry.Name));
			Assert.Equal("Office", model.Selected?.Name);
		});
	}

	[Fact]
	public async Task GivenTheScannerUsedLastWhenItIsGoneThenTheUserIsToldAndChooses()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			ScanDialogModel model = ScanDialogModelTests.MakeModel
			(
				new OfficeScannerCatalog(new OfficeScanner()),
				new ScanDialogMemory { ScannerId = "test:old" }
			);

			// Act
			await ScanDialogModelTests.StartAsync(model);

			// Assert
			Assert.Null(model.Selected);
			Assert.Equal("The scanner used before wasn't found. Choose another.", model.ScannerProblem?.Title);
		});
	}

	[Fact]
	public async Task GivenAScannerTheSearchMissesWhenItIsChosenThenItStays()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			OfficeScannerCatalog catalog = new OfficeScannerCatalog(new OfficeScanner(), new OfficeScanner("test:hall", "Hall"));
			catalog.Missed.Add("test:office");
			ScanDialogModel model = ScanDialogModelTests.MakeModel(catalog, new ScanDialogMemory { ScannerId = "test:office" });

			// Act
			await ScanDialogModelTests.StartAsync(model);
			await model.SearchCommand.ExecuteAsync(null);

			// Assert
			Assert.Equal(["Office", "Hall"], model.Scanners.Select(entry => entry.Name));
			Assert.Equal("Office", model.Selected?.Name);
			Assert.NotNull(model.Form);
		});
	}

	[Fact]
	public async Task GivenNoScannersWhenStartedThenItSaysSo()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			ScanDialogModel model = ScanDialogModelTests.MakeModel(new OfficeScannerCatalog());

			// Act
			await ScanDialogModelTests.StartAsync(model);

			// Assert
			Assert.StartsWith("No scanners were found.", model.ListProblem, StringComparison.Ordinal);
			Assert.False(model.ScanCommand.CanExecute(null));
		});
	}

	[Fact]
	public async Task GivenAScanSystemOrASearchThatFailsWhenStartedThenItIsNamed()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			OfficeScannerCatalog catalog = new OfficeScannerCatalog(new OfficeScanner())
			{
				Skipped = [new SkippedScanSystem { ScanSystemName = "eSCL", Exception = new ScanException("No network.") }]
			};

			ScanDialogModel model = ScanDialogModelTests.MakeModel(catalog);

			// Act
			await ScanDialogModelTests.StartAsync(model);
			string? skipped = model.ListProblem;
			catalog.SearchFailure = new InvalidOperationException("Broken.");
			await model.SearchCommand.ExecuteAsync(null);

			// Assert
			Assert.Equal("Scanners from eSCL aren't in the list. No network.", skipped);
			Assert.Equal("Scanners couldn't be looked for. Broken.", model.ListProblem);
			Assert.True(model.ScanCommand.CanExecute(null));
		});
	}

	[Fact]
	public async Task GivenAScannerThatFailedWhenSearchedAgainThenItIsReadAgain()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			OfficeScanner scanner = new OfficeScanner { ReadFailure = new ScannerUnreachableException("Off.") };
			ScanDialogModel model = ScanDialogModelTests.MakeModel(new OfficeScannerCatalog(scanner));
			await ScanDialogModelTests.StartAsync(model);
			(DialogMessage?, ScanForm?) before = (model.ScannerProblem, model.Form);
			scanner.ReadFailure = null;

			// Act
			await model.SearchCommand.ExecuteAsync(null);
			await model.Reading;

			// Assert
			Assert.Equal((new DialogMessage("The scanner can't be reached.", "Off."), null), before);
			Assert.Null(model.ScannerProblem);
			Assert.True(model.ScanCommand.CanExecute(null));
		});
	}

	[Fact]
	public async Task GivenAScannerWithoutJpegWhenChosenThenItIsRefused()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			OfficeScanner scanner = new OfficeScanner
			{
				Capabilities = new ScannerCapabilities { Flatbed = OfficeScanner.Glass with { Formats = [ScanFormat.Pdf] } }
			};

			ScanDialogModel model = ScanDialogModelTests.MakeModel(new OfficeScannerCatalog(scanner));

			// Act
			await ScanDialogModelTests.StartAsync(model);

			// Assert
			Assert.StartsWith("This scanner can't make JPEG images", model.ScannerProblem?.Title, StringComparison.Ordinal);
			Assert.False(model.ScanCommand.CanExecute(null));
		});
	}

	[Fact]
	public async Task GivenASlowScannerWhenAnotherIsChosenThenItsAnswerIsIgnoredAndTheChoicesGoAlong()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			TaskCompletionSource answer = new TaskCompletionSource();
			OfficeScanner slow = new OfficeScanner
			{
				Answer       = answer.Task,
				Capabilities = new ScannerCapabilities { Feeder = OfficeScanner.SheetFeeder }
			};

			OfficeScanner quick = new OfficeScanner("test:hall", "Hall");
			ScanDialogModel model = ScanDialogModelTests.MakeModel(new OfficeScannerCatalog(quick, slow));
			await ScanDialogModelTests.StartAsync(model);
			model.Selected = model.Scanners[0];
			await model.Reading;
			ScanSetting resolution = model.Form!.Resolution; // It has just been read
			resolution.Selected = resolution.Choices.Single(choice => 600.Equals(choice.Value));

			// Act
			model.Selected = model.Scanners[1];
			(bool, bool) reading = (model.IsReading, model.ScanCommand.CanExecute(null));
			model.Selected = model.Scanners[0];
			await model.Reading;
			answer.SetResult();
			await Task.Delay(50, TestContext.Current.CancellationToken);

			// Assert
			Assert.Equal((true, false), reading);
			Assert.False(model.IsReading);
			Assert.Equal((ScanSource.Flatbed, 600), (model.Form?.Build().Source, model.Form?.Build().Resolution));
		});
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task GivenASettingChangedWhileAnotherScannerIsReadWhenItAnswersThenTheChangeIsKept(bool failsFirst)
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			TaskCompletionSource answer = new TaskCompletionSource();
			OfficeScanner slow = new OfficeScanner { Answer = answer.Task, ReadFailure = failsFirst ? new ScanException("Off") : null };
			ScanDialogModel model = ScanDialogModelTests.MakeModel(new OfficeScannerCatalog(new OfficeScanner("test:hall", "Hall"), slow));
			await ScanDialogModelTests.StartAsync(model);
			model.Selected = model.Scanners[0];
			await model.Reading;
			model.Selected = model.Scanners[1];
			ScanSetting resolution = model.Form!.Resolution; // The first scanner's is still shown

			// Act
			resolution.Selected = resolution.Choices.Single(choice => 600.Equals(choice.Value));
			answer.SetResult();
			await model.Reading;

			if (failsFirst)
			{
				model.Selected = model.Scanners[0];
				await model.Reading;
			}

			// Assert
			Assert.Equal(600, model.Form?.Build().Resolution);
		});
	}

	[Fact]
	public async Task GivenSeveralScansWhenDoneThenTheAppGetsThePagesAsTheUserLeftThem()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			OfficeScanner scanner = new OfficeScanner();
			OfficeScanJob first = new OfficeScanJob { Pages = [OfficeScanJob.MakePage(1), OfficeScanJob.MakePage(2)] };
			scanner.Scans.Enqueue(first);
			scanner.Scans.Enqueue(new OfficeScanJob { Pages = [OfficeScanJob.MakePage(3)] });
			ScanDialogModel model = ScanDialogModelTests.MakeModel(new OfficeScannerCatalog(scanner));
			await ScanDialogModelTests.StartAsync(model);
			int closed = 0;
			model.CloseRequested += (_, _) => closed++;

			// Act
			await model.ScanCommand.ExecuteAsync(null);
			int? shownFirst = model.Pages.Selected?.Number;
			await model.ScanCommand.ExecuteAsync(null);
			int? shownNext = model.Pages.Selected?.Number;
			model.Pages.TurnRightCommand.Execute(null);
			model.Pages.MoveEarlierCommand.Execute(null);
			model.Pages.Selected = model.Pages.Items[0];
			model.Pages.DeleteCommand.Execute(null);
			model.DoneCommand.Execute(null);

			// Assert
			Assert.Equal((1, 3), (shownFirst, shownNext));
			Assert.True(first.IsDisposed);
			Assert.Equal(1, closed);
			Assert.NotNull(model.Result);
			Assert.Equal([OfficeScanJob.MakePage(3), OfficeScanJob.MakePage(2)], model.Result.Select(page => page.Jpeg.ToArray()));
			Assert.Equal([RasterRotation.Clockwise90, RasterRotation.None], model.Result.Select(page => page.Rotation));
			Assert.All(model.Result, page => Assert.Equal(300, page.Resolution));
			Assert.Empty(model.Pages.Items);
		});
	}

	[Fact]
	public async Task GivenADialogThatIsDoneWhenOpenedAgainThenItStartsWithTheSameScannerAndSettings()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			OfficeScannerCatalog catalog = new OfficeScannerCatalog(new OfficeScanner("test:hall", "Hall"), new OfficeScanner());
			ScanDialogMemory memory = new ScanDialogMemory();
			ScanDialogModel model = ScanDialogModelTests.MakeModel(catalog, memory);
			await ScanDialogModelTests.StartAsync(model);
			model.Selected = model.Scanners[1];
			await model.Reading;
			ScanForm form = model.Form!; // It has just been read
			form.Paper.Selected = form.Paper.Choices[^1];
			form.Resolution.Selected = form.Resolution.Choices[0];
			await model.ScanCommand.ExecuteAsync(null);
			model.DoneCommand.Execute(null);

			// Act
			ScanDialogModel again = ScanDialogModelTests.MakeModel(catalog, memory);
			await ScanDialogModelTests.StartAsync(again);

			// Assert
			Assert.Equal("test:office", memory.ScannerId);
			Assert.Equal("Office", again.Selected?.Name);
			Assert.Equal((null, 75), (again.Form?.Build().MediaSize, again.Form?.Build().Resolution));
			Assert.Empty(again.Pages.Items);
		});
	}

	[Fact]
	public async Task GivenTheAppsOptionsWhenStartedThenThePaperIsTheUsualOneUnlessItGivesOne()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			ScanDialogModel usual = ScanDialogModelTests.MakeModel(new OfficeScannerCatalog(new OfficeScanner()));
			ScanDialogModel given = ScanDialogModelTests.MakeModel
			(
				new OfficeScannerCatalog(new OfficeScanner()),
				options: new ScanOptions { MediaSize = MediaSize.A5 }
			);

			// Act
			await ScanDialogModelTests.StartAsync(usual);
			await ScanDialogModelTests.StartAsync(given);

			// Assert
			Assert.Equal(UsualPaper.GetForThisComputer(), usual.Form?.Build().MediaSize);
			Assert.Equal(MediaSize.A5, given.Form?.Build().MediaSize);
		});
	}

	[Fact]
	public async Task GivenAJamWhenScanningThenThePagesBeforeItStayAndTheRestCanBeScanned()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			OfficeScanner scanner = new OfficeScanner();

			OfficeScanJob jammed = new OfficeScanJob
			{
				Pages          = [OfficeScanJob.MakePage(1), OfficeScanJob.MakePage(2)],
				Failure        = new ScanException("Jam.") { Reason = ScanFailureReason.FeederJam },
				DisposeFailure = new ScanException("Still jammed.")
			};

			scanner.Scans.Enqueue(jammed);
			ScanDialogModel model = ScanDialogModelTests.MakeModel(new OfficeScannerCatalog(scanner));
			await ScanDialogModelTests.StartAsync(model);

			// Act
			await model.ScanCommand.ExecuteAsync(null);
			DialogMessage? message = model.Message;
			int before = model.Pages.Items.Count;
			await model.ScanCommand.ExecuteAsync(null);

			// Assert
			Assert.Equal("Paper is stuck in the feeder.", message?.Title);
			Assert.EndsWith("The pages scanned before that are kept.", message?.Detail, StringComparison.Ordinal);
			Assert.Equal((2, 3), (before, model.Pages.Items.Count));
			Assert.True(jammed.IsDisposed);
			Assert.Null(model.Message);
		});
	}

	[Fact]
	public async Task GivenAFailureBeforeAnyPageWhenScanningThenItDoesNotSayPagesAreKept()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			OfficeScanner scanner = new OfficeScanner();
			scanner.Scans.Enqueue(new ScanException("Empty.") { Reason = ScanFailureReason.FeederEmpty });
			scanner.Scans.Enqueue(new OfficeScanJob { Pages = [] });
			ScanDialogModel model = ScanDialogModelTests.MakeModel(new OfficeScannerCatalog(scanner));
			await ScanDialogModelTests.StartAsync(model);

			// Act
			await model.ScanCommand.ExecuteAsync(null);
			DialogMessage? empty = model.Message;
			await model.ScanCommand.ExecuteAsync(null);

			// Assert
			Assert.Equal(new DialogMessage("There is no paper in the feeder.", "Put paper in it, or scan from the glass."), empty);
			Assert.Equal(new DialogMessage("The scanner gave no pages."), model.Message);
			Assert.False(model.DoneCommand.CanExecute(null));
		});
	}

	[Theory]
	[InlineData(3, true)]
	[InlineData(4, false)]
	public async Task GivenABusyScannerWhenScanningThenItIsAskedAgainForAWhile(int busyAnswers, bool scans)
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			OfficeScanner scanner = new OfficeScanner();

			for (int answer = 0; answer < busyAnswers; answer++)
			{
				scanner.Scans.Enqueue(new ScanException("Busy.") { Reason = ScanFailureReason.ScannerBusy });
			}

			ScanDialogModel model = ScanDialogModelTests.MakeModel(new OfficeScannerCatalog(scanner));
			await ScanDialogModelTests.StartAsync(model);
			List<string> progress = [];

			model.PropertyChanged += (_, args) =>
			{
				if (args.PropertyName == nameof(model.ProgressText) && model.IsScanning)
				{
					progress.Add(model.ProgressText);
				}
			};

			// Act
			await model.ScanCommand.ExecuteAsync(null);

			// Assert — it asks again 3 times
			Assert.Equal(4, scanner.Asked.Count);
			Assert.Equal(scans ? 1 : 0, model.Pages.Items.Count);
			Assert.Equal(scans ? null : "The scanner is busy.", model.Message?.Title);
			Assert.Contains("The scanner is busy. Trying again…", progress);
			Assert.False(model.IsWaiting);
		});
	}

	[Fact]
	public async Task GivenAScanWhenCancelledThenTheScannerIsStoppedAndThePagesStay()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			TaskCompletionSource release = new TaskCompletionSource();
			OfficeScanner scanner = new OfficeScanner();
			OfficeScanJob slow = new OfficeScanJob { Hangs = true, Release = release.Task };
			scanner.Scans.Enqueue(slow);
			ScanDialogModel model = ScanDialogModelTests.MakeModel(new OfficeScannerCatalog(scanner));
			await ScanDialogModelTests.StartAsync(model);
			model.ScanCommand.Execute(null);
			await ScanDialogModelTests.WaitAsync(() => model.Pages.Items.Count == 1);
			string scanning = model.ProgressText;
			(bool, bool, bool) during = (model.DoneCommand.CanExecute(null), model.SearchCommand.CanExecute(null), model.CanChange);

			// Act
			model.CancelCommand.Execute(null);
			await Task.Delay(30, TestContext.Current.CancellationToken);
			(bool, string, bool) stopping = (model.IsScanning, model.ProgressText, model.CancelCommand.CanExecute(null));
			release.SetResult();
			await model.Scanning;

			// Assert
			Assert.Equal("Scanning page 2…", scanning);
			Assert.Equal((false, false, false), during);
			Assert.Equal((true, "Stopping the scanner…", false), stopping);
			Assert.True(slow.IsDisposed);
			Assert.Equal((false, 1, null), (model.IsScanning, model.Pages.Items.Count, model.Message));
			Assert.True(model.DoneCommand.CanExecute(null));
			Assert.False(model.IsAskingToDiscard);
		});
	}

	[Fact]
	public async Task GivenABusyScannerWhenCancelledThenItIsNotAskedAgain()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			OfficeScanner scanner = new OfficeScanner();
			scanner.Scans.Enqueue(new ScanException("Busy.") { Reason = ScanFailureReason.ScannerBusy });
			ScanDialogModel model = ScanDialogModelTests.MakeModel(new OfficeScannerCatalog(scanner), busyInterval: TimeSpan.FromMinutes(1));
			await ScanDialogModelTests.StartAsync(model);
			model.ScanCommand.Execute(null);
			await ScanDialogModelTests.WaitAsync(() => model.IsWaiting);

			// Act
			model.CancelCommand.Execute(null);
			await model.Scanning;

			// Assert
			Assert.Single(scanner.Asked);
			Assert.Null(model.Message);
			Assert.False(model.IsWaiting);
		});
	}

	[Fact]
	public async Task GivenPagesWhenCancelledThenTheUserIsAskedFirst()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			ScanDialogModel model = ScanDialogModelTests.MakeModel(new OfficeScannerCatalog(new OfficeScanner()));
			await ScanDialogModelTests.StartAsync(model);
			await model.ScanCommand.ExecuteAsync(null);
			int closed = 0;
			model.CloseRequested += (_, _) => closed++;

			// Act
			model.CancelCommand.Execute(null);
			(bool, int) asked = (model.IsAskingToDiscard, closed);
			model.KeepCommand.Execute(null);
			(bool, int, int) kept = (model.IsAskingToDiscard, closed, model.Pages.Items.Count);
			model.Abandon();
			model.DiscardCommand.Execute(null);

			// Assert
			Assert.Equal((true, 0), asked);
			Assert.Equal((false, 0, 1), kept);
			Assert.Equal(1, closed);
			Assert.Null(model.Result);
			Assert.Empty(model.Pages.Items);
		});
	}

	[Fact]
	public async Task GivenNoPagesWhenCancelledThenItCloses()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			ScanDialogModel model = ScanDialogModelTests.MakeModel(new OfficeScannerCatalog(new OfficeScanner()));
			await ScanDialogModelTests.StartAsync(model);
			int closed = 0;
			model.CloseRequested += (_, _) => closed++;

			// Act
			model.CancelCommand.Execute(null);

			// Assert
			Assert.Equal((1, false), (closed, model.IsAskingToDiscard));
		});
	}

	[Theory]
	[InlineData(false, 0, true)]
	[InlineData(true, 1, false)]
	public async Task GivenAScanWhenTheWindowIsClosedThenOnlyTheAppIsNotAsked(bool isByApp, int expectedClosed, bool isAsked)
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			OfficeScanner scanner = new OfficeScanner();
			OfficeScanJob slow = new OfficeScanJob { Hangs = true };
			scanner.Scans.Enqueue(slow);
			ScanDialogModel model = ScanDialogModelTests.MakeModel(new OfficeScannerCatalog(scanner));
			await ScanDialogModelTests.StartAsync(model);
			bool wasFree = false;
			int closed = 0;

			model.CloseRequested += (_, _) =>
			{
				closed++;
				wasFree = slow.IsDisposed;
			};

			model.ScanCommand.Execute(null);
			await ScanDialogModelTests.WaitAsync(() => model.Pages.Items.Count == 1);

			// Act
			if (isByApp)
			{
				model.AbandonForApp();
			}
			else
			{
				model.Abandon();
			}

			await model.Scanning;

			// Assert
			Assert.Equal((expectedClosed, isAsked, isByApp), (closed, model.IsAskingToDiscard, wasFree));
			Assert.True(slow.IsDisposed);
		});
	}

	[Theory]
	[InlineData(0, 2)]
	[InlineData(-1, 1)]
	public async Task GivenPagesThatTakeTooMuchWhenScanningThenItStopsAndKeepsThoseBefore(int moreRoom, int expectedPages)
	{
		await headless.RunAsync(async () =>
		{
			// Arrange — room for exactly two pages, or a byte less
			byte[][] pages = [OfficeScanJob.MakePage(1), OfficeScanJob.MakePage(2), OfficeScanJob.MakePage(3)];
			OfficeScanner scanner = new OfficeScanner();
			OfficeScanJob large = new OfficeScanJob { Pages = pages };
			scanner.Scans.Enqueue(large);

			ScanDialogModel model = ScanDialogModelTests.MakeModel
			(
				new OfficeScannerCatalog(scanner),
				maxTotalBytes: pages[0].Length + pages[1].Length + moreRoom
			);

			await ScanDialogModelTests.StartAsync(model);

			// Act
			await model.ScanCommand.ExecuteAsync(null);

			// Assert
			Assert.Equal(expectedPages, model.Pages.Items.Count);
			Assert.Equal("The scan was stopped, as the pages would together take more than 0 MB.", model.Message?.Title);
			Assert.True(large.IsDisposed);
			Assert.True(model.DoneCommand.CanExecute(null));
		});
	}

	[Fact]
	public async Task GivenAPageThatIsNoUsableJpegWhenScanningThenItIsLeftOut()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange — garbage, then a PDF
			OfficeScanner scanner = new OfficeScanner();
			scanner.Scans.Enqueue(new OfficeScanJob { Pages = [OfficeScanJob.MakePage(1), [1, 2, 3]] });
			scanner.Scans.Enqueue(new OfficeScanJob { Format = ScanFormat.Pdf });
			ScanDialogModel model = ScanDialogModelTests.MakeModel(new OfficeScannerCatalog(scanner));
			await ScanDialogModelTests.StartAsync(model);

			// Act
			await model.ScanCommand.ExecuteAsync(null);
			DialogMessage? damaged = model.Message;
			await model.ScanCommand.ExecuteAsync(null);

			// Assert
			Assert.Equal("Scanning failed.", damaged?.Title);
			Assert.StartsWith("Page 2 is damaged", damaged?.Detail, StringComparison.Ordinal);
			Assert.Equal("The scanner sent something other than a JPEG image.", model.Message?.Detail);
			Assert.Single(model.Pages.Items);
		});
	}

	[Theory]
	[InlineData(0xC0, false)]
	[InlineData(0xC2, true)]
	public async Task GivenAProgressivePageWhenScannedThenItIsKnownToTakeMoreMemory(byte frame, bool expected)
	{
		await headless.RunAsync(async () =>
		{
			// Arrange — only its header is read here
			byte[] jpeg = OfficeScanJob.MakePage(1);
			jpeg[jpeg.AsSpan().IndexOf([(byte)0xFF, (byte)0xC0]) + 1] = frame;
			OfficeScanner scanner = new OfficeScanner();
			scanner.Scans.Enqueue(new OfficeScanJob { Pages = [jpeg] });
			ScanDialogModel model = ScanDialogModelTests.MakeModel(new OfficeScannerCatalog(scanner));
			await ScanDialogModelTests.StartAsync(model);

			// Act
			await model.ScanCommand.ExecuteAsync(null);

			// Assert
			Assert.Equal(expected, Assert.Single(model.Pages.Items).HasSeveralScans);
		});
	}

	[Fact]
	public async Task GivenAClosedDialogWhenStillSearchingAndScanningThenBothStop()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			OfficeScanner scanner = new OfficeScanner();
			OfficeScanJob slow = new OfficeScanJob { Hangs = true };
			scanner.Scans.Enqueue(slow);
			OfficeScannerCatalog catalog = new OfficeScannerCatalog(scanner) { Search = new TaskCompletionSource().Task };
			ScanDialogModel model = ScanDialogModelTests.MakeModel(catalog, new ScanDialogMemory { ScannerId = "test:office" });
			Task starting = model.StartAsync();
			await ScanDialogModelTests.WaitAsync(() => model.ScanCommand.CanExecute(null));
			model.ScanCommand.Execute(null);

			// Act
			model.Stop();
			await starting;
			await model.Scanning;

			// Assert
			Assert.Null(model.ListProblem);
			Assert.False(model.IsScanning);
		});
	}

	/// <summary>Makes a dialog's logic that waits a moment, and 3 times, for a busy scanner.</summary>
	private static ScanDialogModel MakeModel
	(
		OfficeScannerCatalog catalog,
		ScanDialogMemory?    memory        = null,
		ScanOptions?         options       = null,
		long                 maxTotalBytes = ScanDialogSetup.DefaultMaxTotalBytes,
		TimeSpan?            busyInterval  = null
	)
	{
		return new ScanDialogModel(new ScanDialogSetup
		{
			Catalog       = catalog,
			Maker         = new FakePageMaker(),
			Memory        = memory ?? new ScanDialogMemory(),
			Options       = options ?? ScanOptions.Default,
			MaxTotalBytes = maxTotalBytes,
			BusyRetries   = 3,
			BusyInterval  = busyInterval ?? TimeSpan.FromMilliseconds(5)
		});
	}

	/// <summary>Finds the scanners, and reads the one chosen.</summary>
	private static async Task StartAsync(ScanDialogModel model)
	{
		await model.StartAsync();
		await model.Reading;
	}

	/// <summary>Waits until something is so.</summary>
	private static async Task WaitAsync(Func<bool> condition)
	{
		while (!condition())
		{
			await Task.Delay(5, TestContext.Current.CancellationToken);
		}
	}
}
