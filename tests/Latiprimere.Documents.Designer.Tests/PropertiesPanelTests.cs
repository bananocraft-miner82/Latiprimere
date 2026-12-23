using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Designer.Tests.Builders;
using Latiprimere.Documents.Designer.Tests.Fixtures;
using Latiprimere.Documents.Designer.ViewModels;
using Latiprimere.Documents.Elements;
using Xunit;

namespace Latiprimere.Documents.Designer.Tests;

/// <summary>
/// The properties panel's editors in a window, in Avalonia's headless platform (ADR 0081, VD-8 step 2): numbers stepped
/// by keys and buttons, a value refused and put back, a colour chosen, and a path chosen from its list.
/// </summary>
/// <param name="headless">The headless session.</param>
public sealed class PropertiesPanelTests(HeadlessSessionFixture headless)
{
	/// <summary>The content's first text.</summary>
	private static readonly ElementPath Text = ElementPath.Root(DesignPart.Content).Child(0);

	[Fact]
	public async Task GivenANumberFocusedWhenUpIsHeldThenItStepsKeepsTheFocusAndUndoesAsOne()
	{
		// Act
		(string? held, string? fine, bool focused, string? undone, string help) = await headless.Session.Dispatch(
			() =>
			{
				(Window window, DocumentDesigner designer) = PropertiesPanelTests.Show();
				TextBox box = PropertiesPanelTests.Box(designer, DesignerStrings.PropertyMaxLines);
				box.Focus();

				window.KeyPress(Key.Up, RawInputModifiers.None, PhysicalKey.ArrowUp, null);
				window.KeyPress(Key.Up, RawInputModifiers.None, PhysicalKey.ArrowUp, null);
				window.KeyPress(Key.Up, RawInputModifiers.None, PhysicalKey.ArrowUp, null);
				window.KeyRelease(Key.Up, RawInputModifiers.None, PhysicalKey.ArrowUp, null);
				Dispatcher.UIThread.RunJobs();
				string? stepped = box.Text;
				window.KeyPress(Key.Down, RawInputModifiers.Shift, PhysicalKey.ArrowDown, null);
				window.KeyRelease(Key.Down, RawInputModifiers.Shift, PhysicalKey.ArrowDown, null);
				string? less = box.Text;
				window.KeyPress(Key.Z, RawInputModifiers.Control, PhysicalKey.Z, null);
				window.KeyPress(Key.Z, RawInputModifiers.Control, PhysicalKey.Z, null);
				Dispatcher.UIThread.RunJobs();
				(string?, string?, bool, string?, string) result = (stepped, less, box.IsFocused, box.Text, AutomationProperties.GetHelpText(box) ?? string.Empty);
				window.Close();

				return Task.FromResult(result);
			},
			TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal("3", held);
		Assert.Equal("2", fine);
		Assert.True(focused);
		Assert.True(string.IsNullOrEmpty(undone));
		Assert.Contains("1", help, StringComparison.Ordinal);
	}

	[Fact]
	public async Task GivenANumberWhenItsUpButtonIsPressedThenItSteps()
	{
		// Act
		(string? stepped, string? unit) = await headless.Session.Dispatch(
			() =>
			{
				(Window window, DocumentDesigner designer) = PropertiesPanelTests.Show();
				TextBox box = PropertiesPanelTests.Box(designer, DesignerStrings.FormatSideOf(DesignerStrings.PropertyPadding, DesignerStrings.SideAll));
				box.BringIntoView();
				Dispatcher.UIThread.RunJobs();
				ButtonSpinner spinner = box.FindAncestorOfType<ButtonSpinner>()!;
				RepeatButton up = spinner.GetVisualDescendants().OfType<RepeatButton>().First();
				Point at = up.TranslatePoint(new Point(up.Bounds.Width / 2, up.Bounds.Height / 2), window)!.Value;
				window.MouseDown(at, MouseButton.Left);
				window.MouseUp(at, MouseButton.Left);
				Dispatcher.UIThread.RunJobs();
				(string?, string?) result = (box.Text, (box.InnerRightContent as TextBlock)?.Text);
				window.Close();

				return Task.FromResult(result);
			},
			TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal("0.5", stepped?.Replace(",", ".", StringComparison.Ordinal));
		Assert.Equal(DesignerStrings.UnitMillimetres, unit);
	}

	[Fact]
	public async Task GivenAValueThatIsntAllowedWhenTypedThenItsOutlinedAndEscPutsItBack()
	{
		// Act
		(bool outlined, bool applied, string? back, bool stillOutlined, bool stillChosen) = await headless.Session.Dispatch(
			() =>
			{
				(Window window, DocumentDesigner designer) = PropertiesPanelTests.Show();
				TextBox box = PropertiesPanelTests.Box(designer, DesignerStrings.PropertyMaxLines);
				ButtonSpinner spinner = box.FindAncestorOfType<ButtonSpinner>()!;
				box.Focus();
				window.KeyTextInput("0");
				window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
				Dispatcher.UIThread.RunJobs();
				bool invalid = spinner.Classes.Contains("invalid");
				bool changed = designer.IsModified;
				window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
				Dispatcher.UIThread.RunJobs();
				(bool, bool, string?, bool, bool) result = (invalid, changed, box.Text, spinner.Classes.Contains("invalid"), PropertiesPanelTests.Text.Equals(designer.ViewModel.Canvas.Selected));
				window.Close();

				return Task.FromResult(result);
			},
			TestContext.Current.CancellationToken);

		// Assert: Esc puts the value back, and doesn't choose what holds the element
		Assert.True(outlined);
		Assert.False(applied);
		Assert.True(string.IsNullOrEmpty(back));
		Assert.False(stillOutlined);
		Assert.True(stillChosen);
	}

	[Fact]
	public async Task GivenAColoursPickerWhenAColourIsPickedThenItsAppliedAsItClosesAndEscPutsItBack()
	{
		// Act
		(bool opened, bool early, string applied, string afterEsc) = await headless.Session.Dispatch(
			() =>
			{
				(Window window, DocumentDesigner designer) = PropertiesPanelTests.Show();
				string name = DesignerStrings.FormatColorChoose(DesignerStrings.PropertyBackground);
				Button swatch = designer.GetVisualDescendants().OfType<Button>().Single(button => AutomationProperties.GetName(button) == name);
				Flyout flyout = (Flyout)swatch.Flyout!;
				ColorPropertyEditorViewModel editor = (ColorPropertyEditorViewModel)swatch.DataContext!;

				flyout.ShowAt(swatch);
				Dispatcher.UIThread.RunJobs();
				ColorView picker = ((Control)flyout.Content!).GetLogicalDescendants().OfType<ColorView>().Single();
				bool bound = ReferenceEquals(picker.DataContext, editor);
				picker.Color = Avalonia.Media.Color.FromRgb(0x1F, 0x4E, 0x79);
				Dispatcher.UIThread.RunJobs();
				bool before = designer.IsModified;
				flyout.Hide();
				Dispatcher.UIThread.RunJobs();
				string used = PropertiesPanelTests.Background(designer);

				flyout.ShowAt(swatch);
				Dispatcher.UIThread.RunJobs();
				picker.Color = Avalonia.Media.Color.FromRgb(255, 0, 0);
				picker.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape, Source = picker });
				Dispatcher.UIThread.RunJobs();
				string kept = PropertiesPanelTests.Background(designer);
				bool closed = !flyout.IsOpen;
				window.Close();

				return Task.FromResult((bound && closed, before, used, kept));
			},
			TestContext.Current.CancellationToken);

		// Assert
		Assert.True(opened);
		Assert.False(early);
		Assert.Equal("#1F4E79", applied);
		Assert.Equal("#1F4E79", afterEsc);
	}

	[Fact]
	public async Task GivenAPathsListWhenAPropertyIsChosenThenThePathIsSetAndStaysShownAfterwards()
	{
		// Act
		(string? repeat, string? shown, string? name) = await headless.Session.Dispatch(
			() =>
			{
				(Window window, DocumentDesigner designer) = PropertiesPanelTests.Show();
				ComboBox list = designer.GetVisualDescendants().OfType<ComboBox>().Single(box => AutomationProperties.GetName(box) == DesignerStrings.PropertyRepeat);
				string? inner = AutomationProperties.GetName(list.GetVisualDescendants().OfType<TextBox>().Single());
				list.IsDropDownOpen = true;
				Dispatcher.UIThread.RunJobs();
				list.SelectedIndex = 0;
				list.IsDropDownOpen = false;
				Dispatcher.UIThread.RunJobs();
				(string?, string?, string?) result = (designer.ViewModel.Document.Get(PropertiesPanelTests.Text).Repeat, list.Text, inner);
				window.Close();

				return Task.FromResult(result);
			},
			TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal("Lines", repeat);
		Assert.Equal("Lines", shown);
		Assert.Equal(DesignerStrings.PropertyRepeat, name);
	}

	/// <summary>
	/// Shows the sample in a window, with its first text chosen.
	/// </summary>
	/// <returns>The window and the designer.</returns>
	private static (Window Window, DocumentDesigner Designer) Show()
	{
		DocumentDesigner designer = new DocumentDesigner();
		Window window = new Window { Content = designer, Width = 1200, Height = 800 };
		window.Show();
		designer.ViewModel.Open(SampleDocuments.Containers());
		designer.ViewModel.Choose(PropertiesPanelTests.Text);
		Dispatcher.UIThread.RunJobs();

		return (window, designer);
	}

	[Fact]
	public async Task GivenAPanelWhenItsModeIsChosenInTheListThenItsItemsArePlacedAndTheKeysOrderThem()
	{
		// Act
		(PanelMode mode, bool focused, string[] kinds) = await headless.Session.Dispatch(
			async () =>
			{
				(Window window, DocumentDesigner designer) = PropertiesPanelTests.Show();
				ElementPath row = ElementPath.Root(DesignPart.Content).Child(1);
				designer.ViewModel.Choose(row);
				await designer.ViewModel.Canvas.RedrawAsync(TimeSpan.Zero);
				Dispatcher.UIThread.RunJobs();
				ComboBox list = designer.GetVisualDescendants().OfType<ComboBox>().Single(box => AutomationProperties.GetName(box) == DesignerStrings.PropertyMode);
				list.Focus();
				list.SelectedIndex = (int)PanelMode.Absolute;
				Dispatcher.UIThread.RunJobs();
				bool stays = list.IsFocused;

				// The first item in front of the second, by its key
				designer.ViewModel.Choose(row.Child(0));
				Dispatcher.UIThread.RunJobs();
				designer.GetVisualDescendants().OfType<PageCanvas>().First().Focus();
				window.KeyPress(Key.OemCloseBrackets, RawInputModifiers.Control, PhysicalKey.BracketRight, "]");
				Dispatcher.UIThread.RunJobs();
				PanelElement panel = (PanelElement)designer.ViewModel.Document.Get(row);
				window.Close();

				return (panel.Mode, stays, panel.Items.Select(item => item.Content.GetType().Name).ToArray());
			},
			TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(PanelMode.Absolute, mode);
		Assert.True(focused);
		Assert.Equal([nameof(PaddingElement), nameof(TextElement)], kinds);
	}

	/// <summary>
	/// Finds a text box in the panel by its name for a screen reader.
	/// </summary>
	/// <param name="designer">The designer.</param>
	/// <param name="name">The name.</param>
	/// <returns>The box.</returns>
	private static TextBox Box(DocumentDesigner designer, string name)
	{
		return designer.GetVisualDescendants().OfType<TextBox>().Single(box => AutomationProperties.GetName(box) == name);
	}

	/// <summary>
	/// Gets the first text's background.
	/// </summary>
	/// <param name="designer">The designer.</param>
	/// <returns>The colour, or empty for none.</returns>
	private static string Background(DocumentDesigner designer)
	{
		ElementPath outermost = EditCommands.Wrapped(designer.ViewModel.Document, designer.ViewModel.SelectedNode!.Target.Path!);

		return designer.ViewModel.Document.Get(outermost) is BackgroundElement background ? PropertyValues.FormatColor(background.Color) : string.Empty;
	}
}
