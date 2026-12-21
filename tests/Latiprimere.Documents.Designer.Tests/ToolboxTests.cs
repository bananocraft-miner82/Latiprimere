using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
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
/// The toolbox (ADR 0081, D7 as amended on 2026-12-18, and D12), in a window in Avalonia's headless platform: a
/// screen-reader name and help on every tile; the arrow keys, Home, End and letters moving between tiles; Enter and a
/// double-click inserting, with the focus then on the new element's main property; and icons only on request.
/// </summary>
/// <param name="headless">The headless session.</param>
public sealed class ToolboxTests(HeadlessSessionFixture headless)
{
	/// <summary>The content's first element, text.</summary>
	private static readonly ElementPath Text = ElementPath.Root(DesignPart.Content).Child(0);

	[Fact]
	public async Task GivenTheToolboxWhenShownThenItAndEveryTileHaveAScreenReaderNameAndHelp()
	{
		// Act
		(string? listName, IReadOnlyList<(string? Name, string? Help)> tiles) = await headless.Session.Dispatch(
			async () =>
			{
				(Window window, DocumentDesigner designer) = await ToolboxTests.Show();
				ListBox list = designer.ToolboxListForTests;
				List<(string? Name, string? Help)> found = list.GetVisualDescendants().OfType<ListBoxItem>()
					.Select(item => (AutomationProperties.GetName(item), AutomationProperties.GetHelpText(item)))
					.ToList();
				string? name = AutomationProperties.GetName(list);
				window.Close();

				return (name, (IReadOnlyList<(string? Name, string? Help)>)found);
			},
			TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(DesignerStrings.PanelToolbox, listName);
		Assert.Equal(13, tiles.Count);
		Assert.All(tiles, tile =>
		{
			Assert.False(string.IsNullOrWhiteSpace(tile.Name));
			Assert.Contains(DesignerStrings.ToolboxKeys, tile.Help, StringComparison.Ordinal);
		});
		Assert.Contains(tiles, tile => tile.Name == DesignerStrings.ElementBarcode);
	}

	[Fact]
	public async Task GivenTheToolboxFocusedWhenKeysArePressedThenTheyMoveBetweenTilesAndEnterInsertsFocusingTheData()
	{
		// Act
		(IReadOnlyList<NewElementKind?> visited, DocumentElement inserted, bool dataFocused, bool tipOpen) = await headless.Session.Dispatch(
			async () =>
			{
				(Window window, DocumentDesigner designer) = await ToolboxTests.Show();
				ListBox list = designer.ToolboxListForTests;
				ToolboxViewModel toolbox = designer.ViewModel.Toolbox;
				designer.ViewModel.Choose(ToolboxTests.Text);
				List<NewElementKind?> seen = new List<NewElementKind?>();

				// Tab reaches the list's first tile when none is chosen
				list.ContainerFromIndex(0)!.Focus(NavigationMethod.Tab);
				Dispatcher.UIThread.RunJobs();
				seen.Add(toolbox.SelectedTile?.Kind);
				bool open = list.ContainerFromItem(toolbox.SelectedTile!) is ListBoxItem first && ToolTip.GetIsOpen(first);

				foreach ((Key key, PhysicalKey physical) in new[] { (Key.Down, PhysicalKey.ArrowDown), (Key.End, PhysicalKey.End), (Key.Home, PhysicalKey.Home) })
				{
					window.KeyPress(key, RawInputModifiers.None, physical, null);
					window.KeyRelease(key, RawInputModifiers.None, physical, null);
					Dispatcher.UIThread.RunJobs();
					seen.Add(toolbox.SelectedTile?.Kind);
				}

				window.KeyTextInput("b");
				Dispatcher.UIThread.RunJobs();
				seen.Add(toolbox.SelectedTile?.Kind);

				window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
				window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
				Dispatcher.UIThread.RunJobs();
				DocumentElement made = designer.ViewModel.Document.Get(ToolboxTests.Text.Parent().Child(1));
				TextBox? focused = TopLevel.GetTopLevel(designer)!.FocusManager!.GetFocusedElement() as TextBox;
				bool data = focused is not null && AutomationProperties.GetName(focused) == DesignerStrings.PropertyData;
				window.Close();

				return ((IReadOnlyList<NewElementKind?>)seen, made, data, open);
			},
			TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal([NewElementKind.Text, NewElementKind.Image, NewElementKind.PageBreak, NewElementKind.Text, NewElementKind.Barcode], visited);
		Assert.True(tipOpen);
		Assert.IsType<BarcodeElement>(inserted);
		Assert.True(dataFocused);
	}

	[Fact]
	public async Task GivenATileWhenDoubleClickedThenItsElementIsInsertedAfterTheChosenOne()
	{
		// Act
		DocumentElement inserted = await headless.Session.Dispatch(
			async () =>
			{
				(Window window, DocumentDesigner designer) = await ToolboxTests.Show();
				ListBox list = designer.ToolboxListForTests;
				designer.ViewModel.Choose(ToolboxTests.Text);
				ToolboxTileViewModel box = designer.ViewModel.Toolbox.Tiles.First(tile => tile.Kind == NewElementKind.Box);
				ListBoxItem item = (ListBoxItem)list.ContainerFromItem(box)!;
				Point at = item.TranslatePoint(new Point(item.Bounds.Width / 2, item.Bounds.Height / 2), window)!.Value;

				window.MouseDown(at, MouseButton.Left);
				window.MouseUp(at, MouseButton.Left);
				window.MouseDown(at, MouseButton.Left);
				window.MouseUp(at, MouseButton.Left);
				Dispatcher.UIThread.RunJobs();
				DocumentElement made = designer.ViewModel.Document.Get(ToolboxTests.Text.Parent().Child(1));
				window.Close();

				return made;
			},
			TestContext.Current.CancellationToken);

		// Assert: a box is made sized, as the toolbar made it
		Assert.IsType<BoxElement>(Assert.IsType<SizeElement>(inserted).Content);
	}

	[Fact]
	public async Task GivenTheToolboxWhenSetToIconsOnlyThenItNarrowsAndHidesTheNames()
	{
		// Act
		(double named, double compact, bool namesShown) = await headless.Session.Dispatch(
			async () =>
			{
				(Window window, DocumentDesigner designer) = await ToolboxTests.Show();
				Border toolbox = designer.GetVisualDescendants().OfType<Border>().First(border => border.Classes.Contains("toolbox"));
				double wide = toolbox.Bounds.Width;

				designer.IsToolboxCompact = true;
				Dispatcher.UIThread.RunJobs();
				window.UpdateLayout();
				double narrow = toolbox.Bounds.Width;
				bool shown = designer.ToolboxListForTests.GetVisualDescendants().OfType<TextBlock>()
					.Any(text => text.Text == DesignerStrings.ElementText && text.IsEffectivelyVisible);
				window.Close();

				return (wide, narrow, shown);
			},
			TestContext.Current.CancellationToken);

		// Assert
		Assert.True(compact < named / 2);
		Assert.False(namesShown);
	}

	/// <summary>
	/// Shows the designer in a window with the sample document, and waits for its pages to be drawn.
	/// </summary>
	/// <returns>The window and the designer.</returns>
	private static async Task<(Window Window, DocumentDesigner Designer)> Show()
	{
		DocumentDesigner designer = new DocumentDesigner();
		Window window = new Window { Content = designer, Width = 1200, Height = 800 };
		window.Show();
		designer.ViewModel.Open(SampleDocuments.Containers());

		for (int tries = 0; tries < 250 && designer.ViewModel.Canvas.Pages.Count == 0; tries++)
		{
			Dispatcher.UIThread.RunJobs();
			await Task.Delay(20).ConfigureAwait(true);
		}

		Dispatcher.UIThread.RunJobs();

		return (window, designer);
	}
}
