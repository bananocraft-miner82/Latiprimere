using Latiprimere.Rendering;
using Latiprimere.Scanning.Dialogs.Avalonia.Scans;
using Latiprimere.Scanning.Dialogs.Avalonia.Tests.Fakes;
using Latiprimere.Scanning.Dialogs.Avalonia.Tests.Fixtures;
using Xunit;

namespace Latiprimere.Scanning.Dialogs.Avalonia.Tests.Scans;

/// <summary>
/// <see cref="ScanDialogModel"/> with both sides and a feeder that does one at a time (ADR 0102).
/// </summary>
/// <remarks>The pages are numbered as in the document: the fronts are 1, 3 and 5, and their backs 2, 4 and 6.</remarks>
/// <param name="headless">Runs each test on a UI thread.</param>
public sealed class TwoPassScanTests(HeadlessSessionFixture headless)
{
	[Theory]
	[InlineData("1", "2", "1 2")]
	[InlineData("1 3", "4 2", "1 2 3 4")]
	[InlineData("1 3 5", "6 4 2", "1 2 3 4 5 6")]
	public async Task GivenAStackPutBackAsAWholeWhenBothPassesAreScannedThenEachBackIsBehindItsFront(string fronts, string backs, string expected)
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			OfficeScanner scanner = TwoPassScanTests.MakeScanner(fronts, backs);
			ScanDialogModel model = await TwoPassScanTests.OpenAsync(scanner);

			// Act
			await model.ScanCommand.ExecuteAsync(null);
			(TwoPassStep, string, string?) between = (model.TwoPass, model.ScanText, model.Prompt?.Title);
			await model.ScanCommand.ExecuteAsync(null);

			// Assert
			Assert.Equal((TwoPassStep.Backs, "Scan the backs", "Now the backs."), between);
			Assert.Equal((TwoPassStep.InOrder, "Scan more", "Both sides are in order."), (model.TwoPass, model.ScanText, model.Prompt?.Title));
			Assert.StartsWith($"Sheets: {fronts.Split(' ').Length}.", model.Prompt?.Detail, StringComparison.Ordinal);
			Assert.Equal(expected, TwoPassScanTests.Describe(model));
			Assert.Same(model.Pages.Items[0], model.Pages.Selected);
			Assert.All(scanner.Asked, asked => Assert.Equal((ScanSource.Feeder, false), (asked.Source, asked.Duplex)));
			Assert.True(model.DoneCommand.CanExecute(null));
		});
	}

	[Fact]
	public async Task GivenTheFrontsWhenTheBacksAreStillToComeThenNothingThatWouldUndoThePairsCanBeDone()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			ScanDialogModel model = await TwoPassScanTests.OpenAsync(TwoPassScanTests.MakeScanner("1 3"));

			// Act
			await model.ScanCommand.ExecuteAsync(null);

			// Assert
			Assert.Equal("Pages scanned: 2", model.StatusText);
			Assert.Equal((false, true), (model.CanChange, model.Pages.IsLocked));
			Assert.False(model.DoneCommand.CanExecute(null));
			Assert.False(model.SearchCommand.CanExecute(null));
			Assert.False(model.ScanBacksCommand.CanExecute(null)); // The main button does that
			Assert.False(model.TurnBacksCommand.CanExecute(null));
			Assert.True(model.LeaveBacksCommand.CanExecute(null));
			Assert.True(model.Pages.TurnLeftCommand.CanExecute(null));
		});
	}

	[Fact]
	public async Task GivenAStackWhenItIsInOrderThenTheEvenPagesAreItsBacksAndNotBefore()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			ScanDialogModel model = await TwoPassScanTests.OpenAsync(TwoPassScanTests.MakeScanner("1 3", "4 2"));
			await model.ScanCommand.ExecuteAsync(null);
			(bool, bool) between = (model.CanTurnSome, model.TurnEvensLeftCommand.CanExecute(null));
			List<string?> changed = [];
			model.PropertyChanged += (_, args) => changed.Add(args.PropertyName);

			// Act — twice, which turns them upside down
			await model.ScanCommand.ExecuteAsync(null);
			model.TurnEvensLeftCommand.Execute(null);
			model.TurnEvensLeftCommand.Execute(null);

			// Assert
			Assert.Equal((false, false), between);
			Assert.Contains(nameof(model.CanTurnSome), changed);
			Assert.Equal("1 2u 3 4u", TwoPassScanTests.Describe(model));
			Assert.Equal("Pages turned left: 2", model.StatusText);
			Assert.True(model.TurnBacksCommand.CanExecute(null)); // Nothing was moved
		});
	}

	[Fact]
	public async Task GivenTheFrontsWhenTheBacksAreLeftOutThenTheyAreThePages()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			ScanDialogModel model = await TwoPassScanTests.OpenAsync(TwoPassScanTests.MakeScanner("1 3"));
			await model.ScanCommand.ExecuteAsync(null);
			string text = model.LeaveBacksText;

			// Act
			model.LeaveBacksCommand.Execute(null);

			// Assert
			Assert.Equal("Leave out the backs", text);
			Assert.Equal((TwoPassStep.None, null, true, false), (model.TwoPass, model.Prompt, model.CanChange, model.Pages.IsLocked));
			model.DoneCommand.Execute(null);
			Assert.Equal(2, model.Result?.Count);
		});
	}

	[Fact]
	public async Task GivenBacksInTheOtherOrderAndUpsideDownWhenPutRightThenTheNextStackComesOutRight()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			OfficeScanner scanner = TwoPassScanTests.MakeScanner("1 3 5", "2 4 6", "7 9", "8 10");
			ScanDialogModel model = await TwoPassScanTests.OpenAsync(scanner);
			await model.ScanCommand.ExecuteAsync(null);
			await model.ScanCommand.ExecuteAsync(null);
			string before = TwoPassScanTests.Describe(model);

			// Act
			model.ReverseBacksCommand.Execute(null);
			model.TurnBacksCommand.Execute(null);
			string after = TwoPassScanTests.Describe(model);
			await model.ScanCommand.ExecuteAsync(null);
			await model.ScanCommand.ExecuteAsync(null);

			// Assert — "u" is upside down
			Assert.Equal("1 6 3 4 5 2", before);
			Assert.Equal("1 2u 3 4u 5 6u", after);
			Assert.Equal("1 2u 3 4u 5 6u 7 8u 9 10u", TwoPassScanTests.Describe(model));
		});
	}

	[Fact]
	public async Task GivenBacksPutRightTwiceWhenDescribedThenTheyAreAsTheyWere()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			ScanDialogModel model = await TwoPassScanTests.OpenAsync(TwoPassScanTests.MakeScanner("1 3", "4 2"));
			await model.ScanCommand.ExecuteAsync(null);
			await model.ScanCommand.ExecuteAsync(null);

			// Act
			model.ReverseBacksCommand.Execute(null);
			model.TurnBacksCommand.Execute(null);
			model.ReverseBacksCommand.Execute(null);
			model.TurnBacksCommand.Execute(null);

			// Assert
			Assert.Equal("1 2 3 4", TwoPassScanTests.Describe(model));
		});
	}

	[Fact]
	public async Task GivenPagesInOrderWhenOneIsMovedOrDeletedThenTheBacksCanNoLongerBeReversed()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			ScanDialogModel model = await TwoPassScanTests.OpenAsync(TwoPassScanTests.MakeScanner("1 3", "4 2"));
			await model.ScanCommand.ExecuteAsync(null);
			await model.ScanCommand.ExecuteAsync(null);
			bool before = model.ReverseBacksCommand.CanExecute(null);

			// Act — a blank back, say
			model.Pages.Selected = model.Pages.Items[1];
			Assert.True(model.Pages.DeleteCommand.CanExecute(null));
			model.Pages.DeleteCommand.Execute(null);

			// Assert
			Assert.True(before);
			Assert.False(model.ReverseBacksCommand.CanExecute(null));
			Assert.Equal((TwoPassStep.None, null), (model.TwoPass, model.Prompt));
			Assert.Equal("1 3 4", TwoPassScanTests.Describe(model));
		});
	}

	[Theory]
	[InlineData("1 3 5", "6 4", "Scan the backs again")]
	[InlineData("1 3", "6 4 2", "Scan both sides again")]
	public async Task GivenOtherNumbersOfFrontsAndBacksWhenScannedThenNothingIsPairedAndTheUserIsTold(string fronts, string backs, string next)
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			ScanDialogModel model = await TwoPassScanTests.OpenAsync(TwoPassScanTests.MakeScanner(fronts, backs));
			await model.ScanCommand.ExecuteAsync(null);

			// Act
			await model.ScanCommand.ExecuteAsync(null);
			DialogMessage? prompt = model.Prompt;
			(string, string) buttons = (model.ScanText, model.LeaveBacksText);
			model.LeaveBacksCommand.Execute(null);

			// Assert
			Assert.Equal
			(
				$"The numbers of fronts ({fronts.Split(' ').Length}) and backs ({backs.Split(' ').Length}) differ, so they weren't put in order.",
				prompt?.Title
			);

			Assert.Equal((next, "Keep the pages as they are"), buttons);
			Assert.Equal($"{fronts} {backs}", TwoPassScanTests.Describe(model));
			Assert.True(model.DoneCommand.CanExecute(null));
		});
	}

	[Fact]
	public async Task GivenTooFewBacksWhenScannedAgainThenOnlyTheyAreReplacedAndNotBeforeANewOneIsThere()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange — the user forgets to put the stack back at first
			OfficeScanner scanner = TwoPassScanTests.MakeScanner("1 3 5", "6 4");
			scanner.Scans.Enqueue(new ScanException("The feeder is empty.") { Reason = ScanFailureReason.FeederEmpty });
			scanner.Scans.Enqueue(TwoPassScanTests.MakeJob("6 4 2"));
			ScanDialogModel model = await TwoPassScanTests.OpenAsync(scanner);
			await model.ScanCommand.ExecuteAsync(null);
			await model.ScanCommand.ExecuteAsync(null);

			// Act
			await model.ScanCommand.ExecuteAsync(null);
			(TwoPassStep, string) empty = (model.TwoPass, TwoPassScanTests.Describe(model));
			await model.ScanCommand.ExecuteAsync(null);

			// Assert
			Assert.Equal((TwoPassStep.BacksAgain, "1 3 5 6 4"), empty);
			Assert.Equal((TwoPassStep.InOrder, "1 2 3 4 5 6"), (model.TwoPass, TwoPassScanTests.Describe(model)));
			Assert.Equal(model.Pages.Items.Sum(page => page.Jpeg.Length), model.Pages.TotalBytes);
		});
	}

	[Fact]
	public async Task GivenAJamInEachPassWhenTheRestIsScannedThenAllComesOutInOrder()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			ScanException jam = new ScanException("Stuck.") { Reason = ScanFailureReason.FeederJam };
			OfficeScanner scanner = TwoPassScanTests.MakeScanner();
			scanner.Scans.Enqueue(TwoPassScanTests.MakeJob("1 3", jam));
			scanner.Scans.Enqueue(TwoPassScanTests.MakeJob("5"));
			scanner.Scans.Enqueue(TwoPassScanTests.MakeJob("6", jam));
			scanner.Scans.Enqueue(TwoPassScanTests.MakeJob("4 2"));
			ScanDialogModel model = await TwoPassScanTests.OpenAsync(scanner);

			// Act
			await model.ScanCommand.ExecuteAsync(null);
			(TwoPassStep, string, string?) first = (model.TwoPass, model.ScanText, model.Message?.Title);
			await model.ScanCommand.ExecuteAsync(null);
			TwoPassStep second = model.TwoPass;
			await model.ScanCommand.ExecuteAsync(null);
			(TwoPassStep, string, string?) third = (model.TwoPass, model.ScanText, model.Prompt?.Title);
			await model.ScanCommand.ExecuteAsync(null);

			// Assert
			Assert.Equal((TwoPassStep.Fronts, "Scan the rest of the fronts", "Paper is stuck in the feeder."), first);
			Assert.Equal(TwoPassStep.Backs, second);
			Assert.Equal((TwoPassStep.RestOfBacks, "Scan the rest of the backs", "The backs aren't finished."), third);
			Assert.Equal((TwoPassStep.InOrder, "1 2 3 4 5 6"), (model.TwoPass, TwoPassScanTests.Describe(model)));
		});
	}

	[Fact]
	public async Task GivenFrontsThatEndedEarlyWhenTheBacksAreScannedThenTheyArePairedWithThoseThere()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange — the first scan of the backs gives nothing
			OfficeScanner scanner = TwoPassScanTests.MakeScanner();
			scanner.Scans.Enqueue(TwoPassScanTests.MakeJob("1 3", new ScanException("Stopped.") { Reason = ScanFailureReason.ScannerStopped }));
			scanner.Scans.Enqueue(new ScanException("The feeder is empty.") { Reason = ScanFailureReason.FeederEmpty });
			scanner.Scans.Enqueue(TwoPassScanTests.MakeJob("4 2"));
			ScanDialogModel model = await TwoPassScanTests.OpenAsync(scanner);
			await model.ScanCommand.ExecuteAsync(null);

			// Act
			await model.ScanBacksCommand.ExecuteAsync(null);
			TwoPassStep empty = model.TwoPass;
			await model.ScanBacksCommand.ExecuteAsync(null);

			// Assert — with nothing scanned, the fronts can still be finished
			Assert.Equal(TwoPassStep.Fronts, empty);
			Assert.Equal("1 2 3 4", TwoPassScanTests.Describe(model));
		});
	}

	[Fact]
	public async Task GivenNoFrontsAtAllWhenTheScanFailsThenAnotherSettingCanBeChosen()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			OfficeScanner scanner = TwoPassScanTests.MakeScanner();
			scanner.Scans.Enqueue(new ScanException("The feeder is empty.") { Reason = ScanFailureReason.FeederEmpty });
			ScanDialogModel model = await TwoPassScanTests.OpenAsync(scanner);

			// Act
			await model.ScanCommand.ExecuteAsync(null);

			// Assert
			Assert.Equal("There is no paper in the feeder.", model.Message?.Title);
			Assert.Equal((TwoPassStep.None, true, false, "Scan"), (model.TwoPass, model.CanChange, model.Pages.IsLocked, model.ScanText));
		});
	}

	[Fact]
	public async Task GivenAScanOfTheBacksWhenStoppedThenTheRestCanFollowAndClosingAsksFirst()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			OfficeScanner scanner = TwoPassScanTests.MakeScanner("1 3");
			scanner.Scans.Enqueue(new OfficeScanJob { Pages = [OfficeScanJob.MakePage(4)], Hangs = true });
			ScanDialogModel model = await TwoPassScanTests.OpenAsync(scanner);
			await model.ScanCommand.ExecuteAsync(null);
			model.ScanCommand.Execute(null);

			while (model.Pages.Items.Count < 3)
			{
				await Task.Delay(5, TestContext.Current.CancellationToken);
			}

			// Act
			DialogMessage? during = model.Prompt;
			model.CancelCommand.Execute(null);
			await model.Scanning;
			TwoPassStep stopped = model.TwoPass;
			model.CancelCommand.Execute(null);

			// Assert
			Assert.Null(during);
			Assert.Equal((TwoPassStep.RestOfBacks, true), (stopped, model.IsAskingToDiscard));
		});
	}

	[Fact]
	public async Task GivenPagesFromBeforeWhenAStackIsScannedThenTheyStayWhereTheyAre()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange — a sheet on its own, and then a stack
			ScanDialogModel model = await TwoPassScanTests.OpenAsync(TwoPassScanTests.MakeScanner("9", "1 3", "4 2"));
			model.Form!.IsDuplex = false;
			await model.ScanCommand.ExecuteAsync(null);
			model.Form.IsDuplex = true;

			// Act
			await model.ScanCommand.ExecuteAsync(null);
			await model.ScanCommand.ExecuteAsync(null);

			// Assert
			Assert.Equal("9 1 2 3 4", TwoPassScanTests.Describe(model));
			Assert.Same(model.Pages.Items[1], model.Pages.Selected);
		});
	}

	[Fact]
	public async Task GivenAStackInOrderWhenAnotherIsScannedThenItIsPutInOrderOnItsOwn()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			ScanDialogModel model = await TwoPassScanTests.OpenAsync(TwoPassScanTests.MakeScanner("1 3", "4 2", "5 7", "8 6"));

			// Act
			for (int pass = 0; pass < 4; pass++)
			{
				await model.ScanCommand.ExecuteAsync(null);
			}

			// Assert
			Assert.Equal("1 2 3 4 5 6 7 8", TwoPassScanTests.Describe(model));
			Assert.StartsWith("Sheets: 2.", model.Prompt?.Detail, StringComparison.Ordinal);
		});
	}

	[Fact]
	public async Task GivenMoreBacksThanFrontsWhenTheirScanEndsEarlyThenTheyHaveToBeScannedAgain()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange — the rest of them can't make the numbers match
			OfficeScanner scanner = TwoPassScanTests.MakeScanner("1");
			scanner.Scans.Enqueue(TwoPassScanTests.MakeJob("4 2", new ScanException("Stuck.") { Reason = ScanFailureReason.FeederJam }));
			ScanDialogModel model = await TwoPassScanTests.OpenAsync(scanner);
			await model.ScanCommand.ExecuteAsync(null);

			// Act
			await model.ScanCommand.ExecuteAsync(null);

			// Assert
			Assert.Equal((TwoPassStep.BothAgain, "1 4 2"), (model.TwoPass, TwoPassScanTests.Describe(model)));
		});
	}

	[Fact]
	public async Task GivenNoMoreRoomWhenTheBacksAreScannedAgainThenThoseTheyReplaceMakeRoom()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange — room for exactly the pages of the first two passes
			long room = new[] { 1, 3, 6, 4, 2 }.Sum(number => (long)OfficeScanJob.MakePage(number).Length);
			ScanDialogModel model = await TwoPassScanTests.OpenAsync(TwoPassScanTests.MakeScanner("1 3", "6 4 2", "4 2"), room);
			await model.ScanCommand.ExecuteAsync(null);
			await model.ScanCommand.ExecuteAsync(null);

			// Act
			await model.ScanBacksCommand.ExecuteAsync(null);

			// Assert
			Assert.Equal((null, "1 2 3 4"), (model.Message, TwoPassScanTests.Describe(model)));
		});
	}

	[Fact]
	public async Task GivenNoRoomForTheBacksWhenScannedThenTheyAreNotPaired()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange — room for one back
			long room = new[] { 1, 3, 4 }.Sum(number => (long)OfficeScanJob.MakePage(number).Length);
			ScanDialogModel model = await TwoPassScanTests.OpenAsync(TwoPassScanTests.MakeScanner("1 3", "4 2"), room);
			await model.ScanCommand.ExecuteAsync(null);

			// Act
			await model.ScanCommand.ExecuteAsync(null);

			// Assert
			Assert.StartsWith("The scan was stopped", model.Message?.Title, StringComparison.Ordinal);
			Assert.Contains("so they are not in order", model.Message?.Detail, StringComparison.Ordinal);
			Assert.Equal((TwoPassStep.None, "1 3 4", true), (model.TwoPass, TwoPassScanTests.Describe(model), model.DoneCommand.CanExecute(null)));
		});
	}

	[Fact]
	public async Task GivenNoRoomForTheFrontsWhenScannedThenTheUserCanBeDoneWithThoseThere()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange — room for one front
			ScanDialogModel model = await TwoPassScanTests.OpenAsync(TwoPassScanTests.MakeScanner("1 3"), OfficeScanJob.MakePage(1).Length);

			// Act
			await model.ScanCommand.ExecuteAsync(null);

			// Assert
			Assert.StartsWith("The scan was stopped", model.Message?.Title, StringComparison.Ordinal);
			Assert.DoesNotContain("not in order", model.Message?.Detail, StringComparison.Ordinal);
			Assert.Equal((TwoPassStep.None, false, true), (model.TwoPass, model.Pages.IsLocked, model.DoneCommand.CanExecute(null)));
		});
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public async Task GivenAStackInOrderWhenTheNextScanGivesNothingThenItsBacksCanStillBeReversed(bool isDuplex)
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			OfficeScanner scanner = TwoPassScanTests.MakeScanner("1 3", "2 4");
			scanner.Scans.Enqueue(new ScanException("The feeder is empty.") { Reason = ScanFailureReason.FeederEmpty });
			scanner.Scans.Enqueue(TwoPassScanTests.MakeJob("5"));
			ScanDialogModel model = await TwoPassScanTests.OpenAsync(scanner);
			await model.ScanCommand.ExecuteAsync(null);
			await model.ScanCommand.ExecuteAsync(null);
			model.Form!.IsDuplex = isDuplex;

			// Act
			await model.ScanCommand.ExecuteAsync(null);
			(TwoPassStep, bool, string?) empty = (model.TwoPass, model.Pages.IsLocked, model.Message?.Title);
			model.ReverseBacksCommand.Execute(null);
			string reversed = TwoPassScanTests.Describe(model);
			await model.ScanCommand.ExecuteAsync(null);

			// Assert — once there is another page, it is too late
			Assert.Equal((TwoPassStep.InOrder, false, "There is no paper in the feeder."), empty);
			Assert.Equal("1 2 3 4", reversed);
			Assert.False(model.ReverseBacksCommand.CanExecute(null));
			Assert.Equal(isDuplex ? TwoPassStep.Backs : TwoPassStep.None, model.TwoPass);
		});
	}

	[Fact]
	public async Task GivenAStackInOrderWhenAPageIsDeletedDuringAScanThatGivesNothingThenItsBacksCanNoLongerBeReversed()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			OfficeScanner scanner = TwoPassScanTests.MakeScanner("1 3", "4 2");
			scanner.Scans.Enqueue(new OfficeScanJob { Pages = [], Hangs = true });
			ScanDialogModel model = await TwoPassScanTests.OpenAsync(scanner);
			await model.ScanCommand.ExecuteAsync(null);
			await model.ScanCommand.ExecuteAsync(null);
			model.Form!.IsDuplex = false;

			// Act
			model.ScanCommand.Execute(null);
			model.Pages.DeleteCommand.Execute(null);
			model.CancelCommand.Execute(null);
			await model.Scanning;

			// Assert
			Assert.Equal((TwoPassStep.None, "2 3 4"), (model.TwoPass, TwoPassScanTests.Describe(model)));
		});
	}

	[Fact]
	public async Task GivenAFrontMissingWhenBothSidesAreScannedAgainThenOnlyThatStackIsReplacedAndNotBeforeAPageIsThere()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange — a sheet from before, and room for it, the stack and nothing more
			long room = new[] { 9, 1, 5, 6, 4, 2 }.Sum(number => (long)OfficeScanJob.MakePage(number).Length);
			OfficeScanner scanner = TwoPassScanTests.MakeScanner("9", "1 5", "6 4 2");
			scanner.Scans.Enqueue(new ScanException("The feeder is empty.") { Reason = ScanFailureReason.FeederEmpty });
			scanner.Scans.Enqueue(TwoPassScanTests.MakeJob("1 3 5"));
			scanner.Scans.Enqueue(TwoPassScanTests.MakeJob("6 4 2"));
			ScanDialogModel model = await TwoPassScanTests.OpenAsync(scanner, room + OfficeScanJob.MakePage(3).Length);
			model.Form!.IsDuplex = false;
			await model.ScanCommand.ExecuteAsync(null);
			model.Form.IsDuplex = true;
			await model.ScanCommand.ExecuteAsync(null);
			await model.ScanCommand.ExecuteAsync(null);
			(string?, string) advice = (model.Prompt?.Detail, model.ScanBacksText);

			// Act
			await model.ScanCommand.ExecuteAsync(null);
			(TwoPassStep, string) empty = (model.TwoPass, TwoPassScanTests.Describe(model));
			await model.ScanCommand.ExecuteAsync(null);
			(TwoPassStep, string) fronts = (model.TwoPass, TwoPassScanTests.Describe(model));
			await model.ScanCommand.ExecuteAsync(null);

			// Assert
			Assert.Contains("while the fronts were scanned", advice.Item1, StringComparison.Ordinal);
			Assert.Equal("Scan the backs again", advice.Item2);
			Assert.Equal((TwoPassStep.BothAgain, "9 1 5 6 4 2"), empty);
			Assert.Equal((TwoPassStep.Backs, "9 1 3 5"), fronts);
			Assert.Equal((TwoPassStep.InOrder, "9 1 2 3 4 5 6"), (model.TwoPass, TwoPassScanTests.Describe(model)));
		});
	}

	[Fact]
	public async Task GivenMoreBacksThanFrontsWhenOnlyTheBacksAreScannedAgainThenThatWillDoToo()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange — a sheet too many was put back
			ScanDialogModel model = await TwoPassScanTests.OpenAsync(TwoPassScanTests.MakeScanner("1 3", "6 4 2", "4 2"));
			await model.ScanCommand.ExecuteAsync(null);
			await model.ScanCommand.ExecuteAsync(null);

			// Act
			bool isOffered = model.CanScanBacks && model.ScanBacksCommand.CanExecute(null);
			await model.ScanBacksCommand.ExecuteAsync(null);

			// Assert
			Assert.True(isOffered);
			Assert.Equal((TwoPassStep.InOrder, "1 2 3 4"), (model.TwoPass, TwoPassScanTests.Describe(model)));
		});
	}

	[Fact]
	public async Task GivenFrontsInTwoScansWhenTheyAreThereThenAllOfThemAreCounted()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			OfficeScanner scanner = TwoPassScanTests.MakeScanner();
			scanner.Scans.Enqueue(TwoPassScanTests.MakeJob("1 3", new ScanException("Stuck.") { Reason = ScanFailureReason.FeederJam }));
			scanner.Scans.Enqueue(TwoPassScanTests.MakeJob("5"));
			ScanDialogModel model = await TwoPassScanTests.OpenAsync(scanner);

			// Act
			await model.ScanCommand.ExecuteAsync(null);
			await model.ScanCommand.ExecuteAsync(null);

			// Assert
			Assert.Equal((TwoPassStep.Backs, "Pages scanned: 3"), (model.TwoPass, model.StatusText));
		});
	}

	[Fact]
	public async Task GivenAFrontTurnedByHandBetweenPassesWhenPairedThenOnlyItIsTurned()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			ScanDialogModel model = await TwoPassScanTests.OpenAsync(TwoPassScanTests.MakeScanner("1 3", "4 2"));
			await model.ScanCommand.ExecuteAsync(null);
			model.Pages.TurnRightCommand.Execute(null);

			// Act
			await model.ScanCommand.ExecuteAsync(null);
			model.DoneCommand.Execute(null);

			// Assert
			Assert.Equal(RasterRotation.Clockwise90, model.Result?[0].Rotation);
			Assert.Equal(RasterRotation.None, model.Result?[1].Rotation);
		});
	}

	/// <summary>Makes a scanner with a one-sided feeder, which gives these scans.</summary>
	private static OfficeScanner MakeScanner(params string[] scans)
	{
		OfficeScanner scanner = new OfficeScanner
		{
			Capabilities = new ScannerCapabilities { Flatbed = OfficeScanner.Glass, Feeder = OfficeScanner.SheetFeeder }
		};

		foreach (string pages in scans)
		{
			scanner.Scans.Enqueue(TwoPassScanTests.MakeJob(pages));
		}

		return scanner;
	}

	/// <summary>Makes a scan of these pages, which may then fail.</summary>
	private static OfficeScanJob MakeJob(string pages, Exception? failure = null)
	{
		return new OfficeScanJob { Pages = [.. pages.Split(' ').Select(int.Parse).Select(OfficeScanJob.MakePage)], Failure = failure };
	}

	/// <summary>Opens the dialog's logic on the scanner, with both sides chosen.</summary>
	private static async Task<ScanDialogModel> OpenAsync(OfficeScanner scanner, long maxTotalBytes = ScanDialogSetup.DefaultMaxTotalBytes)
	{
		ScanDialogModel model = new ScanDialogModel(new ScanDialogSetup
		{
			Catalog       = new OfficeScannerCatalog(scanner),
			Maker         = new FakePageMaker(),
			Memory        = new ScanDialogMemory(),
			Options       = new ScanOptions { Duplex = true },
			MaxTotalBytes = maxTotalBytes
		});

		await model.StartAsync();
		await model.Reading;

		return model;
	}

	/// <summary>Writes the pages in order by their numbers, with "u" behind each that is upside down.</summary>
	private static string Describe(ScanDialogModel model)
	{
		return string.Join(' ', model.Pages.Items.Select(page => $"{page.PixelHeight - 100}{(page.Rotation == RasterRotation.Half ? "u" : null)}"));
	}
}
