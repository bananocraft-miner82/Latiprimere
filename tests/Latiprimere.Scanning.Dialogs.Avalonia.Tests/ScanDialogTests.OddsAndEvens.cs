using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Latiprimere.Scanning.Dialogs.Avalonia.Scans;
using Latiprimere.Scanning.Dialogs.Avalonia.Tests.Fakes;
using Latiprimere.Scanning.Dialogs.Avalonia.Views;
using Xunit;

namespace Latiprimere.Scanning.Dialogs.Avalonia.Tests;

/// <content>
/// The menus that turn the odd or the even pages (ADR 0104).
/// </content>
public sealed partial class ScanDialogTests
{
	[Fact]
	public async Task GivenPagesWhenThereIsOneOrMoreThenTheArrowsComeAndGoAndNoButtonMoves()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			ScanDialogWindow window = await this.ShowWithPagesAsync(1);
			ScanDialogModel model = Model(window);
			Find<Button>(window, "TurnLeftButton").Focus();
			List<(bool, bool)> arrows = [describe()];
			List<Point[]> places = [find()];

			// Act — another page, and then one less
			this.office.Scans.Enqueue(new OfficeScanJob { Pages = [OfficeScanJob.MakePage(2)] });
			await model.ScanCommand.ExecuteAsync(null);
			Dispatcher.UIThread.RunJobs(); // The dialog looks where the keyboard is
			bool isStillThere = Find<Button>(window, "TurnLeftButton").IsFocused;
			arrows.Add(describe());
			places.Add(find());
			Find<Button>(window, "TurnRightMoreButton").Focus();
			await PressAsync(window, PhysicalKey.Delete);
			arrows.Add(describe());
			places.Add(find());

			// Assert — the keyboard goes from the arrow to the page
			Assert.Equal([(false, false), (true, true), (false, false)], arrows);
			Assert.All(places, place => Assert.Equal(places[0], place));
			Assert.True(isStillThere);
			await WaitForPageFocusAsync(window, 0);
			window.Close();

			(bool, bool) describe()
			{
				return (Find<Button>(window, "TurnLeftMoreButton").IsEffectivelyVisible, Find<Button>(window, "TurnRightMoreButton").IsEffectivelyVisible);
			}

			Point[] find()
			{
				window.UpdateLayout();

				return [.. ListPageButtons(window).Select(button => button.TranslatePoint(default, window)!.Value)]; // They are in the window
			}
		});
	}

	[Theory]
	[InlineData("Left", 0, "Turn odds left", "L-L", "Page 1 of 3, turned left", "Pages turned left: 2")]
	[InlineData("Left", 1, "Turn evens left", "-L-", "Page 1 of 3", "Pages turned left: 1")]
	[InlineData("Right", 0, "Turn odds right", "R-R", "Page 1 of 3, turned right", "Pages turned right: 2")]
	[InlineData("Right", 1, "Turn evens right", "-R-", "Page 1 of 3", "Pages turned right: 1")]
	public async Task GivenTheKeyboardWhenAMenuIsUsedThenThosePagesAreTurnedAndItIsSaid(string side, int downs, string name, string turned, string page, string status)
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			ScanDialogWindow window = await this.ShowWithPagesAsync(3);
			Button arrow = Find<Button>(window, $"Turn{side}MoreButton");
			arrow.Focus();

			// Act — the menu opens on its first entry
			await PressAsync(window, PhysicalKey.Enter);
			bool isOpen = arrow.Flyout!.IsOpen; // It has one

			for (int down = 0; down < downs; down++)
			{
				await PressAsync(window, PhysicalKey.ArrowDown);
			}

			MenuItem item = Assert.IsType<MenuItem>(window.FocusManager!.GetFocusedElement()); // A window has one
			await PressAsync(window, PhysicalKey.Enter);
			Dispatcher.UIThread.RunJobs();

			// Assert
			Assert.True(isOpen);
			Assert.Equal(name, NameOf(item));
			Assert.Equal(turned, DescribeTurns(window));
			Assert.Equal([page, status], ListSaid(window));
			Assert.False(arrow.Flyout.IsOpen);
			Assert.True(arrow.IsFocused);
			window.Close();
		});
	}

	[Fact]
	public async Task GivenTheSameChoiceTwiceWhenMadeThenItIsSaidBothTimes()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			ScanDialogWindow window = await this.ShowWithPagesAsync(2);
			ScanDialogModel model = Model(window);
			List<string?> said = [];
			model.PropertyChanged += (_, args) => said.AddRange(args.PropertyName == nameof(model.StatusText) ? [model.StatusText] : []);

			// Act
			for (int time = 0; time < 2; time++)
			{
				Find<Button>(window, "TurnLeftMoreButton").Focus();
				await PressAsync(window, PhysicalKey.Enter);
				await PressAsync(window, PhysicalKey.Enter);
				Dispatcher.UIThread.RunJobs();
			}

			// Assert — the first time, it takes the place of how many were scanned
			Assert.Equal([null, "Pages turned left: 1", null, "Pages turned left: 1"], said);
			window.Close();
		});
	}

	[Fact]
	public async Task GivenAMenuOpenWhenKeysForThePagesOrTheDialogArePressedThenOnlyTheMenuTakesThem()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			ScanDialogWindow window = await this.ShowWithPagesAsync(3);
			ScanDialogModel model = Model(window);
			Button arrow = Find<Button>(window, "TurnLeftMoreButton");
			arrow.Focus();
			await PressAsync(window, PhysicalKey.Enter);

			// Act
			await PressAsync(window, PhysicalKey.Delete);
			window.KeyPressQwerty(PhysicalKey.R, RawInputModifiers.Control);
			window.KeyReleaseQwerty(PhysicalKey.R, RawInputModifiers.Control);
			int count = model.Pages.Items.Count;
			string turns = DescribeTurns(window);
			bool wasOpen = arrow.Flyout!.IsOpen; // It has one
			await HoldAsync(window, PhysicalKey.Escape);
			Dispatcher.UIThread.RunJobs();

			// Assert
			Assert.Equal((3, "---", true), (count, turns, wasOpen));
			Assert.Equal((false, false, true), (arrow.Flyout.IsOpen, model.IsAskingToDiscard, window.IsVisible));
			window.Close();
		});
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task GivenEnterHeldWhenItOpensAMenuOrChoosesFromItThenItDoesThatOnce(bool isReleasedForEachRepeat)
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			ScanDialogWindow window = await this.ShowWithPagesAsync(2);
			Button arrow = Find<Button>(window, "TurnRightMoreButton");
			arrow.Focus();

			// Act
			await HoldAsync(window, PhysicalKey.Enter, isReleasedForEachRepeat);
			window.KeyReleaseQwerty(PhysicalKey.Enter, RawInputModifiers.None);
			(bool, string) opened = (arrow.Flyout!.IsOpen, DescribeTurns(window)); // It has one
			await Task.Delay(80, TestContext.Current.CancellationToken);
			await HoldAsync(window, PhysicalKey.Enter, isReleasedForEachRepeat);
			window.KeyReleaseQwerty(PhysicalKey.Enter, RawInputModifiers.None);
			Dispatcher.UIThread.RunJobs();

			// Assert
			Assert.Equal((true, "--"), opened);
			Assert.Equal((false, "R-"), (arrow.Flyout.IsOpen, DescribeTurns(window)));
			window.Close();
		});
	}

	[Fact]
	public async Task GivenAMenuOpenWhenAPageArrivesThenItStaysOpenWithTheKeyboard()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			ScanDialogWindow window = await this.ShowWithPagesAsync(2);
			ScanDialogModel model = Model(window);
			Button arrow = Find<Button>(window, "TurnLeftMoreButton");
			this.office.Scans.Enqueue(new OfficeScanJob { Pages = [OfficeScanJob.MakePage(3)] });
			arrow.Focus();
			await PressAsync(window, PhysicalKey.Enter);

			// Act
			await model.ScanCommand.ExecuteAsync(null);
			Dispatcher.UIThread.RunJobs();

			// Assert
			Assert.Equal(3, model.Pages.Items.Count);
			Assert.True(arrow.Flyout!.IsOpen); // It has one
			Assert.IsType<MenuItem>(window.FocusManager!.GetFocusedElement()); // A window has one
			window.Close();
		});
	}

	[Fact]
	public async Task GivenAStackInTwoPassesWhenTheBacksAreStillToComeThenTheArrowsAreGreyedOut()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			(Window owner, ScanDialogWindow window, _) = await this.OpenOneSidedAsync([1, 3], [4, 2]);
			ScanDialogModel model = Model(window);
			Button arrow = Find<Button>(window, "TurnLeftMoreButton");

			// Act
			await model.ScanCommand.ExecuteAsync(null);
			(bool, bool) between = (arrow.IsEffectivelyVisible, arrow.IsEffectivelyEnabled);
			await model.ScanCommand.ExecuteAsync(null);

			// Assert
			Assert.Equal((true, false), between);
			Assert.Equal((true, true), (arrow.IsEffectivelyVisible, arrow.IsEffectivelyEnabled));
			owner.Close();
		});
	}

	[Theory]
	[InlineData("en", PageButtonStyle.Icons)]
	[InlineData("en", PageButtonStyle.Text)]
	[InlineData("nl", PageButtonStyle.Icons)]
	[InlineData("nl", PageButtonStyle.Text)]
	public async Task GivenTheSmallestWindowWhenShownThenTheArrowsAreBesideTheirButtonsAndAllAreInSight(string language, PageButtonStyle style)
	{
		await headless.RunAsync(async () =>
		{
			CultureInfo before = CultureInfo.CurrentUICulture;

			try
			{
				// Arrange
				CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);
				this.office.Scans.Enqueue(new OfficeScanJob { Pages = [.. Enumerable.Range(1, 3).Select(OfficeScanJob.MakePage)] });
				ScanDialog dialog = new ScanDialog(new OfficeScannerCatalog(this.office)) { PageButtons = style };
				(Window owner, ScanDialogWindow window, _) = await OpenAsync(dialog);
				window.Width = window.MinWidth;
				window.Height = window.MinHeight;

				// Act
				await Model(window).ScanCommand.ExecuteAsync(null);
				window.UpdateLayout();

				// Assert
				Assert.All(["Left", "Right"], side =>
				{
					Rect button = find($"Turn{side}Button");
					Rect arrow = find($"Turn{side}MoreButton");
					Assert.Equal((button.Top, button.Height), (arrow.Top, arrow.Height));
					Assert.InRange(arrow.Left - button.Right, 0, 2);
					Assert.True(arrow.Width >= 20);
					Assert.IsType<PathIcon>(Find<Button>(window, $"Turn{side}MoreButton").Content);
				});

				Assert.All(ListPageButtons(window), button => Assert.InRange(find(button.Name!).Bottom, 1, window.ClientSize.Height)); // Each has a name
				Assert.Equal(AutomationProperties.GetName(Find<Button>(window, "TurnLeftMoreButton")), ToolTip.GetTip(Find<Button>(window, "TurnLeftMoreButton")));
				owner.Close();

				Rect find(string name)
				{
					Button found = Find<Button>(window, name);

					return new Rect(found.TranslatePoint(default, window)!.Value, found.Bounds.Size); // It is in the window
				}
			}
			finally
			{
				CultureInfo.CurrentUICulture = before;
			}
		});
	}

	/// <summary>Writes how far each page is turned: right, half or left, or "-".</summary>
	private static string DescribeTurns(ScanDialogWindow window)
	{
		return string.Concat(Model(window).Pages.Items.Select(page => "-RHL"[(int)page.Rotation]));
	}
}
