using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Latiprimere.Documents.Designer.Canvas;
using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Tests.Builders;
using Latiprimere.Documents.Designer.Tests.Fixtures;
using Latiprimere.Documents.Designer.Tests.Models;
using Latiprimere.Documents.Elements;
using Xunit;

namespace Latiprimere.Documents.Designer.Tests;

/// <summary>
/// The model panel under the pointer (ADR 0081, D9 and VD-8 step 6), in a window in Avalonia's headless platform: its
/// arrows, and a value dragged to where there's no text for it.
/// </summary>
/// <param name="headless">The headless session.</param>
public sealed class ModelPanelTests(HeadlessSessionFixture headless)
{
	[Theory]
	[InlineData("ModelTree")]
	[InlineData("OutlineTree")]
	public async Task GivenAnItemWithOthersInItWhenItsArrowIsClickedThenItOpensOrCloses(string tree)
	{
		// Act
		(bool before, bool after) = await headless.Session.Dispatch(
			async () =>
			{
				(Window window, DocumentDesigner designer, _) = await ModelPanelTests.Show();
				TreeViewItem item = designer.FindControl<TreeView>(tree)!.GetVisualDescendants().OfType<TreeViewItem>()
					.First(row => row.ItemCount > 0);
				ToggleButton arrow = item.GetVisualDescendants().OfType<ToggleButton>().First();
				Point at = arrow.TranslatePoint(new Point(arrow.Bounds.Width / 2, arrow.Bounds.Height / 2), window)!.Value;
				bool was = item.IsExpanded;

				window.MouseDown(at, MouseButton.Left);
				window.MouseUp(at, MouseButton.Left);
				Dispatcher.UIThread.RunJobs();
				bool now = item.IsExpanded;
				window.Close();

				return (was, now);
			},
			TestContext.Current.CancellationToken);

		// Assert
		Assert.NotEqual(before, after);
	}

	[Fact]
	public async Task GivenAValueWhenDraggedOntoTheBlankPageThenItIsATextOfItsOwnWithALineShowingWhere()
	{
		// Act
		(bool shown, DocumentElement placed, bool cleared) = await headless.Session.Dispatch(
			async () =>
			{
				(Window window, DocumentDesigner designer, PageCanvas canvas) = await ModelPanelTests.Show();
				Rect page = PageCanvas.PlacePages(designer.ViewModel.Canvas.Pages, designer.ViewModel.Canvas.Zoom, canvas.Bounds.Width)[0];
				Point middle = canvas.TranslatePoint(page.Center, window)!.Value;
				TextBlock name = designer.FindControl<TreeView>("ModelTree")!.GetVisualDescendants().OfType<TextBlock>().First(block => block.Text == "Number");
				Point from = name.TranslatePoint(new Point(4, 4), window)!.Value;

				window.MouseDown(from, MouseButton.Left);
				window.MouseMove(new Point(from.X + 10, from.Y));
				window.MouseMove(middle);
				Dispatcher.UIThread.RunJobs();
				CanvasDropTarget? pending = designer.ViewModel.Canvas.Pending;
				window.MouseUp(middle, MouseButton.Left);
				Dispatcher.UIThread.RunJobs();
				DocumentElement made = ((PanelElement)designer.ViewModel.Document.Content).Children()[^1];
				bool gone = designer.ViewModel.Canvas.Pending is null;
				window.Close();

				return (pending is not null, made, gone);
			},
			TestContext.Current.CancellationToken);

		// Assert
		Assert.True(shown);
		Assert.Equal("{{Number}}", TextRuns.Format(Assert.IsType<TextElement>(placed).Runs));
		Assert.True(cleared);
	}

	/// <summary>
	/// Shows the designer with an empty document and a model, in a window, with its pages drawn.
	/// </summary>
	/// <returns>The window, the designer and its canvas.</returns>
	private static async Task<(Window Window, DocumentDesigner Designer, PageCanvas Canvas)> Show()
	{
		DocumentDesigner designer = new DocumentDesigner();
		using MemoryStream stream = new MemoryStream(Encoding.UTF8.GetBytes(ModelSamples.Order));
		designer.OpenModelDescription(stream, "shop.lpdm");
		Window window = new Window { Width = 1400, Height = 1000, Content = designer };
		window.Show();

		for (int tries = 0; tries < 250 && designer.ViewModel.Canvas.Pages.Count == 0; tries++)
		{
			Dispatcher.UIThread.RunJobs();
			await Task.Delay(20).ConfigureAwait(true);
		}

		Dispatcher.UIThread.RunJobs();

		return (window, designer, designer.GetVisualDescendants().OfType<PageCanvas>().Single());
	}
}
