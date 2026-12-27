using Latiprimere.Documents.Designer.Canvas;
using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Tests.Builders;
using Latiprimere.Documents.Designer.Tests.Fakes;
using Latiprimere.Documents.Designer.ViewModels;
using Latiprimere.Documents.Elements;
using Xunit;

namespace Latiprimere.Documents.Designer.Tests.ViewModels;

/// <summary>
/// The canvas's view model (ADR 0081, D6): the pages drawn, the zoom fitted or chosen within 25% to 800%, the element
/// at a point, and a design that can't be laid out reported.
/// </summary>
public sealed class CanvasViewModelTests
{
	[Fact]
	public async Task GivenADesignWhenDrawnThenItsPagesAreShownAndAClickChoosesTheInnermostElement()
	{
		// Arrange
		FakeCanvasEditor editor = new FakeCanvasEditor();
		CanvasViewModel canvas = new CanvasViewModel(SampleDocuments.Containers(), editor, TimeSpan.Zero);

		// Act
		await canvas.RedrawAsync(TimeSpan.Zero);
		ElementBox placed = canvas.Pages[0].Boxes.Single(box => box.Path.Equals(new ElementPath(DesignPart.Content, [2, 0])));
		canvas.ChooseAt(0, placed.X + 1, placed.Y + 1);

		// Assert
		Assert.Single(canvas.Pages);
		Assert.NotNull(canvas.Pages[0].Pixels);
		Assert.False(canvas.HasError);
		Assert.Equal(new ElementPath(DesignPart.Content, [2, 0]), editor.Chosen);
		Assert.Null(canvas.ElementAt(0, 1, 1));
		Assert.Null(canvas.ElementAt(3, 100, 100));
	}

	[Fact]
	public void GivenTheSpaceWhenFittedThenTheZoomFitsTheWidthOrTheWholePage()
	{
		// Arrange
		CanvasViewModel canvas = new CanvasViewModel(SampleDocuments.Containers(), new FakeCanvasEditor(), TimeSpan.FromHours(1));
		double width = PageSettings.For(MediaSize.A4).Width.Points * CanvasViewModel.PixelsPerPoint;
		double height = PageSettings.For(MediaSize.A4).Height.Points * CanvasViewModel.PixelsPerPoint;

		// Act
		canvas.SetViewport(1000, 600, 1);
		double fitWidth = canvas.Zoom;
		canvas.FitPageCommand.Execute(null);
		double fitPage = canvas.Zoom;

		// Assert
		Assert.Equal((1000 - (2 * CanvasViewModel.Gap)) / width, fitWidth, 6);
		Assert.Equal((600 - (2 * CanvasViewModel.Gap)) / height, fitPage, 6);
	}

	[Fact]
	public void GivenAFittedZoomWhenZoomedInAndOutThenItStepsAndStaysWithinItsLimits()
	{
		// Arrange
		CanvasViewModel canvas = new CanvasViewModel(SampleDocuments.Containers(), new FakeCanvasEditor(), TimeSpan.FromHours(1));
		canvas.SetViewport(1000, 600, 1);

		// Act
		canvas.ZoomInCommand.Execute(null);
		double stepped = canvas.Zoom;

		for (int i = 0; i < 30; i++)
		{
			canvas.ZoomInCommand.Execute(null);
		}

		double most = canvas.Zoom;

		for (int i = 0; i < 30; i++)
		{
			canvas.ZoomOutCommand.Execute(null);
		}

		// Assert
		Assert.Equal(CanvasFit.None, canvas.Fit);
		Assert.Equal(1.25, stepped);
		Assert.Equal(CanvasViewModel.MaxZoom, most);
		Assert.Equal(CanvasViewModel.MinZoom, canvas.Zoom);
		Assert.Equal("25%", canvas.ZoomText);
	}

	[Fact]
	public async Task GivenADesignThatCantBeLaidOutWhenDrawnThenWhyIsShownAndNoPages()
	{
		// Arrange
		DesignDocument design = SampleDocuments.Containers() with
		{
			Content = new SizeElement { Width = Length.FromMillimeters(10), Content = new BarcodeElement { Kind = BarcodeKind.Code128, Data = "123456", ModuleWidth = Length.FromMillimeters(1) } },
		};
		CanvasViewModel canvas = new CanvasViewModel(SampleDocuments.Containers(), new FakeCanvasEditor(), TimeSpan.Zero);
		await canvas.RedrawAsync(TimeSpan.Zero);

		// Act
		canvas.Show(design);
		await canvas.RedrawAsync(TimeSpan.Zero);

		// Assert
		Assert.True(canvas.HasError);
		Assert.StartsWith("The pages can't be laid out:", canvas.Error, StringComparison.Ordinal);
		Assert.Empty(canvas.Pages);
	}

	[Fact]
	public async Task GivenAPlacedItemChosenWhenNudgedThenTheEditorMovesItWithoutSnapping()
	{
		// Arrange
		FakeCanvasEditor editor = new FakeCanvasEditor { Handles = CanvasHandles.Move | CanvasHandles.Width | CanvasHandles.Height };
		CanvasViewModel canvas = new CanvasViewModel(SampleDocuments.Containers(), editor, TimeSpan.Zero);
		await canvas.RedrawAsync(TimeSpan.Zero);
		canvas.Selected = new ElementPath(DesignPart.Content, [2, 0]);

		// Act
		bool moved = canvas.NudgeSelected(0.5, 0);
		editor.Handles = CanvasHandles.None;
		bool flowing = canvas.NudgeSelected(0.5, 0);

		// Assert
		Assert.True(moved);
		Assert.False(flowing);
		Assert.Equal(["Move Content/2/0 1.42 0 False"], editor.Calls);
	}

	[Fact]
	public async Task GivenAFlowingElementChosenWhenDroppedElsewhereThenTheEditorMovesOrCopiesItThere()
	{
		// Arrange
		FakeCanvasEditor editor = new FakeCanvasEditor { Handles = CanvasHandles.Reorder };
		CanvasViewModel canvas = new CanvasViewModel(SampleDocuments.Containers(), editor, TimeSpan.Zero);
		await canvas.RedrawAsync(TimeSpan.Zero);
		canvas.Selected = new ElementPath(DesignPart.Content, [0]);
		ElementBox table = canvas.Pages[0].Boxes.First(box => box.Path.Equals(new ElementPath(DesignPart.Content, [3])));

		// Act
		CanvasDropTarget? below = canvas.DropAt(0, table.X + 5, table.Y + table.Height - 0.5, copying: false, edge: 2).Target;
		canvas.ReorderSelected(below!, copy: false);
		canvas.ReorderSelected(below!, copy: true);
		editor.Handles = CanvasHandles.None;
		CanvasDropTarget? placed = canvas.DropAt(0, table.X + 5, table.Y + table.Height - 0.5, copying: false, edge: 2).Target;

		// Assert
		Assert.NotNull(below);
		Assert.Null(placed);
		Assert.Equal(["Reorder Content/0 Content 4 False", "Reorder Content/0 Content 4 True"], editor.Calls);
	}

	[Fact]
	public async Task GivenTheFilledViewWhenAFlowingElementIsDraggedThenItGoesNowhere()
	{
		// Arrange
		FakeCanvasEditor editor = new FakeCanvasEditor { Handles = CanvasHandles.Reorder };
		DesignDocument design = SampleDocuments.Containers();
		CanvasViewModel canvas = new CanvasViewModel(design, editor, TimeSpan.Zero);
		canvas.Show(new CanvasView(design, null, Filled: true));
		await canvas.RedrawAsync(TimeSpan.Zero);
		canvas.Selected = new ElementPath(DesignPart.Content, [0]);
		ElementBox content = canvas.Pages[0].Boxes.First(box => box.Path.Equals(ElementPath.Root(DesignPart.Content)));

		// Act
		CanvasDropTarget? target = canvas.DropAt(0, content.X + 5, content.Y + content.Height - 1, copying: false, edge: 2).Target;

		// Assert
		Assert.Null(target);
	}

	[Fact]
	public async Task GivenATableChosenWhenItsColumnsAreAskedForThenEachIsWhereItsCellsLanded()
	{
		// Arrange
		FakeCanvasEditor editor = new FakeCanvasEditor { Handles = CanvasHandles.Columns };
		CanvasViewModel canvas = new CanvasViewModel(SampleDocuments.Containers(), editor, TimeSpan.Zero);
		await canvas.RedrawAsync(TimeSpan.Zero);
		canvas.Selected = new ElementPath(DesignPart.Content, [3]);

		// Act
		IReadOnlyList<(double Left, double Width)>? columns = canvas.SelectedColumns(0);

		// Assert
		Assert.NotNull(columns);
		Assert.Equal(2, columns.Count);
		Assert.Equal(3, columns[0].Width / columns[1].Width, 3);
		Assert.Equal(columns[0].Left + columns[0].Width, columns[1].Left, 3);
		Assert.Null(canvas.SelectedColumns(5));
	}
}
