using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Tests.Builders;
using Latiprimere.Documents.Designer.Tests.Fixtures;
using Latiprimere.Documents.Elements;
using Xunit;

namespace Latiprimere.Documents.Designer.Tests;

/// <summary>
/// Flowing elements dragged on the canvas to another place in the tree (ADR 0081, D7 as amended on 2026-12-18), in a
/// window in Avalonia's headless platform: moved, copied with Ctrl, or left where they were with Esc; and a click on
/// the chosen element still chooses what's innermost under it.
/// </summary>
/// <param name="headless">The headless session.</param>
public sealed class CanvasReorderTests(HeadlessSessionFixture headless)
{
	/// <summary>The content's column.</summary>
	private static readonly ElementPath Content = ElementPath.Root(DesignPart.Content);

	[Fact]
	public async Task GivenTextOnTheCanvasWhenDraggedBelowTheTableThenItIsMovedThereAndStaysChosen()
	{
		// Act
		(DesignDocument document, OutlineTarget? chosen) = await headless.Session.Dispatch(
			async () =>
			{
				(Window window, DocumentDesigner designer, PageCanvas canvas) = await CanvasReorderTests.Show();
				Point below = CanvasReorderTests.PointIn(designer, canvas, CanvasReorderTests.Content.Child(3), 0.9);
				Point text = CanvasReorderTests.PointIn(designer, canvas, CanvasReorderTests.Content.Child(0), 0.5);
				designer.ViewModel.SelectedNode = designer.ViewModel.Outline[0];
				Dispatcher.UIThread.RunJobs();

				CanvasReorderTests.Drag(window, text, below, RawInputModifiers.None);
				(DesignDocument result, OutlineTarget? target) = (designer.ViewModel.Document, designer.ViewModel.SelectedNode?.Target);
				window.Close();

				return (result, target);
			},
			TestContext.Current.CancellationToken);

		// Assert
		PanelElement content = (PanelElement)document.Content;
		Assert.Equal(4, content.Children().Count);
		Assert.IsType<TableElement>(content.Children()[2]);
		Assert.Equal("Hello ", ((PlainTextRun)((TextElement)content.Children()[3]).Runs[0]).Text);
		Assert.Equal(OutlineTarget.Element(CanvasReorderTests.Content.Child(3)), chosen);
	}

	[Fact]
	public async Task GivenTextOnTheCanvasWhenDraggedWithCtrlThenACopyIsPutThere()
	{
		// Act
		DesignDocument document = await headless.Session.Dispatch(
			async () =>
			{
				(Window window, DocumentDesigner designer, PageCanvas canvas) = await CanvasReorderTests.Show();
				Point below = CanvasReorderTests.PointIn(designer, canvas, CanvasReorderTests.Content.Child(3), 0.9);
				Point text = CanvasReorderTests.PointIn(designer, canvas, CanvasReorderTests.Content.Child(0), 0.5);

				CanvasReorderTests.Drag(window, text, below, RawInputModifiers.Control);
				DesignDocument result = designer.ViewModel.Document;
				window.Close();

				return result;
			},
			TestContext.Current.CancellationToken);

		// Assert
		PanelElement content = (PanelElement)document.Content;
		Assert.Equal(5, content.Children().Count);
		Assert.Equal(content.Children()[0], content.Children()[4]);
	}

	[Fact]
	public async Task GivenAnImageWhenDraggedBelowTheTableThenItKeepsItsSize()
	{
		// Act
		DocumentElement last = await headless.Session.Dispatch(
			async () =>
			{
				(Window window, DocumentDesigner designer, PageCanvas canvas) = await CanvasReorderTests.Show();

				// An image the toolbox made, 40 mm wide, after the text; then the pages are drawn again
				IReadOnlyList<Latiprimere.Documents.Designer.Canvas.CanvasPage> before = designer.ViewModel.Canvas.Pages;
				designer.ViewModel.Choose(CanvasReorderTests.Content.Child(0));
				designer.ViewModel.InsertNew(NewElementKind.Image);

				for (int tries = 0; tries < 250 && ReferenceEquals(before, designer.ViewModel.Canvas.Pages); tries++)
				{
					Dispatcher.UIThread.RunJobs();
					await Task.Delay(20).ConfigureAwait(true);
				}

				Dispatcher.UIThread.RunJobs();
				Point below = CanvasReorderTests.PointIn(designer, canvas, CanvasReorderTests.Content.Child(4), 0.9);
				Point image = CanvasReorderTests.PointIn(designer, canvas, CanvasReorderTests.Content.Child(1).Child(0), 0.5);
				CanvasReorderTests.Drag(window, image, below, RawInputModifiers.None);
				DocumentElement result = ((PanelElement)designer.ViewModel.Document.Content).Children()[^1];
				window.Close();

				return result;
			},
			TestContext.Current.CancellationToken);

		// Assert
		SizeElement size = Assert.IsType<SizeElement>(last);
		Assert.IsType<ImageElement>(size.Content);
		Assert.Equal(40, size.Width!.Value.Millimeters, 6);
	}

	[Fact]
	public async Task GivenADragUnderWayWhenEscIsPressedThenNothingChanges()
	{
		// Act
		(bool unchanged, bool canUndo) = await headless.Session.Dispatch(
			async () =>
			{
				(Window window, DocumentDesigner designer, PageCanvas canvas) = await CanvasReorderTests.Show();
				Point below = CanvasReorderTests.PointIn(designer, canvas, CanvasReorderTests.Content.Child(3), 0.9);
				Point text = CanvasReorderTests.PointIn(designer, canvas, CanvasReorderTests.Content.Child(0), 0.5);
				DesignDocument before = designer.ViewModel.Document;

				window.MouseDown(text, MouseButton.Left);
				window.MouseMove(new Point(text.X, text.Y + 10));
				window.MouseMove(below);
				Dispatcher.UIThread.RunJobs();
				window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
				window.KeyRelease(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
				window.MouseUp(below, MouseButton.Left);
				Dispatcher.UIThread.RunJobs();
				(bool same, bool undo) = (ReferenceEquals(before, designer.ViewModel.Document), designer.ViewModel.UndoCommand.CanExecute(null));
				window.Close();

				return (same, undo);
			},
			TestContext.Current.CancellationToken);

		// Assert
		Assert.True(unchanged);
		Assert.False(canUndo);
	}

	[Fact]
	public async Task GivenARowChosenWhenTextInItIsClickedThenTheTextIsChosen()
	{
		// Act
		(OutlineTarget? chosen, bool unchanged) = await headless.Session.Dispatch(
			async () =>
			{
				(Window window, DocumentDesigner designer, PageCanvas canvas) = await CanvasReorderTests.Show();
				ElementPath row = CanvasReorderTests.Content.Child(1);
				Point left = CanvasReorderTests.PointIn(designer, canvas, row.Child(0), 0.5);
				designer.ViewModel.Choose(row);
				Dispatcher.UIThread.RunJobs();
				DesignDocument before = designer.ViewModel.Document;

				window.MouseDown(left, MouseButton.Left);
				window.MouseUp(left, MouseButton.Left);
				Dispatcher.UIThread.RunJobs();
				(OutlineTarget? target, bool same) = (designer.ViewModel.SelectedNode?.Target, ReferenceEquals(before, designer.ViewModel.Document));
				window.Close();

				return (target, same);
			},
			TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(OutlineTarget.Element(CanvasReorderTests.Content.Child(1).Child(0)), chosen);
		Assert.True(unchanged);
	}

	/// <summary>
	/// Drags with the left button from one point to another, in steps, holding keys.
	/// </summary>
	/// <param name="window">The window.</param>
	/// <param name="from">Where to press.</param>
	/// <param name="to">Where to let go.</param>
	/// <param name="keys">The keys held.</param>
	private static void Drag(Window window, Point from, Point to, RawInputModifiers keys)
	{
		window.MouseDown(from, MouseButton.Left, keys);
		window.MouseMove(new Point(from.X, from.Y + 10), keys);
		window.MouseMove(new Point((from.X + to.X) / 2, (from.Y + to.Y) / 2), keys);
		window.MouseMove(to, keys);
		Dispatcher.UIThread.RunJobs();
		window.MouseUp(to, MouseButton.Left, keys);
		Dispatcher.UIThread.RunJobs();
	}

	/// <summary>
	/// Shows the designer in a window with the sample document, and waits for its pages to be drawn.
	/// </summary>
	/// <returns>The window, the designer and its canvas.</returns>
	private static async Task<(Window Window, DocumentDesigner Designer, PageCanvas Canvas)> Show()
	{
		DocumentDesigner designer = new DocumentDesigner();
		Window window = new Window { Content = designer, Width = 1200, Height = 800 };
		window.Show();
		designer.ViewModel.Open(SampleDocuments.Containers());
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

	/// <summary>
	/// Gets a point in where an element is drawn, in the window: across its middle, and down a share of its height.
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
		Point at = new Point(place.X + 4, place.Y + (place.Height * down));

		return canvas.TranslatePoint(at, (Visual)TopLevel.GetTopLevel(canvas)!)!.Value;
	}
}
