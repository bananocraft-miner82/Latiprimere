using Latiprimere.FakeEsclScanner;
using Latiprimere.Rendering;
using Latiprimere.Scanning.Dialogs.Avalonia.Pages;
using Latiprimere.Scanning.Dialogs.Avalonia.Scans;
using Latiprimere.Scanning.Dialogs.Avalonia.Tests.Fakes;
using Latiprimere.Scanning.Dialogs.Avalonia.Tests.Fixtures;
using Xunit;

namespace Latiprimere.Scanning.Dialogs.Avalonia.Tests.Scans;

/// <summary>
/// <see cref="ScanDialogModel"/>: adjusting pages, and making them again once the user is done (ADR 0103).
/// </summary>
/// <param name="headless">Runs each test on a UI thread.</param>
public sealed class PageToolsTests(HeadlessSessionFixture headless)
{
	/// <summary>Makes the pages again.</summary>
	private readonly FakePageMaker maker = new FakePageMaker();

	/// <summary>The scanner.</summary>
	private readonly OfficeScanner office = new OfficeScanner { Capabilities = new ScannerCapabilities { Feeder = OfficeScanner.SheetFeeder } };

	/// <summary>How often the dialog asked to close.</summary>
	private int closed;

	[Fact]
	public async Task GivenAPageBeingAdjustedWhenAnythingElseIsTriedThenItWaits()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			ScanDialogModel model = await this.ScanAsync(3);
			PageList pages = model.Pages;
			bool[] before = listPossible();

			// Act
			model.AdjustCommand.Execute(null);
			bool[] meanwhile = listPossible();
			pages.Selected = pages.Items[2];
			pages.Move(pages.Items[0], 2);
			(int, bool) kept = (pages.Selected!.Number, model.CanChange); // One is always chosen
			model.LeaveAsItWasCommand.Execute(null);

			// Assert
			Assert.Equal([true, true, true, true, true, true, true, true], before);
			Assert.DoesNotContain(true, meanwhile);
			Assert.Equal((1, false), kept);
			Assert.Equal(before, listPossible());
			Assert.True(model.CanChange);

			bool[] listPossible()
			{
				return
				[
					model.ScanCommand.CanExecute(null),
					model.DoneCommand.CanExecute(null),
					model.CancelCommand.CanExecute(null),
					model.SearchCommand.CanExecute(null),
					model.AdjustCommand.CanExecute(null),
					pages.TurnLeftCommand.CanExecute(null),
					pages.MoveLaterCommand.CanExecute(null),
					pages.DeleteCommand.CanExecute(null)
				];
			}
		});
	}

	[Fact]
	public async Task GivenACropWhenAppliedLeftAndSetBackThenThePageFollows()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			ScanDialogModel model = await this.ScanAsync(2);
			PageItem page = model.Pages.Items[0];

			// Act
			string?[] said =
			[
				adjust(tools => tools.Left = 10, isApplied: true),
				adjust(tools => tools.Left = 20, isApplied: false),
				adjust(_ => { }, isApplied: true),
				adjust(tools => tools.ResetToScannedCommand.Execute(null), isApplied: true)
			];

			// Assert
			Assert.Equal
			(
				[
					"10, Page 1 of 2, adjusted: Pages adjusted: 1",
					"10, Page 1 of 2, adjusted: ",
					"10, Page 1 of 2, adjusted: ",
					"0, Page 1 of 2: Pages as scanned again: 1"
				],
				said
			);

			Assert.False(page.IsAdjusted);

			string adjust(Action<PageAdjuster> change, bool isApplied)
			{
				model.AdjustCommand.Execute(null);
				change(model.Adjuster!); // It has just been made
				(isApplied ? model.ApplyCommand : model.LeaveAsItWasCommand).Execute(null);
				Assert.False(model.IsAdjusting);

				return FormattableString.Invariant($"{page.SeenCrop.Left}, {page.Name}: {model.StatusText}");
			}
		});
	}

	[Fact]
	public async Task GivenEveryToolWhenAppliedToEveryPageThenOnlyThisOneIsStraightened()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			ScanDialogModel model = await this.ScanAsync(3);

			// Act
			model.AdjustCommand.Execute(null);
			PageAdjuster tools = model.Adjuster!; // It has just been made
			(tools.Angle.Typed, tools.Brightness.Typed, tools.Contrast.Typed, tools.IsForEveryPage) = (1.5m, 10, 20, true);
			model.ApplyCommand.Execute(null);
			string? adjusted = model.StatusText;
			PageAdjustments[] made = [.. model.Pages.Items.Select(page => page.Adjustments)];
			model.AdjustCommand.Execute(null);
			model.Adjuster!.ResetToScannedCommand.Execute(null); // Likewise
			model.Adjuster.IsForEveryPage = true;
			model.ApplyCommand.Execute(null);

			// Assert
			PageAdjustments toned = new PageAdjustments { Brightness = 10, Contrast = 20 };
			Assert.Equal([toned with { Angle = 1.5 }, toned, toned], made);
			Assert.Equal("Pages adjusted: 3", adjusted);
			Assert.All(model.Pages.Items, page => Assert.False(page.IsAdjusted));
			Assert.Equal("Pages as scanned again: 3", model.StatusText);
		});
	}

	[Fact]
	public async Task GivenAPageTooSmallWhenOnlyTonesAreForAllThenItIsAdjustedToo()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange — the second is 4 mm wide
			ScanDialogModel model = await this.ScanAsync
			(
				FakePages.CreateJpeg(1, 800, 1000, 300, 300, true),
				FakePages.CreateJpeg(2, 48, 1000, 300, 300, true)
			);

			// Act
			model.AdjustCommand.Execute(null);
			(model.Adjuster!.Brightness.Typed, model.Adjuster.IsForEveryPage) = (10, true); // It has just been made
			model.ApplyCommand.Execute(null);

			// Assert
			Assert.Null(model.Message);
			Assert.All(model.Pages.Items, page => Assert.Equal(10, page.Adjustments.Brightness));
		});
	}

	[Fact]
	public async Task GivenPagesOfOtherSizesWhenACropIsForAllThenEachIsCutAsItIsSeenAndTheOthersAreNamed()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange — at 300 dpi: two of 68 by 85 mm, one that is too small and one that is too large
			ScanDialogModel model = await this.ScanAsync
			(
				FakePages.CreateJpeg(1, 800, 1000, 300, 300, true),
				FakePages.CreateJpeg(2, 800, 1000, 300, 300, true),
				FakePages.CreateJpeg(3, 200, 1000, 300, 300, true),
				MakeHeader(7073, 7070)
			);

			model.Pages.Items[1].Turn(isClockwise: false);

			// Act
			model.AdjustCommand.Execute(null);
			PageAdjuster tools = model.Adjuster!; // It has just been made
			(tools.Left, tools.Bottom, tools.IsForEveryPage) = (13, 2, true);
			model.ApplyCommand.Execute(null);

			// Assert — the second is stored on its side, so its left is its top
			Assert.True(tools.HasOthers);

			Assert.Equal
			(
				[new PageCrop(13, 0, 0, 2), new PageCrop(2, 13, 0, 0), default, default],
				model.Pages.Items.Select(page => page.Adjustments.Crop)
			);

			Assert.Equal("Pages adjusted: 2", model.StatusText);
			Assert.Equal("Not every page could be adjusted.", model.Message?.Title);
			Assert.EndsWith("stay as they were: 3, 4.", model.Message?.Detail, StringComparison.Ordinal);

			// Act — and undone for all, which none is too small or large for
			model.AdjustCommand.Execute(null);
			model.Adjuster!.ResetToScannedCommand.Execute(null); // Likewise
			model.Adjuster.IsForEveryPage = true;
			model.ApplyCommand.Execute(null);

			// Assert
			Assert.DoesNotContain(model.Pages.Items, page => page.IsAdjusted);
			Assert.Equal(("Pages as scanned again: 2", null), (model.StatusText, model.Message));
		});
	}

	[Fact]
	public async Task GivenAPageTooLargeWhenChosenThenTheUserIsToldWhyItCannotBeAdjusted()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			ScanDialogModel model = await this.ScanAsync(MakeHeader(7073, 7070), FakePages.CreateJpeg(2, 800, 1000, 300, 300, true));
			(string?, bool) first = (model.AdjustProblem, model.AdjustCommand.CanExecute(null));
			List<string?> changed = new List<string?>();
			model.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

			// Act
			model.Pages.Selected = model.Pages.Items[1];

			// Assert
			Assert.Equal(("This page is too large to adjust.", false), first);
			Assert.Equal((null, true), (model.AdjustProblem, model.AdjustCommand.CanExecute(null)));
			Assert.Contains(nameof(ScanDialogModel.AdjustProblem), changed); // Or it would stay on the screen
		});
	}

	[Fact]
	public async Task GivenTheBacksStillToComeOrAQuestionWhenAPageIsChosenThenItCannotBeAdjusted()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			ScanDialogModel model = await this.ScanAsync(1);
			bool[] possible = [model.AdjustCommand.CanExecute(null), false, false, false];

			// Act — while the user is asked, between the passes, and once both sides are there
			model.CancelCommand.Execute(null);
			possible[1] = model.AdjustCommand.CanExecute(null);
			model.KeepCommand.Execute(null);
			model.Form!.IsDuplex = true; // The scanner has been read
			await model.ScanCommand.ExecuteAsync(null);
			Assert.True(model.IsBetweenPasses);
			possible[2] = model.AdjustCommand.CanExecute(null);
			await model.ScanCommand.ExecuteAsync(null);
			Assert.Equal(TwoPassStep.InOrder, model.TwoPass);
			possible[3] = model.AdjustCommand.CanExecute(null);

			// Assert
			Assert.Equal([true, false, false, true], possible);

			// Act — the backs can't be put another way meanwhile
			model.AdjustCommand.Execute(null);

			// Assert
			Assert.Equal((false, null), (model.CanAdjustBacks, model.Prompt));
			Assert.False(model.ReverseBacksCommand.CanExecute(null));
		});
	}

	[Fact]
	public async Task GivenAdjustedPagesWhenDoneThenOnlyThoseAreMadeAgainAndTheAppGetsAllInOrder()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			ScanDialogModel model = await this.ScanAsync(3);
			byte[][] scanned = [.. model.Pages.Items.Select(page => page.Jpeg)];
			model.Pages.Selected = model.Pages.Items[1];
			model.Pages.TurnRightCommand.Execute(null);
			Crop(model, 9);

			TaskCompletionSource<byte[]> making = new TaskCompletionSource<byte[]>();
			this.maker.Make = (_, _) => making.Task;

			// Act
			Task finishing = model.DoneCommand.ExecuteAsync(null);
			(bool, bool, string, string) meanwhile = (model.IsPreparing, model.IsBusy, model.ProgressText, model.CancelText);
			bool[] possible = [model.ScanCommand.CanExecute(null), model.DoneCommand.CanExecute(null), model.AdjustCommand.CanExecute(null), model.Pages.DeleteCommand.CanExecute(null)];
			making.SetResult([7, 7]);
			await finishing;

			// Assert
			using ScannedPages? result = model.Result;
			Assert.Equal((true, true, "Preparing page 2 of 3…", "Stop"), meanwhile);
			Assert.DoesNotContain(true, possible);
			Assert.Equal([scanned[0], [7, 7], scanned[2]], result!.Select(page => page.Jpeg.ToArray())); // It is done
			Assert.Equal((RasterRotation.Clockwise90, 300), (result![1].Rotation, result[1].Resolution)); // Likewise
			Assert.Equal([new PageCrop(0, 0, 0, 9)], this.maker.Asked.Select(asked => asked.Crop));
			Assert.Equal(1, this.closed);
		});
	}

	[Fact]
	public async Task GivenPagesBeingMadeWhenStoppedThenAllIsStillThereAndTheUserCanTryAgain()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			ScanDialogModel model = await this.ScanAsync(2);
			Crop(model, 9, isForEveryPage: true);
			Func<byte[], CancellationToken, Task<byte[]>> usual = this.maker.Make;
			this.maker.Make = (jpeg, token) => this.maker.Asked.Count == 1 ? usual(jpeg, token) : WaitForeverAsync(token);

			// Act
			Task finishing = model.DoneCommand.ExecuteAsync(null);
			await WaitAsync(() => this.maker.Asked.Count == 2);
			model.CancelCommand.Execute(null);
			await finishing;
			(object?, int, bool, bool, DialogMessage?) after = (model.Result, model.Pages.Items.Count(page => page.IsAdjusted), model.IsPreparing, model.IsAskingToDiscard, model.Message);
			this.maker.Make = usual;
			await model.DoneCommand.ExecuteAsync(null);

			// Assert — no message, as the user asked for it
			Assert.Equal((null, 2, false, false, null), after);
			Assert.Equal([7, 7], model.Result?.Select(page => page.Jpeg.Length));
			model.Result?.Dispose();
		});
	}

	[Fact]
	public async Task GivenAPageThatCannotBeMadeWhenDoneThenItIsNamedAndCanBeSetBack()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			ScanDialogModel model = await this.ScanAsync(3);
			Crop(model, 9, isForEveryPage: true);
			Func<byte[], CancellationToken, Task<byte[]>> usual = this.maker.Make;
			this.maker.Make = (jpeg, token) => ReferenceEquals(jpeg, model.Pages.Items[1].Jpeg) ? throw new ScanException("Damaged") : usual(jpeg, token);

			// Act
			await model.DoneCommand.ExecuteAsync(null);
			(string?, int?, int) failed = (model.Message?.Title, model.Pages.Selected?.Number, this.closed);
			model.AdjustCommand.Execute(null);
			model.Adjuster!.ResetToScannedCommand.Execute(null); // It has just been made
			model.ApplyCommand.Execute(null);
			(DialogMessage?, bool) setBack = (model.Message, model.Pages.Items[1].IsAdjusted);
			await model.DoneCommand.ExecuteAsync(null);

			// Assert
			Assert.Equal(("Page 2 can't be made as you adjusted it.", 2, 0), failed);
			Assert.Equal((null, false), setBack);
			Assert.Equal((3, 1), (model.Result?.Count, this.closed));
			model.Result?.Dispose();
		});
	}

	[Theory]
	[InlineData(0, true)]
	[InlineData(1, false)]
	public async Task GivenAdjustedPagesWhenTheyTakeMoreThanTheAppAskedForThenTheUserIsTold(int tooMany, bool isDone)
	{
		await headless.RunAsync(async () =>
		{
			// Arrange — room for what was scanned, and just for one page made again of the same size
			byte[][] scanned = [.. Enumerable.Range(1, 2).Select(number => FakePages.CreateJpeg(number, 800, 1000, 300, 300, true))];
			ScanDialogModel model = await this.ScanAsync(scanned, scanned.Sum(page => page.Length));
			Crop(model, 9);
			this.maker.Make = (jpeg, _) => Task.FromResult(new byte[jpeg.Length + tooMany]);

			// Act
			await model.DoneCommand.ExecuteAsync(null);

			// Assert
			Assert.Equal(isDone, model.Result is not null);
			Assert.Equal(isDone ? null : "The adjusted pages would together take more than 0 MB.", model.Message?.Title);
			Assert.Equal(isDone ? 0 : 2, model.Pages.Items.Count);
			model.Result?.Dispose();
		});
	}

	[Fact]
	public async Task GivenPagesBeingMadeWhenTheWindowIsClosedThenThatStopsAndTheUserIsAsked()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange — a maker that finishes all the same
			ScanDialogModel model = await this.ScanAsync(1);
			Crop(model, 9);
			TaskCompletionSource<byte[]> making = new TaskCompletionSource<byte[]>();
			this.maker.Make = (_, _) => making.Task;

			// Act
			Task finishing = model.DoneCommand.ExecuteAsync(null);
			model.Abandon();
			making.SetResult([7]);
			await finishing;

			// Assert
			Assert.Equal((null, true, 0), (model.Result, model.IsAskingToDiscard, this.closed));
			Assert.True(model.Pages.Items[0].IsAdjusted);
		});
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public async Task GivenPagesBeingMadeWhenTheAppClosesTheDialogThenItGetsNothing(bool isWindowGone)
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			ScanDialogModel model = await this.ScanAsync(1);
			Crop(model, 9);
			this.maker.Make = (_, token) => WaitForeverAsync(token);

			// Act
			Task finishing = model.DoneCommand.ExecuteAsync(null);

			if (isWindowGone)
			{
				model.Stop();
			}
			else
			{
				model.AbandonForApp();
			}

			await finishing;

			// Assert
			Assert.Equal((null, false, 1), (model.Result, model.IsAskingToDiscard, this.closed));
		});
	}

	[Fact]
	public async Task GivenAPageBeingAdjustedWhenTheWindowIsClosedThenThePageStaysAsItWasAndTheUserIsAsked()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			ScanDialogModel model = await this.ScanAsync(1);
			model.AdjustCommand.Execute(null);
			model.Adjuster!.Left = 9; // It has just been made

			// Act
			model.Abandon();

			// Assert
			Assert.Equal((false, true, false), (model.IsAdjusting, model.IsAskingToDiscard, model.Pages.Items[0].IsAdjusted));
		});
	}

	/// <summary>Cuts something off the left of the page chosen, or of every page.</summary>
	private static void Crop(ScanDialogModel model, decimal left, bool isForEveryPage = false)
	{
		model.AdjustCommand.Execute(null);
		model.Adjuster!.Left = left; // It has just been made
		model.Adjuster.IsForEveryPage = isForEveryPage;
		model.ApplyCommand.Execute(null);
	}

	/// <summary>Makes a page that says it has some size, but is otherwise small.</summary>
	private static byte[] MakeHeader(int width, int height)
	{
		byte[] page = FakePages.CreateJpeg(1, 8, 8, 300, 300, true);
		int frame = page.AsSpan().IndexOf([(byte)0xFF, (byte)0xC0]);
		(page[frame + 5], page[frame + 6], page[frame + 7], page[frame + 8]) = ((byte)(height >> 8), (byte)height, (byte)(width >> 8), (byte)width);

		return page;
	}

	/// <summary>Waits until it is stopped.</summary>
	private static async Task<byte[]> WaitForeverAsync(CancellationToken token)
	{
		await Task.Delay(Timeout.Infinite, token);

		return [];
	}

	/// <summary>Waits for something that happens later. The fixture limits how long.</summary>
	private static async Task WaitAsync(Func<bool> condition)
	{
		while (!condition())
		{
			await Task.Delay(5, TestContext.Current.CancellationToken);
		}
	}

	/// <summary>Scans pages of 67.7 by 84.7 mm.</summary>
	private Task<ScanDialogModel> ScanAsync(int count)
	{
		return this.ScanAsync([.. Enumerable.Range(1, count).Select(number => FakePages.CreateJpeg(number, 800, 1000, 300, 300, true))]);
	}

	/// <summary>Scans pages.</summary>
	private Task<ScanDialogModel> ScanAsync(params byte[][] pages)
	{
		return this.ScanAsync(pages, ScanDialogSetup.DefaultMaxTotalBytes);
	}

	/// <summary>Opens the dialog's logic and scans pages, the first of which is then chosen.</summary>
	private async Task<ScanDialogModel> ScanAsync(byte[][] pages, long maxTotalBytes)
	{
		this.office.Scans.Enqueue(new OfficeScanJob { Pages = pages });

		ScanDialogModel model = new ScanDialogModel(new ScanDialogSetup
		{
			Catalog       = new OfficeScannerCatalog(this.office),
			Maker         = this.maker,
			Memory        = new ScanDialogMemory(),
			MaxTotalBytes = maxTotalBytes
		});

		model.CloseRequested += (_, _) => this.closed++;
		await model.StartAsync();
		await model.Reading;
		await model.ScanCommand.ExecuteAsync(null);
		Assert.Equal(pages.Length, model.Pages.Items.Count);

		return model;
	}
}
