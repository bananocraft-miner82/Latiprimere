using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Latiprimere.Designer.Tests.Fakes;
using Xunit;

namespace Latiprimere.Designer.Tests;

/// <summary>
/// The main window's toolbar (ADR 0081, VD-8 step 3): the file commands as icons, each named with its key, and F6 going
/// from what's designed to the designer's toolbar, this one and back; in Avalonia's headless platform.
/// </summary>
/// <param name="headless">The headless session, one for all the tests, as Avalonia has one UI thread.</param>
[Collection(HeadlessSession.Name)]
public sealed class MainWindowToolbarTests(HeadlessSession headless)
{
	[Fact]
	public async Task GivenTheWindowWhenShownThenItsToolbarHasTheMenusFileCommandsWithTheirKeys()
	{
		// Act
		(string?[] names, bool allHaveTips, bool sameCommands) = await headless.Session.Dispatch(
			() =>
			{
				MainWindow window = MainWindowToolbarTests.Show();
				MainWindowViewModel viewModel = (MainWindowViewModel)window.DataContext!;
				Button[] buttons = MainWindowToolbarTests.FileButtons(window);
				object[] commands = [viewModel.NewCommand, viewModel.OpenCommand, viewModel.SaveCommand, viewModel.SaveAsCommand, viewModel.ExportPdfCommand, viewModel.PrintCommand];

				(string?[], bool, bool) result = (
					buttons.Select(AutomationProperties.GetName).ToArray(),
					buttons.All(button => ToolTip.GetTip(button) is string && ToolTip.GetShowOnDisabled(button)),
					buttons.Select(button => (object?)button.Command).SequenceEqual(commands));

				return Task.FromResult(result);
			},
			TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(["New… (Ctrl+N)", "Open… (Ctrl+O)", "Save (Ctrl+S)", "Save as… (Ctrl+Shift+S)", "Export as PDF… (Ctrl+E)", "Print… (Ctrl+P)"], names);
		Assert.True(allHaveTips);
		Assert.True(sameCommands);
	}

	[Fact]
	public async Task GivenTheOutlineFocusedWhenF6IsPressedThenItGoesRoundTheToolbarsAndBack()
	{
		// Act
		(bool designers, bool files, bool back, bool escaped) = await headless.Session.Dispatch(
			() =>
			{
				MainWindow window = MainWindowToolbarTests.Show();
				Button[] own = MainWindowToolbarTests.FileButtons(window);
				TreeViewItem item = window.GetVisualDescendants().OfType<TreeViewItem>().First();
				item.Focus();

				MainWindowToolbarTests.Press(window, Key.F6, PhysicalKey.F6);
				Button? first = window.FocusManager!.GetFocusedElement() as Button;
				bool inDesigner = first is not null && !own.Contains(first);
				MainWindowToolbarTests.Press(window, Key.F6, PhysicalKey.F6);
				bool inFiles = own[0].IsFocused;
				MainWindowToolbarTests.Press(window, Key.F6, PhysicalKey.F6);
				bool returned = item.IsFocused;

				MainWindowToolbarTests.Press(window, Key.F6, PhysicalKey.F6);
				MainWindowToolbarTests.Press(window, Key.F6, PhysicalKey.F6);
				MainWindowToolbarTests.Press(window, Key.Escape, PhysicalKey.Escape);

				return Task.FromResult((inDesigner, inFiles, returned, item.IsFocused));
			},
			TestContext.Current.CancellationToken);

		// Assert
		Assert.True(designers);
		Assert.True(files);
		Assert.True(back);
		Assert.True(escaped);
	}

	/// <summary>
	/// Shows the main window, with no printing.
	/// </summary>
	/// <returns>The window.</returns>
	private static MainWindow Show()
	{
		MainWindow window = new MainWindow();
		window.DataContext = new MainWindowViewModel(window.Designer, new FakeDialogs());
		window.Show();
		Dispatcher.UIThread.RunJobs();

		return window;
	}

	/// <summary>
	/// Finds the window's own toolbar's buttons.
	/// </summary>
	/// <param name="window">The window.</param>
	/// <returns>The buttons, in order.</returns>
	private static Button[] FileButtons(MainWindow window)
	{
		return window.FindControl<WrapPanel>("FileToolbar")!.Children.OfType<Button>().ToArray();
	}

	/// <summary>
	/// Presses a key and lets it go.
	/// </summary>
	/// <param name="window">The window.</param>
	/// <param name="key">The key.</param>
	/// <param name="physical">Where it is on the keyboard.</param>
	private static void Press(Window window, Key key, PhysicalKey physical)
	{
		window.KeyPress(key, RawInputModifiers.None, physical, null);
		window.KeyRelease(key, RawInputModifiers.None, physical, null);
		Dispatcher.UIThread.RunJobs();
	}
}
