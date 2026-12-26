using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Latiprimere.Documents.Designer.Canvas;
using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Designer.Tests.Builders;
using Latiprimere.Documents.Designer.Tests.Fixtures;
using Latiprimere.Documents.Designer.ViewModels;
using Latiprimere.Documents.Elements;
using Xunit;

namespace Latiprimere.Documents.Designer.Tests;

/// <summary>
/// Placing from the toolbox (ADR 0081, D7 as amended on 2026-12-18, and D12), in a window in Avalonia's headless
/// platform: a tile dragged onto the pages; a tile clicked, then the pages clicked where it goes; Ctrl+Enter and the
/// arrow keys; Esc putting a tile down; and the status line, which screen readers are told to read as it changes.
/// </summary>
/// <param name="headless">The headless session.</param>
public sealed class ToolboxPlacingTests(HeadlessSessionFixture headless)
{
	/// <summary>The content's column.</summary>
	private static readonly ElementPath Content = ElementPath.Root(DesignPart.Content);

	[Fact]
	public async Task GivenABarcodeTileWhenCtrlEnterAndTheArrowsAreUsedThenItIsPutWhereChosenWithItsDataFocused()
	{
		// Act
		(DocumentElement placed, bool dataFocused, string? started) = await headless.Session.Dispatch(
			async () =>
			{
				(Window window, DocumentDesigner designer, _) = await ToolboxPlacingTests.Show();
				designer.ViewModel.Choose(ToolboxPlacingTests.Content.Child(0));
				ToolboxPlacingTests.FocusTile(designer, NewElementKind.Barcode);

				ToolboxPlacingTests.Press(window, Key.Enter, PhysicalKey.Enter, RawInputModifiers.Control);
				string? status = designer.ViewModel.Canvas.Status;
				ToolboxPlacingTests.Press(window, Key.Down, PhysicalKey.ArrowDown, RawInputModifiers.None);
				ToolboxPlacingTests.Press(window, Key.Enter, PhysicalKey.Enter, RawInputModifiers.None);
				DocumentElement made = designer.ViewModel.Document.Get(ToolboxPlacingTests.Content.Child(1).Child(0));
				TextBox? focused = TopLevel.GetTopLevel(designer)!.FocusManager!.GetFocusedElement() as TextBox;
				bool data = focused is not null && AutomationProperties.GetName(focused) == DesignerStrings.PropertyData;
				window.Close();

				return (made, data, status);
			},
			TestContext.Current.CancellationToken);

		// Assert
		Assert.IsType<BarcodeElement>(placed);
		Assert.True(dataFocused);
		Assert.StartsWith(DesignerStrings.FormatPlacingNew(DesignerStrings.ElementBarcode, string.Empty)[..10], started, StringComparison.Ordinal);
	}

	[Fact]
	public async Task GivenATileWhenClickedAndThenThePagesClickedThenItsElementIsPutThere()
	{
		// Act
		(DocumentElement last, int count, bool stillHeld, NewElementKind? held) = await headless.Session.Dispatch(
			async () =>
			{
				(Window window, DocumentDesigner designer, PageCanvas canvas) = await ToolboxPlacingTests.Show();
				Point belowTable = ToolboxPlacingTests.PointIn(designer, canvas, ToolboxPlacingTests.Content.Child(3), 0.95);
				Point tile = ToolboxPlacingTests.TilePoint(designer, NewElementKind.Spacer);

				window.MouseDown(tile, MouseButton.Left);
				window.MouseUp(tile, MouseButton.Left);
				Dispatcher.UIThread.RunJobs();
				NewElementKind? picked = designer.ViewModel.Held?.Kind;
				window.MouseMove(belowTable);
				window.MouseDown(belowTable, MouseButton.Left);
				window.MouseUp(belowTable, MouseButton.Left);
				Dispatcher.UIThread.RunJobs();
				PanelElement content = (PanelElement)designer.ViewModel.Document.Content;
				(DocumentElement result, int children, bool held) = (content.Children()[^1], content.Children().Count, designer.ViewModel.Held is not null);
				window.Close();

				return (result, children, held, picked);
			},
			TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(NewElementKind.Spacer, held);
		Assert.Equal(5, count);
		Assert.IsType<SpacerElement>(last);
		Assert.False(stillHeld);
	}

	[Fact]
	public async Task GivenATileWhenDraggedOntoThePagesThenItsElementIsPutWhereItWasLetGo()
	{
		// Act
		DocumentElement placed = await headless.Session.Dispatch(
			async () =>
			{
				(Window window, DocumentDesigner designer, PageCanvas canvas) = await ToolboxPlacingTests.Show();
				Point afterText = ToolboxPlacingTests.PointIn(designer, canvas, ToolboxPlacingTests.Content.Child(0), 0.8);
				Point tile = ToolboxPlacingTests.TilePoint(designer, NewElementKind.Line);

				window.MouseDown(tile, MouseButton.Left);
				window.MouseMove(new Point(tile.X + 10, tile.Y));
				window.MouseMove(new Point((tile.X + afterText.X) / 2, (tile.Y + afterText.Y) / 2));
				window.MouseMove(afterText);
				Dispatcher.UIThread.RunJobs();
				window.MouseUp(afterText, MouseButton.Left);
				Dispatcher.UIThread.RunJobs();
				DocumentElement made = designer.ViewModel.Document.Get(ToolboxPlacingTests.Content.Child(1));
				window.Close();

				return made;
			},
			TestContext.Current.CancellationToken);

		// Assert
		Assert.IsType<LineElement>(placed);
	}

	[Fact]
	public async Task GivenAnEmptyDocumentWhenTilesAreDraggedAndClickedOntoTheBlankPageThenTheyArePutInTheContent()
	{
		// Act
		IReadOnlyList<DocumentElement> children = await headless.Session.Dispatch(
			async () =>
			{
				(Window window, DocumentDesigner designer, PageCanvas canvas) = await ToolboxPlacingTests.Show(DocumentDesigner.EmptyDocument());
				Rect page = PageCanvas.PlacePages(designer.ViewModel.Canvas.Pages, designer.ViewModel.Canvas.Zoom, canvas.Bounds.Width)[0];
				Point middle = canvas.TranslatePoint(page.Center, window)!.Value;
				Point tile = ToolboxPlacingTests.TilePoint(designer, NewElementKind.Text);

				// Dragged to the middle of the page
				IReadOnlyList<CanvasPage> before = designer.ViewModel.Canvas.Pages;
				window.MouseDown(tile, MouseButton.Left);
				window.MouseMove(new Point(tile.X + 10, tile.Y));
				window.MouseMove(new Point((tile.X + middle.X) / 2, (tile.Y + middle.Y) / 2));
				window.MouseMove(middle);
				Dispatcher.UIThread.RunJobs();
				window.MouseUp(middle, MouseButton.Left);
				Dispatcher.UIThread.RunJobs();

				// The pages are drawn again a moment after an edit; until then the canvas takes no drop
				for (int tries = 0; tries < 250 && ReferenceEquals(before, designer.ViewModel.Canvas.Pages); tries++)
				{
					Dispatcher.UIThread.RunJobs();
					await Task.Delay(20).ConfigureAwait(true);
				}

				Dispatcher.UIThread.RunJobs();

				// Picked up and put down below it, where the page is still blank
				Point barcode = ToolboxPlacingTests.TilePoint(designer, NewElementKind.Barcode);
				Point low = canvas.TranslatePoint(new Point(page.Center.X, page.Center.Y + 60), window)!.Value;
				window.MouseDown(barcode, MouseButton.Left);
				window.MouseUp(barcode, MouseButton.Left);
				Dispatcher.UIThread.RunJobs();

				// That finished typing in the text, so the pages are drawn once more before they take a drop
				for (int tries = 0; tries < 250 && canvas.NewDropAt(designer.ViewModel.Canvas, designer.ViewModel.Canvas.Held!.Value, new Point(page.Center.X, page.Center.Y + 60)) is null; tries++)
				{
					await Task.Delay(20).ConfigureAwait(true);
					Dispatcher.UIThread.RunJobs();
				}

				window.MouseMove(low);
				window.MouseDown(low, MouseButton.Left);
				window.MouseUp(low, MouseButton.Left);
				Dispatcher.UIThread.RunJobs();
				IReadOnlyList<DocumentElement> result = ((PanelElement)designer.ViewModel.Document.Content).Children();
				window.Close();

				return result;
			},
			TestContext.Current.CancellationToken);

		// Assert
		Assert.Collection(children, first => Assert.IsType<TextElement>(first), second => Assert.IsType<BarcodeElement>(second));
	}

	[Fact]
	public async Task GivenATilePickedUpWhenEscIsPressedThenItIsPutDownAndNothingChanges()
	{
		// Act
		(bool unchanged, NewElementKind? held, AutomationLiveSetting live, string? spoken) = await headless.Session.Dispatch(
			async () =>
			{
				(Window window, DocumentDesigner designer, _) = await ToolboxPlacingTests.Show();
				DesignDocument before = designer.ViewModel.Document;
				Point tile = ToolboxPlacingTests.TilePoint(designer, NewElementKind.Box);
				window.MouseDown(tile, MouseButton.Left);
				window.MouseUp(tile, MouseButton.Left);
				Dispatcher.UIThread.RunJobs();
				TextBlock status = designer.GetVisualDescendants().OfType<TextBlock>().Single(block => block.Name == "StatusLine");
				string? said = AutomationProperties.GetName(status);

				ToolboxPlacingTests.Press(window, Key.Escape, PhysicalKey.Escape, RawInputModifiers.None);
				(bool same, NewElementKind? kind) = (ReferenceEquals(before, designer.ViewModel.Document), designer.ViewModel.Held?.Kind);
				AutomationLiveSetting setting = AutomationProperties.GetLiveSetting(status);
				window.Close();

				return (same, kind, setting, said);
			},
			TestContext.Current.CancellationToken);

		// Assert
		Assert.True(unchanged);
		Assert.Null(held);
		Assert.Equal(AutomationLiveSetting.Polite, live);
		Assert.Equal(DesignerStrings.FormatDropHolding(DesignerStrings.ElementBox), spoken);
	}

	/// <summary>
	/// Presses and lets go of a key.
	/// </summary>
	/// <param name="window">The window.</param>
	/// <param name="key">The key.</param>
	/// <param name="physical">Its physical key.</param>
	/// <param name="keys">The keys held.</param>
	private static void Press(Window window, Key key, PhysicalKey physical, RawInputModifiers keys)
	{
		window.KeyPress(key, keys, physical, null);
		window.KeyRelease(key, keys, physical, null);
		Dispatcher.UIThread.RunJobs();
	}

	/// <summary>
	/// Puts the keyboard's focus on a tile, as Tab and the arrow keys would.
	/// </summary>
	/// <param name="designer">The designer.</param>
	/// <param name="kind">The tile's kind.</param>
	private static void FocusTile(DocumentDesigner designer, NewElementKind kind)
	{
		ToolboxTileViewModel tile = designer.ViewModel.Toolbox.Tiles.First(found => found.Kind == kind);
		designer.ViewModel.Toolbox.SelectedTile = tile;
		Dispatcher.UIThread.RunJobs();
		designer.ToolboxListForTests.ContainerFromItem(tile)!.Focus(NavigationMethod.Directional);
		Dispatcher.UIThread.RunJobs();
	}

	/// <summary>
	/// Gets the middle of a tile, in the window.
	/// </summary>
	/// <param name="designer">The designer.</param>
	/// <param name="kind">The tile's kind.</param>
	/// <returns>The point.</returns>
	private static Point TilePoint(DocumentDesigner designer, NewElementKind kind)
	{
		ListBox list = designer.ToolboxListForTests;
		ToolboxTileViewModel tile = designer.ViewModel.Toolbox.Tiles.First(found => found.Kind == kind);
		list.ScrollIntoView(tile);
		Dispatcher.UIThread.RunJobs();
		ListBoxItem item = (ListBoxItem)list.ContainerFromItem(tile)!;

		return item.TranslatePoint(new Point(item.Bounds.Width / 2, item.Bounds.Height / 2), (Visual)TopLevel.GetTopLevel(item)!)!.Value;
	}

	/// <summary>
	/// Gets a point in where an element is drawn, in the window: near its left, and down a share of its height. The
	/// element is chosen to find it, and the content chosen again after.
	/// </summary>
	/// <param name="designer">The designer.</param>
	/// <param name="canvas">Its canvas.</param>
	/// <param name="path">The element.</param>
	/// <param name="down">How far down, as a share of its height.</param>
	/// <returns>The point.</returns>
	private static Point PointIn(DocumentDesigner designer, PageCanvas canvas, ElementPath path, double down)
	{
		designer.ViewModel.Choose(path);
		Dispatcher.UIThread.RunJobs();
		Rect place = canvas.SelectedPlace() ?? throw new InvalidOperationException("The element isn't drawn.");
		designer.ViewModel.Choose(ToolboxPlacingTests.Content);
		Dispatcher.UIThread.RunJobs();
		Point at = new Point(place.X + 4, place.Y + (place.Height * down));

		return canvas.TranslatePoint(at, (Visual)TopLevel.GetTopLevel(canvas)!)!.Value;
	}

	/// <summary>
	/// Shows the designer in a window with a document, the sample's unless another is given, and waits for its pages
	/// to be drawn.
	/// </summary>
	/// <param name="document">The document, or <see langword="null"/> for the sample's.</param>
	/// <returns>The window, the designer and its canvas.</returns>
	private static async Task<(Window Window, DocumentDesigner Designer, PageCanvas Canvas)> Show(DesignDocument? document = null)
	{
		DocumentDesigner designer = new DocumentDesigner();
		Window window = new Window { Content = designer, Width = 1200, Height = 800 };
		window.Show();
		designer.ViewModel.Open(document ?? SampleDocuments.Containers());
		PageCanvas canvas = designer.GetVisualDescendants().OfType<PageCanvas>().Single();

		for (int tries = 0; tries < 250 && designer.ViewModel.Canvas.Pages.Count == 0; tries++)
		{
			Dispatcher.UIThread.RunJobs();
			await Task.Delay(20).ConfigureAwait(true);
		}

		Dispatcher.UIThread.RunJobs();
		Assert.NotEmpty(designer.ViewModel.Canvas.Pages);

		return (window, designer, canvas);
	}
}
