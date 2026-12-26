using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Latiprimere.Documents.Designer.Canvas;
using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Tests.Builders;
using Latiprimere.Documents.Designer.Tests.Fixtures;
using Latiprimere.Documents.Designer.ViewModels;
using Latiprimere.Documents.Elements;
using Xunit;

namespace Latiprimere.Documents.Designer.Tests;

/// <summary>
/// Elements dragged with the pointer into and out of a panel with absolute positioning (ADR 0081 as amended on
/// 2026-12-26, step 4), in a window in Avalonia's headless platform. The content is a text, a panel with a box, and a
/// text.
/// </summary>
/// <param name="headless">The headless session.</param>
public sealed class DraggingAcrossPanelsTests(HeadlessSessionFixture headless)
{
	private static readonly ElementPath Content = ElementPath.Root(DesignPart.Content);
	private static readonly ElementPath Panel = DraggingAcrossPanelsTests.Content.Child(1).Child(0);

	[Fact]
	public async Task GivenTextWhenDraggedIntoThePanelThenItLandsUnderThePointer()
	{
		// Act
		DesignDocument document = await this.Drag(DraggingAcrossPanelsTests.Content.Child(0), DraggingAcrossPanelsTests.Panel, new Point(80, 20), esc: false);

		// Assert: the panel has moved up to first
		PanelElement panel = (PanelElement)document.Get(DraggingAcrossPanelsTests.Content.Child(0).Child(0));
		Assert.Equal(2, ((PanelElement)document.Content).Items.Count);
		Assert.IsType<TextElement>(panel.Items[1].Content);
		Assert.InRange(panel.Items[1].X!.Value.Millimeters, 70, 80);
	}

	[Fact]
	public async Task GivenAPlacedItemWhenDraggedOverTheLastTextThenItGoesInTheStack()
	{
		// Act
		DesignDocument document = await this.Drag(DraggingAcrossPanelsTests.Panel.Child(0), DraggingAcrossPanelsTests.Content.Child(2), new Point(5, 3), esc: false);

		// Assert
		PanelElement content = (PanelElement)document.Content;
		Assert.Equal(4, content.Items.Count);
		Assert.Empty(((PanelElement)document.Get(DraggingAcrossPanelsTests.Panel)).Items);
		Assert.Contains(content.Items, item => item.Content is SizeElement { Content: BoxElement });
	}

	[Fact]
	public async Task GivenAPlacedItemWhenDraggedOutAndBackThenItMovesFreelyInItsPanel()
	{
		// Act
		DesignDocument document = await this.Drag(DraggingAcrossPanelsTests.Panel.Child(0), DraggingAcrossPanelsTests.Panel, new Point(60, 20), esc: false, by: DraggingAcrossPanelsTests.Content.Child(2));

		// Assert
		PanelItem item = Assert.Single(((PanelElement)document.Get(DraggingAcrossPanelsTests.Panel)).Items);
		Assert.Equal(3, ((PanelElement)document.Content).Items.Count);
		Assert.True(item.X!.Value.Millimeters > 20);
		Assert.Equal(20, item.Width!.Value.FixedWidth.Millimeters, 3);
	}

	[Fact]
	public async Task GivenAPlacedItemOverTheStackWhenEscIsPressedThenNothingChanges()
	{
		// Act
		DesignDocument document = await this.Drag(DraggingAcrossPanelsTests.Panel.Child(0), DraggingAcrossPanelsTests.Content.Child(2), new Point(5, 3), esc: true);

		// Assert
		PanelItem item = Assert.Single(((PanelElement)document.Get(DraggingAcrossPanelsTests.Panel)).Items);
		Assert.Equal(10, item.X!.Value.Millimeters, 3);
	}

	private async Task<DesignDocument> Drag(ElementPath path, ElementPath onto, Point at, bool esc, ElementPath? by = null)
	{
		return await headless.Session.Dispatch(
			async () =>
			{
				DocumentDesigner designer = new DocumentDesigner();
				Window window = new Window { Content = designer, Width = 1200, Height = 800 };
				window.Show();
				designer.ViewModel.Open(DraggingAcrossPanelsTests.Document());

				for (int tries = 0; tries < 250 && designer.ViewModel.Canvas.Pages.Count == 0; tries++)
				{
					Dispatcher.UIThread.RunJobs();
					await Task.Delay(20).ConfigureAwait(true);
				}

				Dispatcher.UIThread.RunJobs();
				PageCanvas canvas = designer.GetVisualDescendants().OfType<PageCanvas>().Single();
				Point from = topLeft(path) + new Vector(8, 5);
				Point to = topLeft(onto) + (new Vector(Length.FromMillimeters(at.X).Points, Length.FromMillimeters(at.Y).Points) * designer.ViewModel.Canvas.Zoom * CanvasViewModel.PixelsPerPoint);

				window.MouseDown(from, MouseButton.Left);
				window.MouseMove(from + new Vector(0, 6));

				if (by is not null)
				{
					window.MouseMove(topLeft(by) + new Vector(20, 12));
					Dispatcher.UIThread.RunJobs();
				}

				window.MouseMove(to);
				Dispatcher.UIThread.RunJobs();

				if (esc)
				{
					window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
					window.KeyRelease(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
				}

				window.MouseUp(to, MouseButton.Left);
				Dispatcher.UIThread.RunJobs();
				DesignDocument result = designer.ViewModel.Document;
				window.Close();

				return result;

				Point topLeft(ElementPath element)
				{
					CanvasViewModel pages = designer.ViewModel.Canvas;
					Rect page = PageCanvas.PlacePages(pages.Pages, pages.Zoom, canvas.Bounds.Width)[0];
					double scale = pages.Zoom * CanvasViewModel.PixelsPerPoint;
					ElementBox box = pages.Pages[0].Boxes.First(found => found.Path.Equals(element));

					return canvas.TranslatePoint(new Point(page.X + (box.X * scale), page.Y + (box.Y * scale)), window)!.Value;
				}
			},
			TestContext.Current.CancellationToken);
	}

	private static DesignDocument Document()
	{
		PanelItem box = new PanelItem
		{
			X       = Length.FromMillimeters(10),
			Y       = Length.FromMillimeters(10),
			Width   = ItemWidth.Fixed(Length.FromMillimeters(20)),
			Height  = Length.FromMillimeters(10),
			Content = new BoxElement { Stroke = Color.Black }
		};

		return new DesignDocument
		{
			Page    = PageSettings.For(MediaSize.A4),
			Content = PanelElement.Stacked(
			[
				SampleDocuments.Text("Title"),
				new SizeElement { Height = Length.FromMillimeters(50), Content = new PanelElement { Mode = PanelMode.Absolute, Items = [box] } },
				SampleDocuments.Text("Below")
			])
		};
	}
}
