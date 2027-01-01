using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using Latiprimere.Scanning.Dialogs.Avalonia.Pages;
using Latiprimere.Scanning.Dialogs.Avalonia.Scans;
using Latiprimere.Scanning.Dialogs.Avalonia.Tests.Fakes;
using Latiprimere.Scanning.Dialogs.Avalonia.Views;
using Xunit;

namespace Latiprimere.Scanning.Dialogs.Avalonia.Tests;

/// <content>
/// The buttons under a page, and the mouse wheel over the pages.
/// </content>
public sealed partial class ScanDialogTests
{
	[Theory]
	[InlineData("PagesBox")]
	[InlineData("LargePage")]
	public async Task GivenPagesWhenTheWheelTurnsThenEachNotchGoesOnePageAndItIsInSight(string over)
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			ScanDialogWindow window = await this.ShowWithPagesAsync(8);
			ScanDialogModel model = Model(window);
			ListBox list = Find<ListBox>(window, "PagesBox");
			List<int> chosen = [];

			// Act — past the first, on by notches and by a touchpad's parts of one, back, a part that then goes the other way, and past the last
			foreach (double turn in (double[])[1, -1, -1, -0.5, -0.5, 1, -0.5, 0.5, 0.5, -1, -1, -1, -1, -1, -1, -1])
			{
				Turn(window, over, turn);
				chosen.Add(model.Pages.Items.IndexOf(model.Pages.Selected!) + 1); // There are pages
			}

			window.UpdateLayout();
			Control last = list.ContainerFromIndex(7)!; // It is shown

			// Assert
			Assert.Equal([1, 2, 3, 3, 4, 3, 3, 3, 2, 3, 4, 5, 6, 7, 8, 8], chosen);
			Assert.Same(model.Pages.Selected, list.SelectedItem);
			Assert.InRange(last.TranslatePoint(default, list)!.Value.Y, 0, list.Bounds.Height - last.Bounds.Height + 1); // Both are in the window
			window.Close();
		});
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task GivenAPageThatIsNotDrawnWhenTheWheelTurnsOverItThenItStillGoesOnePage(bool isUnreadable)
	{
		await headless.RunAsync(async () =>
		{
			// Arrange — the pages after the first aren't decoded yet, or can't be
			ScanDialogWindow window = await this.ShowWithPagesAsync(4);
			ScanDialogModel model = Model(window);
			PagePicture large = Find<PagePicture>(window, "LargePage");
			Func<Stream, int, Bitmap> decoder = large.Decoder;
			using ManualResetEventSlim release = new ManualResetEventSlim(isUnreadable);
			List<int> chosen = [];

			large.Decoder = (jpeg, width) =>
			{
				release.Wait();

				return isUnreadable ? throw new InvalidOperationException("It can't be decoded.") : decoder(jpeg, width);
			};

			// Act — what is under the pointer is what was last drawn
			for (int turn = 0; turn < 3; turn++)
			{
				Turn(window, "LargePage", -1);
				chosen.Add(model.Pages.Items.IndexOf(model.Pages.Selected!) + 1); // There are pages
				await WaitAsync(() => large.IsUnreadable == isUnreadable);
				AvaloniaHeadlessPlatform.ForceRenderTimerTick();
			}

			release.Set();

			// Assert
			Assert.Equal([2, 3, 4], chosen);
			window.Close();
		});
	}

	[Fact]
	public async Task GivenAKeyHeldOrTheToolsOpenWhenTheWheelTurnsThenThePageStays()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			ScanDialogWindow window = await this.ShowWithPagesAsync(3);
			ScanDialogModel model = Model(window);

			// Act
			Turn(window, "LargePage", -1, RawInputModifiers.Control);
			await OpenToolsAsync(window);
			Turn(window, "LargePage", -1);

			// Assert
			Assert.Same(model.Pages.Items[0], model.Pages.Selected);
			window.Close();
		});
	}

	[Fact]
	public async Task GivenAPageThatIsDraggedWhenTheWheelTurnsThenItStaysChosenAndCanBeDropped()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			ScanDialogWindow window = await this.ShowWithPagesAsync(8);
			ScanDialogModel model = Model(window);
			PageItem dragged = model.Pages.Items[0];
			window.MouseDown(FindPoint(window, 0, 0.5), MouseButton.Left, RawInputModifiers.None);
			window.MouseMove(FindPoint(window, 1, 0.9), RawInputModifiers.LeftMouseButton);

			// Act
			window.MouseWheel(FindPoint(window, 1, 0.9), new Vector(0, -1), RawInputModifiers.LeftMouseButton);
			PageItem? chosen = model.Pages.Selected;
			window.MouseUp(FindPoint(window, 1, 0.9), MouseButton.Left, RawInputModifiers.None);

			// Assert
			Assert.Same(dragged, chosen);
			Assert.Same(dragged, model.Pages.Items[1]);
			window.Close();
		});
	}

	[Fact]
	public async Task GivenIconsWhenShownThenTheirTipsAndNamesSayWhatTheyDo()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			ScanDialogWindow window = await this.ShowWithPagesAsync(2);

			// Act
			Button[] buttons = ListPageButtons(window);

			// Assert — one that can't be used now says so too
			Assert.Equal(["Turn left", "Turn right", "Adjust…", "Move earlier", "Move later", "Delete"], buttons.Select(NameOf));
			Assert.All(buttons, button => Assert.NotNull(Assert.IsType<PathIcon>(button.Content).Data));
			Assert.All(buttons, button => Assert.True(ToolTip.GetShowOnDisabled(button)));
			Assert.All(buttons, button => Assert.True(button.Bounds.Width >= 32 && button.Bounds.Height >= 32));
			Assert.Equal(buttons.Select(describeTip), buttons.Select(ToolTip.GetTip));
			Assert.Equal("Adjust…", ToolTip.GetTip(buttons[2]));
			window.Close();

			static string describeTip(Button button)
			{
				return AutomationProperties.GetAcceleratorKey(button) is string key ? $"{NameOf(button)} ({key})" : NameOf(button);
			}
		});
	}

	[Fact]
	public async Task GivenAnAppThatChoseWordsWhenShownThenTheyAreOnTheButtonsAndTheKeysInTheTips()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			ScanDialog dialog = new ScanDialog(new OfficeScannerCatalog(this.office)) { PageButtons = PageButtonStyle.Text };

			// Act
			(Window owner, ScanDialogWindow window, _) = await OpenAsync(dialog);
			Button[] buttons = ListPageButtons(window);

			// Assert
			Assert.Equal(["Turn left", "Turn right", "Adjust…", "Move earlier", "Move later", "Delete"], buttons.Select(button => button.Content));
			Assert.Equal(buttons.Select(button => button.Content), buttons.Select(NameOf));
			Assert.Equal(buttons.Select(AutomationProperties.GetAcceleratorKey), buttons.Select(ToolTip.GetTip));
			Assert.DoesNotContain(buttons, button => button.Classes.Contains("icon"));
			owner.Close();
		});
	}

	[Fact]
	public async Task GivenTheTabKeyWhenItGetsToAnIconThenItsTipShowsUntilItLeaves()
	{
		await headless.RunAsync(async () =>
		{
			// Arrange
			ScanDialogWindow window = await this.ShowWithPagesAsync(2);
			Button[] buttons = [.. Find<WrapPanel>(window, "PageButtons").GetLogicalDescendants().OfType<Button>()];
			List<string> open = [];
			buttons[0].Focus();
			note();

			// Act — to the next, to the one after it, and with the mouse to another
			await PressAsync(window, PhysicalKey.Tab);
			note();
			await PressAsync(window, PhysicalKey.Tab);
			note();
			Find<Button>(window, "DeleteButton").Focus(NavigationMethod.Pointer);
			note();

			// Assert
			Assert.Equal(["", "Turn left: more choices", "Turn right", ""], open);
			window.Close();

			void note()
			{
				open.Add(string.Join(' ', buttons.Where(ToolTip.GetIsOpen).Select(NameOf)));
			}
		});
	}

	[Fact]
	public void GivenAButtonStyleThatIsNotOneWhenSetThenItIsRefused()
	{
		// Arrange
		ScanDialog dialog = new ScanDialog(new OfficeScannerCatalog(this.office));

		// Act and assert
		Assert.Throws<ArgumentOutOfRangeException>(() => dialog.PageButtons = (PageButtonStyle)2);
		Assert.Equal(PageButtonStyle.Icons, dialog.PageButtons);
	}

	/// <summary>Lists the buttons under a page, without the arrows that open a menu.</summary>
	private static Button[] ListPageButtons(ScanDialogWindow window)
	{
		return [.. Find<WrapPanel>(window, "PageButtons").GetLogicalDescendants().OfType<Button>().Where(button => !button.Classes.Contains("more"))];
	}

	/// <summary>Turns the mouse wheel over the middle of a control, up if more than 0.</summary>
	private static void Turn(ScanDialogWindow window, string name, double notches, RawInputModifiers modifiers = RawInputModifiers.None)
	{
		Control control = window.GetVisualDescendants().OfType<Control>().First(control => control.Name == name);
		window.MouseWheel(control.TranslatePoint(new Rect(control.Bounds.Size).Center, window)!.Value, new Vector(0, notches), modifiers); // It is in the window
	}
}
