using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Latiprimere.Rendering;
using Latiprimere.Scanning.Dialogs.Avalonia.Pages;
using Latiprimere.Scanning.Dialogs.Avalonia.Scans;
using Latiprimere.Scanning.Dialogs.Avalonia.Tests.Fakes;
using Latiprimere.Scanning.Dialogs.Avalonia.Tests.Fixtures;
using Latiprimere.Scanning.Dialogs.Avalonia.Views;
using Xunit;

namespace Latiprimere.Scanning.Dialogs.Avalonia.Tests;

/// <summary>
/// The dialog as an app uses it, in its window, with the keyboard and the mouse.
/// </summary>
/// <param name="headless">Runs each test on Avalonia's UI thread.</param>
public sealed partial class ScanDialogTests(HeadlessSessionFixture headless)
{
	/// <summary>The scanner, with a glass and a feeder.</summary>
	private readonly OfficeScanner office = new OfficeScanner
	{
		Capabilities = new ScannerCapabilities
		{
			Flatbed      = OfficeScanner.Glass,
			Feeder       = OfficeScanner.SheetFeeder,
			FeederDuplex = OfficeScanner.SheetFeeder
		}
	};

	[Fact]
	public async Task GivenTheKeyboardWhenScannedTwiceThenTheAppGetsThePages()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			ScanDialog dialog = new ScanDialog(new OfficeScannerCatalog(this.office));
			(Window owner, ScanDialogWindow window, Task<ScannedPages?> scanning) = await OpenAsync(dialog);

			// Act — the button that scans has the keyboard, also after a scan
			await PressAsync(window, PhysicalKey.Space);
			await WaitAsync(() => Find<Button>(window, "ScanButton").IsFocused && Model(window).Pages.Items.Count == 1);
			await PressAsync(window, PhysicalKey.Space);
			await WaitAsync(() => Find<Button>(window, "ScanButton").IsFocused && Model(window).Pages.Items.Count == 2);
			Find<Button>(window, "DoneButton").Focus();
			await PressAsync(window, PhysicalKey.Space);
			using ScannedPages? pages = await scanning;

			// Assert
			Assert.Equal(2, pages?.Count);
			Assert.Equal("test:office", dialog.ScannerId);
			Assert.Empty(owner.OwnedWindows);
			owner.Close();
		});
	}

	[Fact]
	public async Task GivenNoPagesWhenEscapeIsPressedThenTheAppGetsNothingAndItCanBeOpenedAgain()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			ScanDialog dialog = new ScanDialog(new OfficeScannerCatalog(this.office));
			(Window owner, ScanDialogWindow window, Task<ScannedPages?> scanning) = await OpenAsync(dialog);

			// Act
			Exception? second = await Record.ExceptionAsync(() => dialog.ScanAsync(owner, TestContext.Current.CancellationToken));
			window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
			ScannedPages? pages = await scanning;
			(_, ScanDialogWindow again, Task<ScannedPages?> scanningAgain) = await OpenAsync(dialog, owner);
			again.Close();

			// Assert
			Assert.IsType<InvalidOperationException>(second);
			Assert.Null(pages);
			Assert.Null(await scanningAgain);
			owner.Close();
		});
	}

	[Fact]
	public async Task GivenPagesWhenTheWindowIsClosedThenTheUserIsAskedFirst()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			(Window owner, ScanDialogWindow window, Task<ScannedPages?> scanning) = await this.OpenWithPagesAsync(1);

			// Act
			window.Close();
			await WaitAsync(() => Find<Button>(window, "KeepButton").IsFocused);
			(bool, bool) asked = (window.IsVisible, Find<Button>(window, "CancelButton").IsEffectivelyVisible);
			await PressAsync(window, PhysicalKey.Escape);
			await WaitAsync(() => Find<Button>(window, "DoneButton").IsFocused);
			(bool, int, bool) kept = (window.IsVisible, Model(window).Pages.Items.Count, Model(window).IsAskingToDiscard);
			await PressAsync(window, PhysicalKey.Escape);
			await WaitAsync(() => Find<Button>(window, "KeepButton").IsFocused);
			Find<Button>(window, "DiscardButton").Focus();
			await PressAsync(window, PhysicalKey.Space);

			// Assert
			Assert.Equal((true, false), asked);
			Assert.Equal((true, 1, false), kept);
			Assert.Null(await scanning);
			owner.Close();
		});
	}

	[Fact]
	public async Task GivenTheAppsTokenWhenCancelledThenItClosesWithoutAsking()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			using CancellationTokenSource cancellation = new CancellationTokenSource();

			(Window owner, ScanDialogWindow window, Task<ScannedPages?> scanning) = await OpenAsync
			(
				new ScanDialog(new OfficeScannerCatalog(this.office)),
				cancellationToken: cancellation.Token
			);

			await Model(window).ScanCommand.ExecuteAsync(null);

			// Act
			await cancellation.CancelAsync();

			// Assert
			await Assert.ThrowsAnyAsync<OperationCanceledException>(() => scanning);
			Assert.Empty(owner.OwnedWindows);
			owner.Close();
		});
	}

	[Fact]
	public async Task GivenAScanWhenTheAppClosesThenTheScannerIsStillStopped()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			TaskCompletionSource release = new TaskCompletionSource();
			OfficeScanJob slow = new OfficeScanJob { Hangs = true, Release = release.Task };
			this.office.Scans.Enqueue(slow);
			ScanDialog dialog = new ScanDialog(new OfficeScannerCatalog(this.office));
			(Window owner, ScanDialogWindow window, Task<ScannedPages?> scanning) = await OpenAsync(dialog);
			await PressAsync(window, PhysicalKey.Space);
			await WaitAsync(() => Find<Button>(window, "CancelButton").IsFocused && Model(window).HasPages);

			// Act
			owner.Close();
			await Task.Delay(50, TestContext.Current.CancellationToken);
			(bool, bool) during = (window.IsVisible, scanning.IsCompleted);
			release.SetResult();
			ScannedPages? pages = await scanning;

			// Assert
			Assert.Equal((false, false), during);
			Assert.Null(pages);
			Assert.True(slow.IsDisposed);
		});
	}

	[Fact]
	public async Task GivenPagesWhenTheirKeysArePressedThenTheyAreTurnedMovedAndDeleted()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			(Window owner, ScanDialogWindow window, _) = await this.OpenWithPagesAsync(3);
			ScanDialogModel model = Model(window);
			ListBox list = Find<ListBox>(window, "PagesBox");
			list.ContainerFromIndex(0)!.Focus(); // It is shown

			// Act
			window.KeyPressQwerty(PhysicalKey.R, RawInputModifiers.Control);
			window.KeyPressQwerty(PhysicalKey.R, RawInputModifiers.Control);
			window.KeyPressQwerty(PhysicalKey.L, RawInputModifiers.Control);
			window.KeyPressQwerty(PhysicalKey.ArrowDown, RawInputModifiers.Alt);
			await WaitForPageFocusAsync(window, 1);
			bool isHighlighted = list.ContainerFromIndex(1) is ListBoxItem { IsSelected: true };
			(string, string, bool) moved = (Describe(model), model.Pages.Items[1].Name, isHighlighted);
			window.KeyPressQwerty(PhysicalKey.ArrowUp, RawInputModifiers.Alt);
			await WaitForPageFocusAsync(window, 0);
			window.KeyPressQwerty(PhysicalKey.ArrowDown, RawInputModifiers.None);
			await WaitForPageFocusAsync(window, 1);
			await PressAsync(window, PhysicalKey.Delete);
			await WaitForPageFocusAsync(window, 1);
			string deleted = Describe(model);
			await PressAsync(window, PhysicalKey.Delete);
			await WaitForPageFocusAsync(window, 0);
			await PressAsync(window, PhysicalKey.Delete);
			await WaitAsync(() => Find<Button>(window, "ScanButton").IsFocused);

			// Assert
			Assert.Equal(("2 1 3", "Page 2 of 3, turned right", true), moved);
			Assert.Equal("1 3", deleted);
			Assert.False(model.HasPages);
			owner.Close();
		});
	}

	[Theory]
	[InlineData(PhysicalKey.Delete, false)]
	[InlineData(PhysicalKey.Delete, true)]
	[InlineData(PhysicalKey.Enter, false)]
	public async Task GivenAKeyThatDeletesWhenHeldThenOnePageIsDeletedUntilItIsPressedAgain(PhysicalKey key, bool isReleasedForEachRepeat)
	{
		await headless.RunAsync(async () =>
		{
			// Arrange — on Linux, each repeat comes with a release of its own
			(Window owner, ScanDialogWindow window, _) = await this.OpenWithPagesAsync(3);

			if (key == PhysicalKey.Enter)
			{
				Find<Button>(window, "DeleteButton").Focus();
			}
			else
			{
				Find<ListBox>(window, "PagesBox").ContainerFromIndex(0)!.Focus(); // It is shown
			}

			// Act
			for (int repeat = 0; repeat < 5; repeat++)
			{
				window.KeyPressQwerty(key, RawInputModifiers.None);

				if (isReleasedForEachRepeat)
				{
					window.KeyReleaseQwerty(key, RawInputModifiers.None);
				}
			}

			string held = Describe(Model(window));
			await PressAsync(window, key);

			// Assert
			Assert.Equal("2 3", held);
			Assert.Equal("3", Describe(Model(window)));
			owner.Close();
		});
	}

	[Fact]
	public async Task GivenTheLastPageWhenEnterIsHeldOnDeleteThenNoScanStarts()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			(Window owner, ScanDialogWindow window, _) = await this.OpenWithPagesAsync(1);
			Find<Button>(window, "DeleteButton").Focus();

			// Act — the keyboard goes to the button that scans
			window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
			await WaitAsync(() => Find<Button>(window, "ScanButton").IsFocused);
			window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);

			// Assert
			Assert.False(Model(window).IsScanning);
			Assert.Single(this.office.Asked);
			owner.Close();
		});
	}

	[Fact]
	public async Task GivenTheListScrolledWhenAPageArrivesThenItStaysWhereItIs()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			(Window owner, ScanDialogWindow window, _) = await this.OpenWithPagesAsync(20);
			ListBox list = Find<ListBox>(window, "PagesBox");
			list.Scroll!.Offset = new Vector(0, 1500); // It has one once shown
			window.UpdateLayout();
			double before = list.Scroll.Offset.Y;

			// Act
			Model(window).Pages.Add(new PageItem(OfficeScanJob.MakePage(21), 300, 80, 121), false);
			await Task.Delay(100, TestContext.Current.CancellationToken);

			// Assert
			Assert.Equal((1500, 1500), (before, list.Scroll.Offset.Y));
			owner.Close();
		});
	}

	[Fact]
	public async Task GivenASmallScreenWhenOpenedThenTheButtonsAreInSightAndTheSettingsScroll()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange — 1920 by 1080 at 200%, less the taskbar
			Size screen = new Size(960, 492);
			this.office.Scans.Enqueue(new ScanException(string.Join(' ', Enumerable.Repeat("It could not be reached.", 20))));

			ScanDialogModel model = new ScanDialogModel(new ScanDialogSetup
			{
				Catalog       = new OfficeScannerCatalog(this.office),
				Options       = ScanOptions.Default,
				Maker         = new FakePageMaker(),
				Memory        = new ScanDialogMemory(),
				MaxTotalBytes = ScanDialogSetup.DefaultMaxTotalBytes
			});

			ScanDialogWindow window = new ScanDialogWindow(model);

			// Act
			window.LimitTo(screen);
			window.Show();
			await WaitAsync(() => model.ScanCommand.CanExecute(null));
			await model.ScanCommand.ExecuteAsync(null);
			window.UpdateLayout();

			// Assert — with room for the title bar, and the longest message
			Assert.True(window.Height <= screen.Height - 40, $"{window.Height} high");
			Assert.Equal(920, window.Width);
			Assert.All(["ScanButton", "DoneButton", "CancelButton"], name =>
			{
				Button button = Find<Button>(window, name);
				double bottom = button.TranslatePoint(new Point(0, button.Bounds.Height), window)!.Value.Y; // It is in the window
				Assert.InRange(bottom, 1, window.ClientSize.Height);
			});
			Assert.True(Find<ScrollViewer>(window, "SettingsSide").ScrollBarMaximum.Y > 0);
			window.Close();
		});
	}

	[Theory]
	[InlineData(1, false)]
	[InlineData(30, true)]
	public async Task GivenAMessageWhenItDoesNotFitThenTheKeyboardCanScrollIt(int sentences, bool isScrolled)
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			string detail = string.Join(' ', Enumerable.Repeat("It could not be reached.", sentences));
			this.office.Scans.Enqueue(new ScanException(detail));
			(Window owner, ScanDialogWindow window, _) = await OpenAsync(new ScanDialog(new OfficeScannerCatalog(this.office)));
			await Model(window).ScanCommand.ExecuteAsync(null);
			Dispatcher.UIThread.RunJobs(); // The dialog moves the keyboard after a scan
			window.UpdateLayout();
			ScrollViewer message = Find<ScrollViewer>(window, "MessageBox");

			// Act
			bool isFocused = message.Focus(NavigationMethod.Tab);
			window.KeyPressQwerty(PhysicalKey.PageDown, RawInputModifiers.None);
			window.KeyPressQwerty(PhysicalKey.ArrowDown, RawInputModifiers.None);

			// Assert
			Assert.Equal((isScrolled, isScrolled), (isFocused, message.Offset.Y > 0));
			Assert.Equal(Model(window).Message?.Title, NameOf(message));
			owner.Close();
		});
	}

	[Fact]
	public async Task GivenScannersOfOneNameWhenReadByAScreenReaderThenTheyAreToldApart()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			OfficeScanner hall = new OfficeScanner { Info = new ScannerInfo { Id = "test:1", Name = "Canon", Location = "Hall" } };
			OfficeScanner room = new OfficeScanner { Info = new ScannerInfo { Id = "test:2", Name = "Canon", Location = "Room 2" } };
			ScanDialog dialog = new ScanDialog(new OfficeScannerCatalog(hall, room)) { ScannerId = "test:2" };
			(Window owner, ScanDialogWindow window, _) = await OpenAsync(dialog);
			ComboBox box = Find<ComboBox>(window, "ScannerBox");
			await WaitAsync(() => !Model(window).IsSearching);

			// Act
			string? chosen = Assert.Single(ControlAutomationPeer.CreatePeerForElement(box).GetProvider<ISelectionProvider>()!.GetSelection()).GetName();
			box.IsDropDownOpen = true;
			window.UpdateLayout();
			string[] names = [.. Enumerable.Range(0, 2).Select(index => NameOf(box.ContainerFromIndex(index)!))]; // The list is open

			// Assert
			Assert.Equal(["Canon, Hall", "Canon, Room 2"], names);
			Assert.Equal("Canon, Room 2", chosen);
			owner.Close();
		});
	}

	[Fact]
	public async Task GivenTheKeyboardInASettingWhenDeleteIsPressedThenNoPageIsDeleted()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			(Window owner, ScanDialogWindow window, _) = await this.OpenWithPagesAsync(2);
			Find<ComboBox>(window, "PaperBox").Focus();

			// Act
			window.KeyPressQwerty(PhysicalKey.Delete, RawInputModifiers.None);

			// Assert
			Assert.Equal("1 2", Describe(Model(window)));
			owner.Close();
		});
	}

	[Fact]
	public async Task GivenAButtonThatCanNoLongerBeUsedWhenItHadTheKeyboardThenThePageGetsIt()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			(Window owner, ScanDialogWindow window, _) = await this.OpenWithPagesAsync(2);
			Find<Button>(window, "LaterButton").Focus();

			// Act — it is the last page then
			await PressAsync(window, PhysicalKey.Space);
			await WaitForPageFocusAsync(window, 1);

			// Assert
			Assert.Equal("2 1", Describe(Model(window)));
			Assert.False(Find<Button>(window, "LaterButton").IsEffectivelyEnabled);
			owner.Close();
		});
	}

	[Theory]
	[InlineData(0, 1, 0.9, "2 1 3")]
	[InlineData(0, 1, 0.1, "1 2 3")]
	[InlineData(2, 0, 0.1, "3 1 2")]
	[InlineData(0, 2, 0.9, "2 3 1")]
	public async Task GivenAPageWhenDraggedThenItGoesWhereTheLineIs(int from, int to, double part, string expected)
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			(Window owner, ScanDialogWindow window, _) = await this.OpenWithPagesAsync(3);
			Control line = Find<Control>(window, "DropLine");

			// Act
			window.MouseDown(FindPoint(window, from, 0.5), MouseButton.Left);
			window.MouseMove(FindPoint(window, to, part));
			bool isShown = line.IsVisible;
			window.MouseUp(FindPoint(window, to, part), MouseButton.Left);

			// Assert
			Assert.True(isShown);
			Assert.False(line.IsVisible);
			Assert.Equal(expected, Describe(Model(window)));
			Assert.Equal(from + 1, Model(window).Pages.Selected!.PixelHeight - 100); // One is always chosen
			owner.Close();
		});
	}

	[Fact]
	public async Task GivenAPageThatIsDraggedWhenEscapeIsPressedThenItStaysAndSoDoesTheDialog()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			(Window owner, ScanDialogWindow window, _) = await this.OpenWithPagesAsync(3);
			window.MouseDown(FindPoint(window, 0, 0.5), MouseButton.Left);
			window.MouseMove(FindPoint(window, 2, 0.9));

			// Act
			window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
			window.MouseUp(FindPoint(window, 2, 0.9), MouseButton.Left);

			// Assert
			Assert.Equal("1 2 3", Describe(Model(window)));
			Assert.False(Model(window).IsAskingToDiscard);
			Assert.False(Find<Control>(window, "DropLine").IsVisible);
			owner.Close();
		});
	}

	[Fact]
	public async Task GivenAPageHeldAtTheBottomWhenThereAreMoreThenTheListScrolls()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			(Window owner, ScanDialogWindow window, _) = await this.OpenWithPagesAsync(10);
			ListBox list = Find<ListBox>(window, "PagesBox");
			Point bottom = list.TranslatePoint(new Point(list.Bounds.Width / 2, list.Bounds.Height - 5), window) ?? default;

			// Act
			window.MouseDown(FindPoint(window, 0, 0.5), MouseButton.Left);
			window.MouseMove(bottom);
			await WaitAsync(() => list.Scroll!.Offset.Y >= list.Scroll.Extent.Height - list.Scroll.Viewport.Height); // It has one once shown
			window.MouseUp(bottom, MouseButton.Left);

			// Assert
			Assert.Equal("2 3 4 5 6 7 8 9 10 1", Describe(Model(window)));
			owner.Close();
		});
	}

	[Fact]
	public async Task GivenEverythingShownWhenReadByAScreenReaderThenItAllHasAName()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			(Window owner, ScanDialogWindow window, _) = await this.OpenWithPagesAsync(2);

			// Act
			Control[] inputs =
			[
				.. window.GetVisualDescendants()
					.OfType<Control>()
					.Where(control => control is ListBox or ListBoxItem or ComboBox or CheckBox or Button { IsTabStop: true })
					.Where(control => control.IsEffectivelyVisible)
			];

			string[] pages = [.. inputs.OfType<ListBoxItem>().Select(NameOf)];

			// Assert
			Assert.True(inputs.Length > 14, $"Only {inputs.Length} are shown.");
			Assert.All(inputs, input => Assert.NotEmpty(NameOf(input)));
			Assert.Equal(["Page 1 of 2", "Page 2 of 2"], pages);
			Assert.Equal("Page 1 of 2", AutomationProperties.GetName(Find<PagePicture>(window, "LargePage")));
			Assert.Equal(AutomationLiveSetting.Polite, AutomationProperties.GetLiveSetting(Find<TextBlock>(window, "PageText")));
			owner.Close();
		});
	}

	[Fact]
	public async Task GivenSettingsChosenInTheWindowWhenScannedThenTheScannerIsAskedForThem()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			(Window owner, ScanDialogWindow window, _) = await OpenAsync(new ScanDialog(new OfficeScannerCatalog(this.office)));

			// Act — 600 dpi is only on the glass
			Select(window, "SourceBox", ScanSource.Flatbed);
			Select(window, "ResolutionBox", 600);
			bool hasDuplex = Find<CheckBox>(window, "DuplexBox").IsEffectivelyVisible;
			await Model(window).ScanCommand.ExecuteAsync(null);
			Select(window, "SourceBox", ScanSource.Feeder);
			Select(window, "ColorBox", ScanColorMode.Grayscale);
			Select(window, "PaperBox", null);
			CheckBox duplex = Find<CheckBox>(window, "DuplexBox");
			duplex.IsChecked = true;
			bool isExplained = Find<TextBlock>(window, "TwoPassesText").IsEffectivelyVisible || AutomationProperties.GetHelpText(duplex) is not null;
			await Model(window).ScanCommand.ExecuteAsync(null);

			// Assert — the feeder does both sides in one pass
			Assert.False(hasDuplex);
			Assert.False(isExplained);

			Assert.Equal
			(
				[
					new ScanOptions
					{
						Source     = ScanSource.Flatbed,
						Resolution = 600,
						ColorMode  = ScanColorMode.Color,
						MediaSize  = UsualPaper.GetForThisComputer()
					},
					new ScanOptions { Source = ScanSource.Feeder, Resolution = 300, ColorMode = ScanColorMode.Grayscale, Duplex = true }
				],
				this.office.Asked
			);

			owner.Close();
		});
	}

	[Fact]
	public async Task GivenAOneSidedFeederWhenBothSidesAreScannedByKeyboardThenEachStepIsShownAndSaid()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			(Window owner, ScanDialogWindow window, Task<ScannedPages?> scanning) = await this.OpenOneSidedAsync([1, 3], [4, 2]);
			Button scan = Find<Button>(window, "ScanButton");
			Button done = Find<Button>(window, "DoneButton");

			string explained = Find<TextBlock>(window, "TwoPassesText").IsEffectivelyVisible
				? AutomationProperties.GetHelpText(Find<CheckBox>(window, "DuplexBox")) ?? ""
				: "";

			string[] before = ListStackButtons(window);

			// Act
			await PressAsync(window, PhysicalKey.Space);
			await WaitAsync(() => scan.IsFocused && Model(window).TwoPass == TwoPassStep.Backs);
			window.UpdateLayout();
			(string[], object?, bool, bool, bool) between = (ListStackButtons(window), scan.Content, scan.Classes.Contains("accent"), done.Classes.Contains("accent"), done.IsEffectivelyEnabled);
			string prompt = AutomationProperties.GetName(Find<ScrollViewer>(window, "PromptBox")) ?? "";
			await PressAsync(window, PhysicalKey.Space);
			await WaitAsync(() => scan.IsFocused && Model(window).TwoPass == TwoPassStep.InOrder);
			window.UpdateLayout();
			string[] after = ListStackButtons(window);
			Find<Button>(window, "TurnBacksButton").Focus();
			await PressAsync(window, PhysicalKey.Space);
			bool stays = Find<Button>(window, "TurnBacksButton").IsFocused;
			done.Focus();
			await PressAsync(window, PhysicalKey.Space);
			using ScannedPages? pages = await scanning;

			// Assert
			Assert.Equal("In two passes: first the fronts, then the backs.", explained);
			Assert.Empty(before);
			Assert.Equal(["LeaveBacksButton"], between.Item1);
			Assert.Equal(("Scan the backs", true, false, false), (between.Item2, between.Item3, between.Item4, between.Item5));
			Assert.Equal("Now the backs.", prompt);
			Assert.Equal(["ReverseBacksButton", "TurnBacksButton"], after);
			Assert.True(stays);
			Assert.Equal([RasterRotation.None, RasterRotation.Half, RasterRotation.None, RasterRotation.Half], pages?.Select(page => page.Rotation) ?? []);
			owner.Close();
		});
	}

	[Fact]
	public async Task GivenTheBacksLeftOutWhenEnterIsHeldThenTheDialogStaysAndDoneHasTheKeyboard()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			(Window owner, ScanDialogWindow window, Task<ScannedPages?> scanning) = await this.OpenOneSidedAsync([1, 3]);
			await Model(window).ScanCommand.ExecuteAsync(null);
			await WaitAsync(() => Find<Button>(window, "ScanButton").IsFocused);
			window.UpdateLayout();
			Find<Button>(window, "LeaveBacksButton").Focus();

			// Act
			window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
			await WaitAsync(() => Find<Button>(window, "DoneButton").IsFocused);
			window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
			bool isHeldBack = !scanning.IsCompleted && window.IsVisible;
			window.KeyReleaseQwerty(PhysicalKey.Enter, RawInputModifiers.None);
			await Task.Delay(80, TestContext.Current.CancellationToken);
			window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
			using ScannedPages? pages = await scanning;

			// Assert
			Assert.True(isHeldBack);
			Assert.Equal(2, pages?.Count);
			owner.Close();
		});
	}

	[Fact]
	public async Task GivenFrontsThatEndedEarlyWhenShownThenTheBacksCanBeScannedToo()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			(Window owner, ScanDialogWindow window, _) = await this.OpenOneSidedAsync();
			this.office.Scans.Enqueue(new OfficeScanJob { Failure = new ScanException("Stuck.") { Reason = ScanFailureReason.FeederJam } });
			this.office.Scans.Enqueue(new ScanException("Empty.") { Reason = ScanFailureReason.FeederEmpty });

			// Act
			await Model(window).ScanCommand.ExecuteAsync(null);
			Dispatcher.UIThread.RunJobs(); // The dialog moves the keyboard after a scan
			window.UpdateLayout();
			(bool, bool) shown = (Find<ScrollViewer>(window, "MessageBox").IsEffectivelyVisible, Find<ScrollViewer>(window, "PromptBox").IsEffectivelyVisible);
			Find<Button>(window, "ScanBacksButton").Focus();
			await PressAsync(window, PhysicalKey.Space);
			await Model(window).Scanning;

			// Assert — the glass is no way out now
			Assert.Equal((true, true), shown);
			Assert.Equal(("There is no paper in the feeder.", null), (Model(window).Message?.Title, Model(window).Message?.Detail));
			owner.Close();
		});
	}

	[Fact]
	public async Task GivenTheBacksStillToComeWhenTheUserGoesBackFromClosingThenTheNextStepHasTheKeyboard()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			(Window owner, ScanDialogWindow window, _) = await this.OpenOneSidedAsync([1, 3]);
			await Model(window).ScanCommand.ExecuteAsync(null);
			await WaitAsync(() => Find<Button>(window, "ScanButton").IsFocused);

			// Act
			await PressAsync(window, PhysicalKey.Escape);
			await WaitAsync(() => Find<Button>(window, "KeepButton").IsFocused);
			window.UpdateLayout();
			(string[], bool) asked = (ListStackButtons(window), Find<ScrollViewer>(window, "PromptBox").IsEffectivelyVisible);
			await PressAsync(window, PhysicalKey.Space);
			await WaitAsync(() => !Find<Button>(window, "KeepButton").IsEffectivelyVisible);
			await WaitAsync(() => Find<Button>(window, "ScanButton").IsFocused);
			window.UpdateLayout();

			// Assert — the question has the place of what to do next
			Assert.Empty(asked.Item1);
			Assert.False(asked.Item2);
			Assert.Equal(["LeaveBacksButton"], ListStackButtons(window));
			Assert.Equal(TwoPassStep.Backs, Model(window).TwoPass);
			owner.Close();
		});
	}

	[Theory]
	[InlineData(PhysicalKey.Enter, false)]
	[InlineData(PhysicalKey.Enter, true)]
	[InlineData(PhysicalKey.Space, true)]
	[InlineData(PhysicalKey.Escape, false)]
	public async Task GivenPagesWhenTheKeyThatCancelsIsHeldThenTheAppDoesNotGetThem(PhysicalKey key, bool isReleasedForEachRepeat)
	{
		await headless.RunAsync(async () =>
		{
			// Arrange — it asks first, and "Go back" and "Done" would follow
			(Window owner, ScanDialogWindow window, Task<ScannedPages?> scanning) = await this.OpenWithPagesAsync(2);
			Find<Button>(window, "CancelButton").Focus();

			// Act
			await HoldAsync(window, key, isReleasedForEachRepeat);

			// Assert
			Assert.False(scanning.IsCompleted);
			Assert.True(Model(window).IsAskingToDiscard);
			owner.Close();
		});
	}

	[Fact]
	public async Task GivenTheBacksStillToComeWhenEnterIsHeldOnGoBackThenNothingIsScanned()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			(Window owner, ScanDialogWindow window, _) = await this.OpenOneSidedAsync([1, 3], [4, 2]);
			await Model(window).ScanCommand.ExecuteAsync(null);
			await PressAsync(window, PhysicalKey.Escape);
			await WaitAsync(() => Find<Button>(window, "KeepButton").IsFocused);

			// Act
			await HoldAsync(window, PhysicalKey.Enter);
			bool isNext = Find<Button>(window, "ScanButton").IsFocused;
			int held = this.office.Asked.Count;
			await PressAsync(window, PhysicalKey.Enter);
			await Model(window).Scanning;

			// Assert — once it is let go of, it scans
			Assert.Equal((true, 1), (isNext, held));
			Assert.Equal(TwoPassStep.InOrder, Model(window).TwoPass);
			owner.Close();
		});
	}

	[Fact]
	public async Task GivenEnterHeldOnScanWhenTheKeyboardGoesToStopThenTheScanGoesOn()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			this.office.Scans.Enqueue(new OfficeScanJob { Hangs = true });
			(Window owner, ScanDialogWindow window, _) = await OpenAsync(new ScanDialog(new OfficeScannerCatalog(this.office)));

			// Act
			await HoldAsync(window, PhysicalKey.Enter);

			// Assert
			Assert.True(Find<Button>(window, "CancelButton").IsFocused);
			Assert.Equal((true, false), (Model(window).IsScanning, Model(window).IsCancelling));
			Model(window).AbandonForApp();
			await Model(window).Scanning;
			owner.Close();
		});
	}

	[Theory]
	[InlineData("ReverseBacksButton", "The backs are now in the order they were scanned.", "The backs are now in the reverse of the order they were scanned.")]
	[InlineData("TurnBacksButton", "The backs are now turned upside down.", "The backs are now the way up they were scanned.")]
	public async Task GivenPagesInOrderWhenTheBacksArePutAnotherWayThenAScreenReaderIsToldEachTime(string button, string first, string second)
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			(Window owner, ScanDialogWindow window, _) = await this.OpenOneSidedAsync([1, 3], [4, 2]);
			await Model(window).ScanCommand.ExecuteAsync(null);
			await Model(window).ScanCommand.ExecuteAsync(null);
			Dispatcher.UIThread.RunJobs(); // The dialog moves the keyboard after a scan
			window.UpdateLayout();
			Find<Button>(window, button).Focus();

			// Act
			await PressAsync(window, PhysicalKey.Space);
			string[] once = ListSaid(window);
			await PressAsync(window, PhysicalKey.Space);
			string[] twice = ListSaid(window);

			// Assert
			Assert.Contains(first, once);
			Assert.Contains(second, twice);
			Assert.DoesNotContain(first, twice);
			owner.Close();
		});
	}

	[Fact]
	public async Task GivenTheBacksStillToComeWhenAPageIsDraggedThenItStays()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			(Window owner, ScanDialogWindow window, _) = await this.OpenOneSidedAsync([1, 3]);
			await Model(window).ScanCommand.ExecuteAsync(null);
			await WaitAsync(() => Find<Button>(window, "ScanButton").IsFocused);
			window.UpdateLayout();

			// Act
			window.MouseDown(FindPoint(window, 0, 0.5), MouseButton.Left);
			window.MouseMove(FindPoint(window, 1, 0.8), RawInputModifiers.LeftMouseButton);
			bool isLineShown = Find<Border>(window, "DropLine").IsVisible;
			window.MouseUp(FindPoint(window, 1, 0.8), MouseButton.Left);

			// Assert
			Assert.False(isLineShown);
			Assert.Equal("1 3", Describe(Model(window)));
			owner.Close();
		});
	}

	[Theory]
	[InlineData("en")]
	[InlineData("nl")]
	public async Task GivenASmallScreenWhenAPassEndsEarlyThenTheButtonsAreStillInSight(string language)
	{
		await headless.RunAsync(async () =>
		{
			CultureInfo before = CultureInfo.CurrentUICulture;

			try
			{
				// Arrange — the longest message, with what to do next
				CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);
				this.office.Capabilities = this.office.Capabilities with { FeederDuplex = null };
				this.office.Scans.Enqueue(new OfficeScanJob { Failure = new ScanException(string.Join(' ', Enumerable.Repeat("It could not be reached.", 20))) });

				ScanDialogModel model = new ScanDialogModel(new ScanDialogSetup
				{
					Catalog = new OfficeScannerCatalog(this.office),
					Options = new ScanOptions { Duplex = true },
					Maker   = new FakePageMaker(),
					Memory  = new ScanDialogMemory()
				});

				ScanDialogWindow window = new ScanDialogWindow(model);

				// Act
				window.LimitTo(new Size(960, 492));
				window.Show();
				await WaitAsync(() => model.ScanCommand.CanExecute(null));
				await model.ScanCommand.ExecuteAsync(null);
				window.UpdateLayout();

				// Assert
				Assert.Equal(TwoPassStep.Fronts, model.TwoPass);

				Assert.All(["ScanButton", "ScanBacksButton", "LeaveBacksButton", "DoneButton", "CancelButton"], name =>
				{
					Button button = Find<Button>(window, name);
					Assert.InRange(button.TranslatePoint(new Point(0, button.Bounds.Height), window)!.Value.Y, 1, window.ClientSize.Height); // It is in the window
					Assert.InRange(button.TranslatePoint(new Point(button.Bounds.Width, 0), window)!.Value.X, 1, window.ClientSize.Width);
				});

				window.Close();
			}
			finally
			{
				CultureInfo.CurrentUICulture = before;
			}
		});
	}

	[Fact]
	public async Task GivenALargePageWhenShownThenItIsDecodedNoLargerThanItIsShown()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange — as wide as A4 at 300 dpi
			this.office.Scans.Enqueue(new OfficeScanJob { Pages = [FakeEsclScanner.FakePages.CreateJpeg(1, 2480, 3508, 300, 300, true)] });
			(Window owner, ScanDialogWindow window, _) = await OpenAsync(new ScanDialog(new OfficeScannerCatalog(this.office)));

			// Act
			await Model(window).ScanCommand.ExecuteAsync(null);
			PagePicture large = Find<PagePicture>(window, "LargePage");
			await WaitAsync(() => large.PictureSize is not null);
			PagePicture small = window.GetVisualDescendants().OfType<PagePicture>().Single(picture => picture != large);
			await WaitAsync(() => small.PictureSize is not null);

			(int Large, int Small) usual = (large.PictureSize!.Value.Width, small.PictureSize!.Value.Width); // They have just been waited for
			window.SetRenderScaling(2);
			await WaitAsync(() => small.PictureSize?.Width == 256);

			// Assert — in steps of 128 pixels
			Assert.InRange(usual.Large, 256, 512);
			Assert.Equal(128, usual.Small);
			owner.Close();
		});
	}

	[Fact]
	public async Task GivenTheKeyboardOnCancelWhenAScannerHasBeenReadThenItStaysThere()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			TaskCompletionSource answer = new TaskCompletionSource();
			OfficeScanner slow = new OfficeScanner { Answer = answer.Task };
			Window owner = new Window();
			owner.Show();
			_ = new ScanDialog(new OfficeScannerCatalog(slow)).ScanAsync(owner, TestContext.Current.CancellationToken);
			ScanDialogWindow window = Assert.IsType<ScanDialogWindow>(Assert.Single(owner.OwnedWindows));
			await WaitAsync(() => Model(window).IsReading);
			Button cancel = Find<Button>(window, "CancelButton");
			cancel.Focus();

			// Act — a key meant for it would otherwise start a scan
			answer.SetResult();
			await WaitAsync(() => Find<Button>(window, "ScanButton").IsEffectivelyEnabled);
			await Task.Delay(50, TestContext.Current.CancellationToken);

			// Assert
			Assert.True(cancel.IsFocused);
			owner.Close();
		});
	}

	[Theory]
	[InlineData("nl-BE", "Scannen", "Annuleren")]
	[InlineData("fr-FR", "Scan", "Cancel")]
	public async Task GivenTheAppsLanguageWhenTheDialogOpensThenItIsInThatOrEnglish(string language, string title, string cancel)
	{
		await headless.RunAsync(async () =>
		{
			CultureInfo before = CultureInfo.CurrentUICulture;

			try
			{
				// Arrange
				CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);

				// Act
				(Window owner, ScanDialogWindow window, _) = await OpenAsync(new ScanDialog(new OfficeScannerCatalog(this.office)));

				// Assert
				Assert.Equal((title, cancel), (window.Title, Find<Button>(window, "CancelButton").Content));
				owner.Close();
			}
			finally
			{
				CultureInfo.CurrentUICulture = before;
			}
		});
	}

	[Fact]
	public async Task GivenChoicesOfTheUserWhenOptionsAreSetThenTheyAreForgotten()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			ScanDialog dialog = new ScanDialog(new OfficeScannerCatalog(this.office));
			(Window owner, ScanDialogWindow first, Task<ScannedPages?> scanning) = await OpenAsync(dialog);
			Select(first, "ResolutionBox", 75);
			await Model(first).ScanCommand.ExecuteAsync(null);
			Model(first).DoneCommand.Execute(null);
			(await scanning)?.Dispose();

			// Act
			(_, ScanDialogWindow second, Task<ScannedPages?> again) = await OpenAsync(dialog, owner);
			int? remembered = Model(second).Form?.Build().Resolution;
			second.Close();
			await again;
			dialog.Options = new ScanOptions();
			(_, ScanDialogWindow third, _) = await OpenAsync(dialog, owner);

			// Assert
			Assert.Equal((75, 300), (remembered, Model(third).Form?.Build().Resolution));
			owner.Close();
		});
	}

	[Fact]
	public void GivenWrongValuesWhenSetThenTheyAreRefused()
	{
		// Arrange
		ScanDialog dialog = new ScanDialog(new OfficeScannerCatalog()) { ScannerId = " " };

		// Assert
		Assert.Null(dialog.ScannerId);
		Assert.Equal(512L * 1024 * 1024, dialog.MaxTotalBytes);
		Assert.Throws<ArgumentOutOfRangeException>(() => dialog.MaxTotalBytes = 0);
		Assert.Throws<ArgumentNullException>(() => dialog.Options = null!); // What it is given wrongly
		Assert.Throws<ArgumentNullException>(() => new ScanDialog(null!)); // Likewise
	}

	/// <summary>Opens the dialog, and waits until its scanner can be used and has the keyboard.</summary>
	private static async Task<(Window Owner, ScanDialogWindow Window, Task<ScannedPages?> Scanning)> OpenAsync
	(
		ScanDialog         dialog,
		Window?            owner             = null,
		CancellationToken? cancellationToken = null
	)
	{
		if (owner is null)
		{
			owner = new Window { Width = 300, Height = 200 };
			owner.Show();
		}

		Task<ScannedPages?> scanning = dialog.ScanAsync(owner, cancellationToken ?? TestContext.Current.CancellationToken);
		ScanDialogWindow window = Assert.IsType<ScanDialogWindow>(Assert.Single(owner.OwnedWindows));
		await WaitAsync(() => Find<Button>(window, "ScanButton").IsFocused);
		window.UpdateLayout();

		return (owner, window, scanning);
	}

	/// <summary>Opens the dialog for both sides on a scanner whose feeder does one, which gives scans of these pages.</summary>
	private Task<(Window Owner, ScanDialogWindow Window, Task<ScannedPages?> Scanning)> OpenOneSidedAsync(params int[][] scans)
	{
		this.office.Capabilities = this.office.Capabilities with { FeederDuplex = null };

		foreach (int[] pages in scans)
		{
			this.office.Scans.Enqueue(new OfficeScanJob { Pages = [.. pages.Select(OfficeScanJob.MakePage)] });
		}

		return OpenAsync(new ScanDialog(new OfficeScannerCatalog(this.office)) { Options = new ScanOptions { Duplex = true } });
	}

	/// <summary>Opens the dialog, and scans pages that are 101, 102 and so on pixels high.</summary>
	private async Task<(Window Owner, ScanDialogWindow Window, Task<ScannedPages?> Scanning)> OpenWithPagesAsync(int count)
	{
		this.office.Scans.Enqueue(new OfficeScanJob { Pages = [.. Enumerable.Range(1, count).Select(OfficeScanJob.MakePage)] });
		(Window owner, ScanDialogWindow window, Task<ScannedPages?> scanning) = await OpenAsync(new ScanDialog(new OfficeScannerCatalog(this.office)));
		await Model(window).ScanCommand.ExecuteAsync(null);
		await WaitAsync(() => Find<Button>(window, "ScanButton").IsFocused);
		window.UpdateLayout();

		return (owner, window, scanning);
	}

	/// <summary>Gets the dialog's logic.</summary>
	private static ScanDialogModel Model(ScanDialogWindow window)
	{
		return (ScanDialogModel)window.DataContext!; // It always has one
	}

	/// <summary>Finds a control by its name.</summary>
	private static T Find<T>(Window window, string name)
		where T : Control
	{
		return window.FindControl<T>(name)!; // In the window's own XAML
	}

	/// <summary>Lists the buttons shown that are only for a stack scanned in two passes.</summary>
	private static string[] ListStackButtons(ScanDialogWindow window)
	{
		string[] names = ["ScanBacksButton", "LeaveBacksButton", "ReverseBacksButton", "TurnBacksButton"];

		return [.. names.Where(name => Find<Button>(window, name).IsEffectivelyVisible)];
	}

	/// <summary>Lists the texts shown that a screen reader says when they change.</summary>
	private static string[] ListSaid(ScanDialogWindow window)
	{
		window.UpdateLayout();

		return
		[
			.. window.GetVisualDescendants()
				.OfType<TextBlock>()
				.Where(text => text.IsEffectivelyVisible && AutomationProperties.GetLiveSetting(text) != AutomationLiveSetting.Off)
				.Select(text => text.Text ?? "")
		];
	}

	/// <summary>Gives what a screen reader calls a control.</summary>
	private static string NameOf(Control control)
	{
		return ControlAutomationPeer.CreatePeerForElement(control).GetName();
	}

	/// <summary>Finds a place on a page in the list, part of the way down it.</summary>
	private static Point FindPoint(ScanDialogWindow window, int index, double part)
	{
		Control item = Find<ListBox>(window, "PagesBox").ContainerFromIndex(index)!; // It is shown

		return item.TranslatePoint(new Point(item.Bounds.Width / 2, item.Bounds.Height * part), window) ?? default;
	}

	/// <summary>Chooses a value of a setting, as its list does.</summary>
	private static void Select(ScanDialogWindow window, string name, object? value)
	{
		ComboBox box = Find<ComboBox>(window, name);
		box.SelectedItem = box.ItemsSource!.Cast<Choice>().Single(choice => Equals(choice.Value, value)); // It has choices
	}

	/// <summary>Presses a key and lets go of it, not at once after another time.</summary>
	private static async Task PressAsync(Window window, PhysicalKey key)
	{
		window.KeyReleaseQwerty(key, RawInputModifiers.None);
		await Task.Delay(80, TestContext.Current.CancellationToken);
		window.KeyPressQwerty(key, RawInputModifiers.None);
		window.KeyReleaseQwerty(key, RawInputModifiers.None);
	}

	/// <summary>Holds a key down long enough to repeat, without letting go of it. On Linux, each repeat comes with a release
	/// of its own.</summary>
	private static async Task HoldAsync(ScanDialogWindow window, PhysicalKey key, bool isReleasedForEachRepeat = false)
	{
		for (int repeat = 0; repeat < 6 && window.IsVisible; repeat++)
		{
			// At the same moment, however busy the computer is
			if (isReleasedForEachRepeat && repeat > 0)
			{
				window.KeyReleaseQwerty(key, RawInputModifiers.None);
			}

			window.KeyPressQwerty(key, RawInputModifiers.None);
			window.UpdateLayout();
			await Task.Delay(15, TestContext.Current.CancellationToken);
		}
	}

	/// <summary>Writes the pages' first numbers, in the order they are in now.</summary>
	private static string Describe(ScanDialogModel model)
	{
		return string.Join(' ', model.Pages.Items.Select(page => page.PixelHeight - 100));
	}

	/// <summary>Waits until a page in the list is chosen and has the keyboard.</summary>
	private static async Task WaitForPageFocusAsync(ScanDialogWindow window, int index)
	{
		ListBox list = Find<ListBox>(window, "PagesBox");
		await WaitAsync(() => list.SelectedIndex == index && list.ContainerFromIndex(index) is { IsFocused: true });
	}

	/// <summary>Waits for something that happens later. The fixture limits how long.</summary>
	private static async Task WaitAsync(Func<bool> condition)
	{
		while (!condition())
		{
			await Task.Delay(5, TestContext.Current.CancellationToken);
		}
	}
}
