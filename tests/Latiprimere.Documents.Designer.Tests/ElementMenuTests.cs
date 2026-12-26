using Avalonia;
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
/// The menu on the chosen element (ADR 0081, D7 as amended, and D12), in a window in Avalonia's headless platform:
/// a right-click on the canvas or in the outline chooses what's under the pointer and opens it, and so do Shift+F10
/// and the Menu key, at what's chosen.
/// </summary>
/// <param name="headless">The headless session.</param>
public sealed class ElementMenuTests(HeadlessSessionFixture headless)
{
	/// <summary>The content's first element, text.</summary>
	private static readonly ElementPath Text = ElementPath.Root(DesignPart.Content).Child(0);

	[Fact]
	public async Task GivenTheCanvasWhenAnElementIsRightClickedThenItIsChosenAndTheMenuOpens()
	{
		// Act
		(OutlineTarget? chosen, bool open) = await headless.Session.Dispatch(
			async () =>
			{
				(Window window, DocumentDesigner designer, PageCanvas canvas) = await ElementMenuTests.Show();
				Point at = ElementMenuTests.CentreOf(designer, canvas, ElementMenuTests.Text);
				designer.ViewModel.SelectedNode = designer.ViewModel.Outline[0];

				window.MouseDown(at, MouseButton.Right);
				window.MouseUp(at, MouseButton.Right);
				Dispatcher.UIThread.RunJobs();
				(OutlineTarget? target, bool isOpen) = (designer.ViewModel.SelectedNode?.Target, designer.ElementMenuForTests.IsOpen);
				window.Close();

				return (target, isOpen);
			},
			TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(OutlineTarget.Element(ElementMenuTests.Text), chosen);
		Assert.True(open);
	}

	[Fact]
	public async Task GivenTheOutlineWhenAnItemIsRightClickedThenItIsChosenAndTheMenuOpens()
	{
		// Act
		(OutlineTarget? chosen, bool open) = await headless.Session.Dispatch(
			async () =>
			{
				(Window window, DocumentDesigner designer, _) = await ElementMenuTests.Show();
				TreeView outline = designer.GetVisualDescendants().OfType<TreeView>().First(tree => tree.Name == "OutlineTree");
				OutlineNodeViewModel node = designer.ViewModel.Outline[0].Find(OutlineTarget.Element(ElementMenuTests.Text))!;
				designer.ViewModel.SelectedNode = node;
				Dispatcher.UIThread.RunJobs();
				Control row = outline.TreeContainerFromItem(node)!;
				Point at = row.TranslatePoint(new Point(row.Bounds.Width / 2, 10), window)!.Value;
				designer.ViewModel.SelectedNode = designer.ViewModel.Outline[0];
				Dispatcher.UIThread.RunJobs();

				window.MouseDown(at, MouseButton.Right);
				window.MouseUp(at, MouseButton.Right);
				Dispatcher.UIThread.RunJobs();
				(OutlineTarget? target, bool isOpen) = (designer.ViewModel.SelectedNode?.Target, designer.ElementMenuForTests.IsOpen);
				window.Close();

				return (target, isOpen);
			},
			TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(OutlineTarget.Element(ElementMenuTests.Text), chosen);
		Assert.True(open);
	}

	[Theory]
	[InlineData(Key.F10, RawInputModifiers.Shift, PhysicalKey.F10)]
	[InlineData(Key.Apps, RawInputModifiers.None, PhysicalKey.ContextMenu)]
	public async Task GivenAnElementChosenOnTheCanvasWhenTheMenuKeyIsPressedThenTheMenuOpens(Key key, RawInputModifiers modifiers, PhysicalKey physical)
	{
		// Act
		(bool open, bool insertIntoEnabled, IReadOnlyList<string> names) = await headless.Session.Dispatch(
			async () =>
			{
				(Window window, DocumentDesigner designer, PageCanvas canvas) = await ElementMenuTests.Show();
				designer.ViewModel.Choose(ElementMenuTests.Text);
				canvas.Focus();
				Dispatcher.UIThread.RunJobs();

				window.KeyPress(key, modifiers, physical, null);
				window.KeyRelease(key, modifiers, physical, null);
				Dispatcher.UIThread.RunJobs();
				ContextMenu menu = designer.ElementMenuForTests;
				List<string> headers = menu.Items.OfType<MenuItem>().Select(item => (string)item.Header!).ToList();
				bool into = menu.Items.OfType<MenuItem>().First(item => (string?)item.Header == DesignerStrings.MenuInsertInto).Items.OfType<MenuItem>()
					.All(item => item.Command!.CanExecute(item.CommandParameter));
				bool isOpen = menu.IsOpen;
				window.Close();

				return (isOpen, into, headers);
			},
			TestContext.Current.CancellationToken);

		// Assert — text holds no list, so nothing can be inserted into it
		Assert.True(open);
		Assert.False(insertIntoEnabled);
		Assert.Contains(DesignerStrings.MenuInsertBefore, names);
		Assert.Contains(DesignerStrings.MenuChooseParent, names);
		Assert.Contains(DesignerStrings.MenuCut, names);
		Assert.Contains(DesignerStrings.MenuCopy, names);
		Assert.Contains(DesignerStrings.MenuPaste, names);
	}

	[Fact]
	public async Task GivenTextChosenOnTheCanvasWhenCtrlCAndCtrlVArePressedThenACopyIsPastedButNotFromATextBox()
	{
		// Act: Ctrl+C and Ctrl+V on the canvas, then Ctrl+V in the panel's text box
		(int before, int pasted, int typed) = await headless.Session.Dispatch(
			async () =>
			{
				(Window window, DocumentDesigner designer, PageCanvas canvas) = await ElementMenuTests.Show();
				designer.ViewModel.Choose(ElementMenuTests.Text);
				canvas.Focus();
				Dispatcher.UIThread.RunJobs();
				int count = ((PanelElement)designer.ViewModel.Document.Get(ElementPath.Root(DesignPart.Content))).Children().Count;

				foreach ((Key key, PhysicalKey physical) in new[] { (Key.C, PhysicalKey.C), (Key.V, PhysicalKey.V) })
				{
					window.KeyPress(key, RawInputModifiers.Control, physical, null);
					window.KeyRelease(key, RawInputModifiers.Control, physical, null);
					Dispatcher.UIThread.RunJobs();
				}

				int afterPaste = ((PanelElement)designer.ViewModel.Document.Get(ElementPath.Root(DesignPart.Content))).Children().Count;
				TextBox box = designer.GetVisualDescendants().OfType<TextBox>()
					.First(found => found.DataContext is PropertyEditorViewModel { Name: string name } && name == DesignerStrings.PropertyText);
				box.Focus();
				Dispatcher.UIThread.RunJobs();
				window.KeyPress(Key.V, RawInputModifiers.Control, PhysicalKey.V, null);
				window.KeyRelease(Key.V, RawInputModifiers.Control, PhysicalKey.V, null);
				Dispatcher.UIThread.RunJobs();
				int afterTyping = ((PanelElement)designer.ViewModel.Document.Get(ElementPath.Root(DesignPart.Content))).Children().Count;
				window.Close();

				return (count, afterPaste, afterTyping);
			},
			TestContext.Current.CancellationToken);

		// Assert: a text box keeps Ctrl+V for its own text
		Assert.Equal(before + 1, pasted);
		Assert.Equal(pasted, typed);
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
	/// Gets the centre of where an element is drawn, in the window.
	/// </summary>
	/// <param name="designer">The designer.</param>
	/// <param name="canvas">Its canvas.</param>
	/// <param name="path">The element.</param>
	/// <returns>The point.</returns>
	private static Point CentreOf(DocumentDesigner designer, PageCanvas canvas, ElementPath path)
	{
		designer.ViewModel.Choose(path);
		Dispatcher.UIThread.RunJobs();
		Rect place = canvas.SelectedPlace() ?? throw new InvalidOperationException("The element isn't drawn.");

		return canvas.TranslatePoint(place.Center, (Visual)TopLevel.GetTopLevel(canvas)!)!.Value;
	}
}
