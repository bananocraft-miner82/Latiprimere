using Avalonia;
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
/// Elements sized by their handles on the canvas (ADR 0081, D7 as amended on 2026-12-19): through the size element
/// around them, with an image's corner keeping its proportions, and a double-click taking a size away; in a window
/// in Avalonia's headless platform where the pointer is needed.
/// </summary>
/// <param name="headless">The headless session.</param>
public sealed class CanvasSizingTests(HeadlessSessionFixture headless)
{
	/// <summary>The content's column.</summary>
	private static readonly ElementPath Content = ElementPath.Root(DesignPart.Content);

	[Fact]
	public void GivenAnImagesCornerWhenDraggedThenItKeepsItsProportionsAndAnyOtherCornerDoesnt()
	{
		// Arrange: a box twice as wide as it's high
		Rect box = new Rect(0, 0, 100, 50);
		CanvasDrag across = new CanvasDrag(CanvasDragKind.Corner, default, box, 1) { Proportions = 0.5, Now = new Point(100, 10) };
		CanvasDrag down = new CanvasDrag(CanvasDragKind.Corner, default, box, 1) { Proportions = 0.5, Now = new Point(10, 150) };
		CanvasDrag free = new CanvasDrag(CanvasDragKind.Corner, default, box, 1) { Now = new Point(100, 10) };

		// Act
		Rect? wider = across.Ghost(box);
		Rect? taller = down.Ghost(box);
		Rect? stretched = free.Ghost(box);

		// Assert
		Assert.Equal(new Rect(0, 0, 200, 100), wider);
		Assert.Equal(new Rect(0, 0, 400, 200), taller);
		Assert.Equal(new Rect(0, 0, 200, 60), stretched);
	}

	[Fact]
	public void GivenHandlesOnEachSideWhenDraggedThenWhatStaysPutKeepsToTheAnchor()
	{
		// Arrange: a box 100 by 50 pixels
		Rect box = new Rect(0, 0, 100, 50);

		// Act: a placed item's left edge 20 to the left; a centred element's right edge 10 to the right; a
		// right-aligned one's top edge 10 up; and a fit-inside image's top left corner 20 out, which keeps its
		// proportions by the way the pointer went further, down
		Rect? left = new CanvasDrag(CanvasDragKind.Right, default, box, 1) { FromLeft = true, AnchorX = 1, Now = new Point(-20, 0) }.Ghost(box);
		Rect? centred = new CanvasDrag(CanvasDragKind.Right, new Point(100, 0), box, 1) { AnchorX = 0.5, Now = new Point(110, 0) }.Ghost(box);
		Rect? top = new CanvasDrag(CanvasDragKind.Bottom, default, box, 1) { FromTop = true, AnchorY = 1, Now = new Point(0, -10) }.Ghost(box);
		CanvasDrag corner = new CanvasDrag(CanvasDragKind.Corner, default, box, 1) { FromLeft = true, FromTop = true, AnchorX = 1, AnchorY = 1, Proportions = 0.5, Now = new Point(-20, -20) };

		// Assert: the opposite edge, or the middle, stays put, and the handle stays under the pointer
		Assert.Equal(new Rect(-20, 0, 120, 50), left);
		Assert.Equal(new Rect(-10, 0, 120, 50), centred);
		Assert.Equal(new Rect(0, -10, 100, 60), top);
		Assert.Equal(new Rect(-40, -20, 140, 70), corner.Ghost(box));
		Assert.Equal((140, 70), corner.Size());
	}

	[Fact]
	public async Task GivenAPlacedItemWhenItsLeftEdgeIsDraggedThenItMovesAndItsRightEdgeStaysPut()
	{
		// Arrange: the sample's box placed at 5 mm, 20 mm wide
		ElementPath placed = CanvasSizingTests.Content.Child(2).Child(0);

		// Act: its left edge dragged 30 pixels to the left, without snapping
		(double moved, PanelItem item) = await headless.Session.Dispatch(
			async () =>
			{
				(Window window, DocumentDesigner designer, PageCanvas canvas) = await CanvasSizingTests.Show(SampleDocuments.Containers());
				double scale = designer.ViewModel.Canvas.Zoom * CanvasViewModel.PixelsPerPoint;
				Point edge = CanvasSizingTests.LeftEdge(designer, canvas, placed);
				Point to = new Point(edge.X - 30, edge.Y);

				window.MouseDown(edge, MouseButton.Left, RawInputModifiers.Alt);
				window.MouseMove(new Point(edge.X - 10, edge.Y), RawInputModifiers.Alt);
				window.MouseMove(to, RawInputModifiers.Alt);
				window.MouseUp(to, MouseButton.Left, RawInputModifiers.Alt);
				Dispatcher.UIThread.RunJobs();
				PanelItem result = ((PanelElement)designer.ViewModel.Document.Get(placed.Parent())).Items[0];
				window.Close();

				return (Length.FromPoints(30 / scale).Millimeters, result);
			},
			TestContext.Current.CancellationToken);

		// Assert: it's that much further left and wider, its right edge at 25 mm still
		Assert.InRange(item.X!.Value.Millimeters, 5 - moved - 0.2, 5 - moved + 0.2);
		Assert.InRange(item.X!.Value.Millimeters + item.Width!.Value.FixedWidth.Millimeters, 24.9, 25.1);
		Assert.Equal(10, item.Height!.Value.Millimeters, 1);
	}

	[Fact]
	public async Task GivenARightAlignedImageWhenItsLeftCornerIsDraggedOutThenItGrowsInProportion()
	{
		// Arrange: a picture twice as wide as it's high, 40 mm wide, aligned right
		ImageElement image = new ImageElement { Image = SampleImages.Wide() };
		DesignDocument document = EditCommands.InsertInto(SampleDocuments.Containers(), CanvasSizingTests.Content, 0, new SizeElement { Width = Length.FromMillimeters(40), Content = image }).Document;
		document = Alignments.SetAcross(document, CanvasSizingTests.Content.Child(0).Child(0), ElementAlignment.Right).Document;
		ElementPath path = document.Find(image)!;

		// Act: its bottom left corner dragged 40 pixels left, which an edge handle wouldn't be there to do
		(double grown, SizeElement size, CanvasHandles handles) = await headless.Session.Dispatch(
			async () =>
			{
				(Window window, DocumentDesigner designer, PageCanvas canvas) = await CanvasSizingTests.Show(document);
				double scale = designer.ViewModel.Canvas.Zoom * CanvasViewModel.PixelsPerPoint;
				designer.ViewModel.Choose(path);
				Dispatcher.UIThread.RunJobs();
				Rect place = canvas.SelectedPlace()!.Value;
				Point corner = canvas.TranslatePoint(place.BottomLeft, (Visual)TopLevel.GetTopLevel(canvas)!)!.Value;
				Point to = new Point(corner.X - 40, corner.Y);

				window.MouseDown(corner, MouseButton.Left, RawInputModifiers.Alt);
				window.MouseMove(new Point(corner.X - 10, corner.Y), RawInputModifiers.Alt);
				window.MouseMove(to, RawInputModifiers.Alt);
				window.MouseUp(to, MouseButton.Left, RawInputModifiers.Alt);
				Dispatcher.UIThread.RunJobs();
				(double, SizeElement, CanvasHandles) result = (
					Length.FromPoints(40 / scale).Millimeters,
					designer.ViewModel.Document.Get(designer.ViewModel.Document.Find(image)!.Parent()) as SizeElement ?? throw new InvalidOperationException("No size."),
					designer.ViewModel.HandlesOf(path));
				window.Close();

				return result;
			},
			TestContext.Current.CancellationToken);

		// Assert: 40 pixels wider, its height still following the picture
		Assert.True(handles.HasFlag(CanvasHandles.Proportional));
		Assert.InRange(size.Width!.Value.Millimeters, 40 + grown - 0.3, 40 + grown + 0.3);
		Assert.Null(size.Height);
	}

	[Fact]
	public async Task GivenTextInPaddingInASizeWhenItsRightEdgeIsDraggedAndDoubleClickedThenTheSizeChangesAndGoes()
	{
		// Arrange: a size 120 mm wide around padding around the text
		DesignDocument document = Decorate.In(SampleDocuments.Containers(), CanvasSizingTests.Content.Child(0), Decorate.Padding);
		document = EditCommands.SizeAround(document, CanvasSizingTests.Content.Child(0), Length.FromMillimeters(120), null).Document;
		ElementPath text = CanvasSizingTests.Content.Child(0).Child(0).Child(0);

		// Act
		(double expected, string? said, DocumentElement dragged, DocumentElement clicked) = await headless.Session.Dispatch(
			async () =>
			{
				(Window window, DocumentDesigner designer, PageCanvas canvas) = await CanvasSizingTests.Show(document);
				double scale = designer.ViewModel.Canvas.Zoom * CanvasViewModel.PixelsPerPoint;
				Point edge = CanvasSizingTests.RightEdge(designer, canvas, text);
				Point to = new Point(edge.X - 60, edge.Y);

				window.MouseDown(edge, MouseButton.Left, RawInputModifiers.None);
				window.MouseMove(new Point(edge.X - 20, edge.Y), RawInputModifiers.None);
				window.MouseMove(to, RawInputModifiers.None);
				Dispatcher.UIThread.RunJobs();
				string? status = designer.ViewModel.Canvas.Status;
				window.MouseUp(to, MouseButton.Left, RawInputModifiers.None);
				Dispatcher.UIThread.RunJobs();
				DocumentElement afterDrag = designer.ViewModel.Document.Get(CanvasSizingTests.Content.Child(0));

				await CanvasSizingTests.Redrawn(designer);
				Point now = CanvasSizingTests.RightEdge(designer, canvas, text);
				window.MouseDown(now, MouseButton.Left, RawInputModifiers.None);
				window.MouseUp(now, MouseButton.Left, RawInputModifiers.None);
				window.MouseDown(now, MouseButton.Left, RawInputModifiers.None);
				window.MouseUp(now, MouseButton.Left, RawInputModifiers.None);
				Dispatcher.UIThread.RunJobs();
				DocumentElement afterClicks = designer.ViewModel.Document.Get(CanvasSizingTests.Content.Child(0));
				window.Close();

				return (120 - Length.FromPoints(60 / scale).Millimeters, status, afterDrag, afterClicks);
			},
			TestContext.Current.CancellationToken);

		// Assert: the size, not the text, is 60 pixels narrower, to the millimetre; then it's gone, the padding kept
		SizeElement size = Assert.IsType<SizeElement>(dragged);
		Assert.InRange(size.Width!.Value.Millimeters, expected - 1, expected + 1);
		string label = DropPlaces.Label(((PaddingElement)size.Content).Content);
		Assert.Equal(DesignerStrings.FormatSizingWidth(DesignerStrings.FormatSizingAround(label), size.Width!.Value.Millimeters.ToString("0.#", System.Globalization.CultureInfo.CurrentCulture)), said);
		Assert.IsType<PaddingElement>(size.Content);
		Assert.IsType<TextElement>(Assert.IsType<PaddingElement>(clicked).Content);
	}

	[Fact]
	public async Task GivenARowWhenTheEdgeBetweenItsItemsIsDraggedThenTheFixedItemNarrows()
	{
		// Arrange: the sample's row, a share of the width and then 40 mm
		ElementPath row = CanvasSizingTests.Content.Child(1);

		// Act
		(double expected, PanelElement result) = await headless.Session.Dispatch(
			async () =>
			{
				(Window window, DocumentDesigner designer, PageCanvas canvas) = await CanvasSizingTests.Show(SampleDocuments.Containers());
				double scale = designer.ViewModel.Canvas.Zoom * CanvasViewModel.PixelsPerPoint;
				designer.ViewModel.Choose(row);
				Dispatcher.UIThread.RunJobs();
				Rect place = canvas.SelectedPlace() ?? throw new InvalidOperationException("The row isn't drawn.");
				ElementBox box = designer.ViewModel.Canvas.Pages[0].Boxes.First(found => found.Path.Equals(row));
				(double left, double width) = designer.ViewModel.Canvas.SelectedColumns(0)![0];
				Point edge = new Point(place.X + ((left + width - box.X) * scale), place.Center.Y);
				Visual top = (Visual)TopLevel.GetTopLevel(canvas)!;
				Point from = canvas.TranslatePoint(edge, top)!.Value;
				Point to = new Point(from.X + 30, from.Y);

				window.MouseDown(from, MouseButton.Left, RawInputModifiers.None);
				window.MouseMove(new Point(from.X + 10, from.Y), RawInputModifiers.None);
				window.MouseMove(to, RawInputModifiers.None);
				Dispatcher.UIThread.RunJobs();
				window.MouseUp(to, MouseButton.Left, RawInputModifiers.None);
				Dispatcher.UIThread.RunJobs();
				PanelElement after = (PanelElement)designer.ViewModel.Document.Get(row);
				window.Close();

				return (40 - Length.FromPoints(30 / scale).Millimeters, after);
			},
			TestContext.Current.CancellationToken);

		// Assert: the share is still a share, and the fixed width is narrower by as much as was dragged
		Assert.Equal(ItemSizing.Relative, result.Items[0].Width!.Value.Sizing);
		Assert.Equal(ItemSizing.Fixed, result.Items[1].Width!.Value.Sizing);
		Assert.InRange(result.Items[1].Width!.Value.FixedWidth.Millimeters, expected - 0.2, expected + 0.2);
	}

	[Fact]
	public async Task GivenTextWhenSizedFromTheKeyboardThenItsSizeStepsAndEscChoosesWhatsAroundIt()
	{
		// Act: three steps narrower, a tenth of one with Alt, then Esc
		(double before, DocumentElement sized, string? said, OutlineTarget? chosen) = await headless.Session.Dispatch(
			async () =>
			{
				(Window window, DocumentDesigner designer, PageCanvas canvas) = await CanvasSizingTests.Show(SampleDocuments.Containers());
				designer.ViewModel.Choose(CanvasSizingTests.Content.Child(0));
				Dispatcher.UIThread.RunJobs();
				double width = Length.FromPoints(designer.ViewModel.Canvas.Pages[0].Boxes.First(box => box.Path.Equals(CanvasSizingTests.Content.Child(0))).Width).Millimeters;
				canvas.Focus();
				RawInputModifiers keys = RawInputModifiers.Control | RawInputModifiers.Shift;

				for (int step = 0; step < 3; step++)
				{
					window.KeyPress(Key.Left, keys, PhysicalKey.ArrowLeft, null);
					Dispatcher.UIThread.RunJobs();
				}

				window.KeyPress(Key.Left, keys | RawInputModifiers.Alt, PhysicalKey.ArrowLeft, null);
				Dispatcher.UIThread.RunJobs();
				DocumentElement result = designer.ViewModel.Document.Get(CanvasSizingTests.Content.Child(0));
				string? status = designer.ViewModel.Canvas.Status;
				window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
				Dispatcher.UIThread.RunJobs();
				OutlineTarget? target = designer.ViewModel.SelectedNode?.Target;
				window.Close();

				return (width, result, status, target);
			},
			TestContext.Current.CancellationToken);

		// Assert: the steps add up, though the pages weren't drawn again between them; Esc chooses the column holding the
		// text and its new size, as a size is never chosen itself
		SizeElement size = Assert.IsType<SizeElement>(sized);
		Assert.InRange(size.Width!.Value.Millimeters, before - 3.15, before - 3.05);
		Assert.StartsWith(DesignerStrings.FormatSizingAround(DropPlaces.Label(size.Content)), said, StringComparison.Ordinal);
		Assert.Equal(OutlineTarget.Element(CanvasSizingTests.Content), chosen);
	}

	[Fact]
	public async Task GivenARowWithAnImageWhenItsEdgeIsDraggedPastTheImageThenItStopsAndThePagesStillLayOut()
	{
		// Arrange: a row of three, an image in the third, the second deleted, as the owner found
		ElementPath row = CanvasSizingTests.Content.Child(0);

		// Act: the edge dragged to the window's right
		(DesignDocument document, bool error, string? editError) = await headless.Session.Dispatch(
			async () =>
			{
				(Window window, DocumentDesigner designer, PageCanvas canvas) = await CanvasSizingTests.Show(Editing.WidthLimitsTests.RowWithImage());
				double scale = designer.ViewModel.Canvas.Zoom * CanvasViewModel.PixelsPerPoint;
				designer.ViewModel.Choose(row);
				Dispatcher.UIThread.RunJobs();
				Rect place = canvas.SelectedPlace() ?? throw new InvalidOperationException("The row isn't drawn.");
				ElementBox box = designer.ViewModel.Canvas.Pages[0].Boxes.First(found => found.Path.Equals(row));
				(double left, double width) = designer.ViewModel.Canvas.SelectedColumns(0)![0];
				Visual top = (Visual)TopLevel.GetTopLevel(canvas)!;
				Point from = canvas.TranslatePoint(new Point(place.X + ((left + width - box.X) * scale), place.Center.Y), top)!.Value;
				Point to = new Point(1190, from.Y);

				window.MouseDown(from, MouseButton.Left, RawInputModifiers.None);
				window.MouseMove(new Point(from.X + 10, from.Y), RawInputModifiers.None);
				window.MouseMove(to, RawInputModifiers.None);
				Dispatcher.UIThread.RunJobs();
				window.MouseUp(to, MouseButton.Left, RawInputModifiers.None);
				Dispatcher.UIThread.RunJobs();
				await CanvasSizingTests.Redrawn(designer);
				(DesignDocument, bool, string?) result = (designer.ViewModel.Document, designer.ViewModel.Canvas.HasError, designer.ViewModel.EditError);
				window.Close();

				return result;
			},
			TestContext.Current.CancellationToken);

		// Assert: the edge moved as far as the image lets it, and no further
		Assert.False(error);
		Assert.Null(editError);
		Assert.Null(Latiprimere.Documents.Designer.Canvas.CanvasLayout.WhyNot(document));
		PanelElement after = (PanelElement)document.Get(row);
		Assert.True(after.Items[0].Width!.Value.Share > after.Items[1].Width!.Value.Share);
	}

	[Fact]
	public async Task GivenAnImageInARowItemWhenWidenedFromTheKeyboardPastItsItemThenItStopsAndSaysSo()
	{
		// Act: far more steps wider than the item has room for
		(DesignDocument document, string? said) = await headless.Session.Dispatch(
			async () =>
			{
				(Window window, DocumentDesigner designer, PageCanvas canvas) = await CanvasSizingTests.Show(Editing.WidthLimitsTests.RowWithImage());
				designer.ViewModel.Choose(CanvasSizingTests.Content.Child(0).Child(1).Child(0));
				Dispatcher.UIThread.RunJobs();
				canvas.Focus();

				for (int step = 0; step < 150; step++)
				{
					window.KeyPress(Key.Right, RawInputModifiers.Control | RawInputModifiers.Shift, PhysicalKey.ArrowRight, null);
					Dispatcher.UIThread.RunJobs();
				}

				(DesignDocument, string?) result = (designer.ViewModel.Document, designer.ViewModel.Canvas.Status);
				window.Close();

				return result;
			},
			TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(DesignerStrings.SizingNoWider, said);
		Assert.Null(Latiprimere.Documents.Designer.Canvas.CanvasLayout.WhyNot(document));
		Assert.True(((SizeElement)document.Get(CanvasSizingTests.Content.Child(0).Child(1))).Width!.Value.Millimeters > 40);
	}

	[Fact]
	public async Task GivenAFitInsideImageWhenSizedFromTheKeyboardThenUpAndDownSizeItInProportion()
	{
		// Arrange: a picture twice as wide as it's high, in a size 40 mm wide
		ImageElement image = new ImageElement { Image = SampleImages.Wide() };
		DesignDocument document = EditCommands.InsertInto(SampleDocuments.Containers(), CanvasSizingTests.Content, 0, new SizeElement { Width = Length.FromMillimeters(40), Content = image }).Document;

		// Act: three steps taller
		(DocumentElement sized, string? said) = await headless.Session.Dispatch(
			async () =>
			{
				(Window window, DocumentDesigner designer, PageCanvas canvas) = await CanvasSizingTests.Show(document);
				designer.ViewModel.Choose(CanvasSizingTests.Content.Child(0).Child(0));
				Dispatcher.UIThread.RunJobs();
				canvas.Focus();

				for (int step = 0; step < 3; step++)
				{
					window.KeyPress(Key.Down, RawInputModifiers.Control | RawInputModifiers.Shift, PhysicalKey.ArrowDown, null);
					Dispatcher.UIThread.RunJobs();
				}

				(DocumentElement, string?) result = (designer.ViewModel.Document.Get(CanvasSizingTests.Content.Child(0)), designer.ViewModel.Canvas.Status);
				window.Close();

				return result;
			},
			TestContext.Current.CancellationToken);

		// Assert: 3 mm taller is 6 mm wider, and the size keeps only its width
		SizeElement size = Assert.IsType<SizeElement>(sized);
		Assert.Equal(46, size.Width!.Value.Millimeters, 1);
		Assert.Null(size.Height);
		Assert.Equal(DesignerStrings.FormatSizingBoth(DesignerStrings.FormatSizingAround(DropPlaces.Label(image)), "46", "23"), said);
	}

	[Fact]
	public async Task GivenTheChosenImageWhenItsAlignmentIsChosenInThePanelThenItsPlacedAndFocusComesBack()
	{
		// Arrange: an image in a size 40 mm wide
		ImageElement image = new ImageElement { Image = SampleImages.Wide() };
		DesignDocument document = EditCommands.InsertInto(SampleDocuments.Containers(), CanvasSizingTests.Content, 0, new SizeElement { Width = Length.FromMillimeters(40), Content = image }).Document;

		// Act: Right chosen in the panel's combo box
		(DocumentElement aligned, bool focused, ElementPath? chosen) = await headless.Session.Dispatch(
			async () =>
			{
				(Window window, DocumentDesigner designer, PageCanvas canvas) = await CanvasSizingTests.Show(document);
				designer.ViewModel.Choose(CanvasSizingTests.Content.Child(0).Child(0));
				Dispatcher.UIThread.RunJobs();
				ComboBox alignment = designer.GetVisualDescendants()
					.OfType<ComboBox>()
					.Single(box => box.DataContext is PropertyEditorViewModel { Name: string name } && name == DesignerStrings.PropertyAlignment);
				alignment.SelectedIndex = (int)ElementAlignment.Right;
				Dispatcher.UIThread.RunJobs();

				ComboBox again = designer.GetVisualDescendants()
					.OfType<ComboBox>()
					.Single(box => box.DataContext is PropertyEditorViewModel { Name: string name } && name == DesignerStrings.PropertyAlignment);
				(DocumentElement, bool, ElementPath?) result = (designer.ViewModel.Document.Get(CanvasSizingTests.Content.Child(0)), again.IsFocused, designer.ViewModel.Canvas.Selected);
				window.Close();

				return result;
			},
			TestContext.Current.CancellationToken);

		// Assert
		AlignElement align = Assert.IsType<AlignElement>(aligned);
		Assert.Equal(HorizontalAlignment.Right, align.Horizontal);
		Assert.True(focused);
		Assert.Equal(CanvasSizingTests.Content.Child(0).Child(0).Child(0), chosen);
	}

	[Fact]
	public async Task GivenAnImageInASizeInABorderWhenChosenThenTheOutlineHasOneItemAndThePanelItsDecorations()
	{
		// Arrange: an image 40 mm wide in a border (ADR 0081, D7 as amended on 2026-12-20, decorations as properties)
		ImageElement image = new ImageElement { Image = SampleImages.Wide() };
		DesignDocument document = EditCommands.InsertInto(SampleDocuments.Containers(), CanvasSizingTests.Content, 0, new SizeElement { Width = Length.FromMillimeters(40), Content = Decorate.Border(image) }).Document;

		// Act: the image chosen, then given padding in the panel
		(string[] items, string[] groups, string border, DocumentElement padded, bool focused) = await headless.Session.Dispatch(
			async () =>
			{
				(Window window, DocumentDesigner designer, PageCanvas canvas) = await CanvasSizingTests.Show(document);
				designer.ViewModel.Choose(CanvasSizingTests.Content.Child(0));
				Dispatcher.UIThread.RunJobs();
				string[] titles = designer.ViewModel.Outline[0].Children.Single(part => CanvasSizingTests.Content.Equals(part.Target.Path)).Children.Select(item => item.Title).ToArray();
				string[] headings = designer.ViewModel.PropertyGroups.Select(group => group.Name).ToArray();
				string thickness = designer.ViewModel.PropertyGroups.SelectMany(group => group.Editors).OfType<TextPropertyEditorViewModel>().Single(editor => editor.Name == DesignerStrings.PropertyBorder).Text;
				TextPropertyEditorViewModel padding = designer.ViewModel.PropertyGroups.SelectMany(group => group.Editors).OfType<TextPropertyEditorViewModel>().Single(editor => editor.Name == DesignerStrings.PropertyPadding);
				padding.Text = "2";
				padding.CommitCommand.Execute(null);
				Dispatcher.UIThread.RunJobs();
				TextBox box = designer.GetVisualDescendants()
					.OfType<TextBox>()
					.Single(found => found.DataContext is PropertyEditorViewModel { Property: DesignProperty property } && property.Group == DesignerStrings.GroupLayout && property.Name == DesignerStrings.PropertyPadding);
				(string[], string[], string, DocumentElement, bool) result = (titles, headings, thickness, designer.ViewModel.Document.Get(CanvasSizingTests.Content.Child(0)), box.IsFocused);
				window.Close();

				return result;
			},
			TestContext.Current.CancellationToken);

		// Assert: one item for the image, not three; its size and border under the headings; padding inside the border
		Assert.Equal(ElementDisplay.Name(image), items[0]);
		Assert.DoesNotContain(ElementDisplay.Name(new SizeElement { Content = image }), items);
		Assert.Contains(DesignerStrings.GroupLayout, groups);
		Assert.Contains(DesignerStrings.GroupAppearance, groups);
		Assert.Contains(DesignerStrings.GroupBehaviour, groups);
		Assert.Equal("0.35", border.Replace(",", ".", StringComparison.Ordinal));
		BorderElement bordered = Assert.IsType<BorderElement>(Assert.IsType<SizeElement>(padded).Content);
		Assert.Same(image, Assert.IsType<PaddingElement>(bordered.Content).Content);
		Assert.True(focused);
	}

	/// <summary>
	/// Shows the designer in a window with a document, and waits for its pages to be drawn.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <returns>The window, the designer and its canvas.</returns>
	private static async Task<(Window Window, DocumentDesigner Designer, PageCanvas Canvas)> Show(DesignDocument document)
	{
		DocumentDesigner designer = new DocumentDesigner();
		Window window = new Window { Content = designer, Width = 1200, Height = 800 };
		window.Show();
		designer.ViewModel.Open(document);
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
	/// Waits for the pages to be drawn again after an edit.
	/// </summary>
	/// <param name="designer">The designer.</param>
	/// <returns>A task for the wait.</returns>
	private static async Task Redrawn(DocumentDesigner designer)
	{
		IReadOnlyList<CanvasPage> before = designer.ViewModel.Canvas.Pages;

		for (int tries = 0; tries < 250 && ReferenceEquals(before, designer.ViewModel.Canvas.Pages); tries++)
		{
			Dispatcher.UIThread.RunJobs();
			await Task.Delay(20).ConfigureAwait(true);
		}

		Dispatcher.UIThread.RunJobs();
	}

	/// <summary>
	/// Chooses an element and gets the middle of its left edge, in the window.
	/// </summary>
	/// <param name="designer">The designer.</param>
	/// <param name="canvas">Its canvas.</param>
	/// <param name="path">The element.</param>
	/// <returns>The point.</returns>
	private static Point LeftEdge(DocumentDesigner designer, PageCanvas canvas, ElementPath path)
	{
		designer.ViewModel.Choose(path);
		Dispatcher.UIThread.RunJobs();
		Rect place = canvas.SelectedPlace() ?? throw new InvalidOperationException("The element isn't drawn.");

		return canvas.TranslatePoint(new Point(place.Left, place.Center.Y), (Visual)TopLevel.GetTopLevel(canvas)!)!.Value;
	}

	/// <summary>
	/// Chooses an element and gets the middle of its right edge, in the window.
	/// </summary>
	/// <param name="designer">The designer.</param>
	/// <param name="canvas">Its canvas.</param>
	/// <param name="path">The element.</param>
	/// <returns>The point.</returns>
	private static Point RightEdge(DocumentDesigner designer, PageCanvas canvas, ElementPath path)
	{
		designer.ViewModel.Choose(path);
		Dispatcher.UIThread.RunJobs();
		Rect place = canvas.SelectedPlace() ?? throw new InvalidOperationException("The element isn't drawn.");

		return canvas.TranslatePoint(new Point(place.Right, place.Center.Y), (Visual)TopLevel.GetTopLevel(canvas)!)!.Value;
	}
}
