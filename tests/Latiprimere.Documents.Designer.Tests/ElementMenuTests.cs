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
