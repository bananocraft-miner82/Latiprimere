using Latiprimere.Documents.Designer.Canvas;
using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Designer.Tests.Builders;
using Latiprimere.Documents.Designer.ViewModels;
using Latiprimere.Documents.Elements;
using Xunit;

namespace Latiprimere.Documents.Designer.Tests.ViewModels;

/// <summary>
/// Aligning, spacing and sizing the chosen elements, and what the pages show as a placed item snaps, without a window
/// (ADR 0081 as amended on 2026-12-26, step 3).
/// </summary>
public sealed class ArrangingTests
{
	private static readonly ElementPath Content = ElementPath.Root(DesignPart.Content);

	/// <summary>The panel, 100 by 80 mm.</summary>
	private static readonly ElementPath Panel = ArrangingTests.Content.Child(0).Child(0);

	/// <summary>Three boxes: at 10, 10, 20 by 10 mm; at 35, 14, 10 by 20 mm; and at 80, 40, 10 by 10 mm.</summary>
	private static readonly PanelItem[] Three = [ArrangingTests.Box(10, 10, 20, 10), ArrangingTests.Box(35, 14, 10, 20), ArrangingTests.Box(80, 40, 10, 10)];

	[Theory]
	[InlineData((int)Arrangement.Left, "10,10 10,14 10,40")]
	[InlineData((int)Arrangement.Centre, "40,10 45,14 45,40")]
	[InlineData((int)Arrangement.Right, "70,10 80,14 80,40")]
	[InlineData((int)Arrangement.Top, "10,10 35,10 80,10")]
	[InlineData((int)Arrangement.Middle, "10,25 35,20 80,25")]
	[InlineData((int)Arrangement.Bottom, "10,40 35,30 80,40")]
	[InlineData((int)Arrangement.SpaceAcross, "10,10 50,14 80,40")]
	[InlineData((int)Arrangement.SpaceDown, "10,10 35,20 80,40")]
	public void GivenPlacedItemsWhenArrangedThenTheyTakeTheirPlacesInOneStepAndStayChosen(int arrangement, string expected)
	{
		// Arrange
		DocumentDesignerViewModel designer = ArrangingTests.Designer(ArrangingTests.Three);
		ArrangingTests.Choose(designer, 0, 1, 2);

		// Act
		designer.ArrangeCommand.Execute((Arrangement)arrangement);

		// Assert
		Assert.Equal(expected, ArrangingTests.Places(designer));
		Assert.Equal(3, designer.ChosenElements.Count);
		designer.UndoCommand.Execute(null);
		Assert.Equal("10,10 35,14 80,40", ArrangingTests.Places(designer));
		Assert.False(designer.UndoCommand.CanExecute(null));
	}

	[Fact]
	public void GivenPlacedItemsWhenMadeTheSameSizeThenAllAreAsWideAsTheWidestOrAsTallAsTheTallest()
	{
		// Arrange
		DocumentDesignerViewModel designer = ArrangingTests.Designer(ArrangingTests.Three);
		ArrangingTests.Choose(designer, 0, 1, 2);

		// Act
		designer.ArrangeCommand.Execute(Arrangement.SameWidth);
		designer.ArrangeCommand.Execute(Arrangement.SameHeight);

		// Assert
		Assert.All(ArrangingTests.Items(designer), item => Assert.Equal((20, 20), (item.Width!.Value.FixedWidth.Millimeters, item.Height!.Value.Millimeters)));
		Assert.Equal("10,10 35,14 80,40", ArrangingTests.Places(designer));
		Assert.Equal(DesignerStrings.FormatArrangedSameHeight(DesignerStrings.FormatSeveralName(3)), designer.Canvas.Status);
	}

	[Fact]
	public void GivenAFitInsideImageWhenMadeAsTallAsABoxThenItsWidthFollows()
	{
		// Arrange: a picture twice as wide as it's high, 20 mm wide
		PanelItem image = ArrangingTests.Box(50, 0, 20, null) with { Content = new ImageElement { Image = SampleImages.Wide() } };
		DocumentDesignerViewModel designer = ArrangingTests.Designer(ArrangingTests.Box(0, 0, 10, 15), image);
		ArrangingTests.Choose(designer, 0, 1);

		// Act
		designer.ArrangeCommand.Execute(Arrangement.SameHeight);

		// Assert
		PanelItem sized = ArrangingTests.Items(designer)[1];
		Assert.Equal(30, sized.Width!.Value.FixedWidth.Millimeters, 1);
		Assert.Null(sized.Height);
	}

	[Fact]
	public void GivenATextWithNoHeightOfItsOwnWhenBottomsAreAlignedThenTheHeightItsLaidOutAtCounts()
	{
		// Arrange
		PanelItem text = ArrangingTests.Box(50, 0, 30, null) with { Content = SampleDocuments.Text("T") };
		DocumentDesignerViewModel designer = ArrangingTests.Designer(ArrangingTests.Box(0, 10, 10, 20), text);
		double height = Length.FromPoints(CanvasLayout.Measure(designer.Document)[0].Boxes.First(box => box.Path.Equals(ArrangingTests.Panel.Child(1))).Height).Millimeters;
		ArrangingTests.Choose(designer, 0, 1);

		// Act
		designer.ArrangeCommand.Execute(Arrangement.Bottom);

		// Assert
		Assert.InRange(height, 2, 10);
		Assert.Equal(30 - height, ArrangingTests.Items(designer)[1].Y!.Value.Millimeters, 0.06);
		Assert.Null(ArrangingTests.Items(designer)[1].Height);
	}

	[Theory]
	[InlineData((int)Arrangement.Left, "0,10")]
	[InlineData((int)Arrangement.Centre, "40,10")]
	[InlineData((int)Arrangement.Right, "80,10")]
	[InlineData((int)Arrangement.Top, "10,0")]
	[InlineData((int)Arrangement.Middle, "10,35")]
	[InlineData((int)Arrangement.Bottom, "10,70")]
	public void GivenOnePlacedItemWhenAlignedThenItAlignsToItsPanel(int arrangement, string expected)
	{
		// Arrange
		DocumentDesignerViewModel designer = ArrangingTests.Designer(ArrangingTests.Three[0]);
		ArrangingTests.Choose(designer, 0);

		// Act
		designer.ArrangeCommand.Execute((Arrangement)arrangement);

		// Assert
		Assert.Equal(expected, ArrangingTests.Places(designer));
	}

	[Fact]
	public void GivenAPanelOnlyAsTallAsItsItemsWhenOneIsAlignedToItsBottomThenNothingChangesAndTheStatusLineSaysWhy()
	{
		// Arrange: no size around the panel, in a stack
		DesignDocument document = ArrangingTests.Document(ArrangingTests.Three);
		document = document with { Content = PanelElement.Stacked([document.Get(ArrangingTests.Panel)]) };
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(document, TimeSpan.FromHours(1));
		designer.Choose(ArrangingTests.Content.Child(0).Child(0));

		// Act
		designer.ArrangeCommand.Execute(Arrangement.Bottom);

		// Assert
		Assert.Same(document, designer.Document);
		Assert.Contains(DesignerStrings.EditNoPanelHeight, designer.Canvas.Status, StringComparison.Ordinal);
		Assert.Null(designer.EditError);
	}

	[Fact]
	public void GivenElementsInAStackWhenAlignedThenEachOnesAlignmentIsSetAndTheyStayChosen()
	{
		// Arrange: one of them with a border around it
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(
			new DesignDocument
			{
				Page    = PageSettings.For(MediaSize.A4),
				Content = PanelElement.Stacked([SampleDocuments.Text("A"), new BackgroundElement { Color = Color.Black, Content = SampleDocuments.Text("B") }])
			},
			TimeSpan.FromHours(1));
		designer.ChooseAll([ArrangingTests.Content.Child(0), ArrangingTests.Content.Child(1).Child(0)], add: false);

		// Act
		designer.ArrangeCommand.Execute(Arrangement.Centre);

		// Assert
		Assert.Equal(2, designer.ChosenElements.Count);
		Assert.All(designer.ChosenElements, path => Assert.IsType<TextElement>(designer.Document.Get(path)));
		Assert.All(designer.ChosenElements, path => Assert.Equal(ElementAlignment.Centre, Alignments.Across(designer.Document, path)));
		designer.UndoCommand.Execute(null);
		Assert.False(designer.UndoCommand.CanExecute(null));
	}

	[Fact]
	public void GivenWhatsChosenWhenAskedThenOnlyTheWaysThatApplyCanRun()
	{
		// Arrange
		DocumentDesignerViewModel designer = ArrangingTests.Designer(ArrangingTests.Three);
		Arrangement[] aligning = [Arrangement.Left, Arrangement.Centre, Arrangement.Right, Arrangement.Top, Arrangement.Middle, Arrangement.Bottom];
		Arrangement[] sizing = [Arrangement.SameWidth, Arrangement.SameHeight];
		Arrangement[] spacing = [Arrangement.SpaceAcross, Arrangement.SpaceDown];

		// Act
		Arrangement[] document = ArrangingTests.Ways(designer);
		ArrangingTests.Choose(designer, 0);
		Arrangement[] one = ArrangingTests.Ways(designer);
		ArrangingTests.Choose(designer, 0, 1);
		Arrangement[] two = ArrangingTests.Ways(designer);
		ArrangingTests.Choose(designer, 0, 1, 2);
		Arrangement[] three = ArrangingTests.Ways(designer);
		designer.ChooseAll([ArrangingTests.Panel.Child(0), ArrangingTests.Content.Child(1)], add: false);
		Arrangement[] mixed = ArrangingTests.Ways(designer);
		designer.Choose(ArrangingTests.Content.Child(1));
		Arrangement[] flowing = ArrangingTests.Ways(designer);

		// Assert
		Assert.Empty(document);
		Assert.Equivalent(aligning, one, strict: true);
		Assert.Equivalent(aligning.Concat(sizing), two, strict: true);
		Assert.Equivalent(aligning.Concat(sizing).Concat(spacing), three, strict: true);
		Assert.Empty(mixed);
		Assert.Equivalent(aligning.Append(Arrangement.Fill), flowing, strict: true);
	}

	[Fact]
	public void GivenAPlacedItemWhenDraggedNearAnothersCentreThenItShowsAndGoesThereAndAltDoesNot()
	{
		// Arrange: the last box, whose centre is at 85, 45, dragged so its centre is 0.8 mm off the second's, at 40, 24
		DocumentDesignerViewModel designer = ArrangingTests.Designer(ArrangingTests.Three);
		ElementPath path = ArrangingTests.Panel.Child(2);
		designer.Choose(path);
		(double across, double down) = (Length.FromMillimeters(-44.2).Points, Length.FromMillimeters(10.3).Points);

		// Act
		CanvasPreview preview = designer.PreviewMove(path, across, down)!;
		designer.Move(path, across, down, snap: true);
		string snapped = ArrangingTests.Places(designer);
		designer.UndoCommand.Execute(null);
		designer.Move(path, across, down, snap: false);

		// Assert: it goes where the preview showed it, on the line through both
		Assert.Equal("10,10 35,14 35,50", snapped);
		Assert.Equal(Length.FromMillimeters(-45).Points, preview.Left, 3);
		Assert.Equal(preview.Left, preview.Right, 6);
		Assert.Equal(Length.FromMillimeters(10).Points, preview.Top, 3);
		Assert.Contains(preview.Guides, guide => guide.IsUpright && Math.Abs(guide.At - Length.FromMillimeters(35 - 80).Points) < 0.01);
		Assert.All(preview.Guides, guide => Assert.True(guide.IsUpright));
		Assert.Equal("10,10 35,14 35.8,50.3", ArrangingTests.Places(designer));
	}

	[Fact]
	public void GivenAPlacedItemWhenItsRightEdgeIsDraggedThenOnlyThatEdgeSnapsAndIsShown()
	{
		// Arrange: the first box, 20 mm wide from 10 mm, dragged to end near the second's left, at 35 mm
		DocumentDesignerViewModel designer = ArrangingTests.Designer(ArrangingTests.Three);
		ElementPath path = ArrangingTests.Panel.Child(0);
		designer.Choose(path);
		double width = Length.FromMillimeters(24.2).Points;

		// Act
		CanvasPreview preview = designer.PreviewSize(path, width, null, 0, 0)!;
		designer.Size(path, width, null, snap: true);

		// Assert
		Assert.Equal((0, 0, 0), (preview.Left, preview.Top, preview.Bottom));
		Assert.Equal(Length.FromMillimeters(5).Points, preview.Right, 3);
		Assert.Equal(Length.FromMillimeters(25).Points, Assert.Single(preview.Guides).At, 3);
		Assert.Equal(25, ArrangingTests.Items(designer)[0].Width!.Value.FixedWidth.Millimeters, 3);
		Assert.Equal(10, ArrangingTests.Items(designer)[0].Height!.Value.Millimeters, 3);
	}

	[Fact]
	public void GivenAPlacedTextWithNoHeightWhenItsWidthIsDraggedThenItStillHasNone()
	{
		// Arrange
		DocumentDesignerViewModel designer = ArrangingTests.Designer(ArrangingTests.Box(10, 10, 30, null) with { Content = SampleDocuments.Text("Some words") });
		ElementPath path = ArrangingTests.Panel.Child(0);

		// Act
		designer.Size(path, Length.FromMillimeters(40).Points, null, snap: true);

		// Assert
		Assert.Equal(40, ArrangingTests.Items(designer)[0].Width!.Value.FixedWidth.Millimeters, 3);
		Assert.Null(ArrangingTests.Items(designer)[0].Height);
	}

	private static PanelItem Box(double x, double y, double width, double? height)
	{
		return new PanelItem
		{
			X       = Length.FromMillimeters(x),
			Y       = Length.FromMillimeters(y),
			Width   = ItemWidth.Fixed(Length.FromMillimeters(width)),
			Height  = height is double tall ? Length.FromMillimeters(tall) : null,
			Content = new BoxElement { Stroke = Color.Black }
		};
	}

	private static DesignDocument Document(params PanelItem[] items)
	{
		SizeElement size = new SizeElement
		{
			Width   = Length.FromMillimeters(100),
			Height  = Length.FromMillimeters(80),
			Content = new PanelElement { Mode = PanelMode.Absolute, Items = items }
		};

		return new DesignDocument { Page = PageSettings.For(MediaSize.A4), Content = PanelElement.Stacked([size, SampleDocuments.Text("Below")]) };
	}

	private static DocumentDesignerViewModel Designer(params PanelItem[] items)
	{
		return new DocumentDesignerViewModel(ArrangingTests.Document(items), TimeSpan.FromHours(1));
	}

	private static void Choose(DocumentDesignerViewModel designer, params int[] items)
	{
		designer.ChooseAll(items.Select(ArrangingTests.Panel.Child).ToArray(), add: false);
	}

	private static IReadOnlyList<PanelItem> Items(DocumentDesignerViewModel designer)
	{
		return ((PanelElement)designer.Document.Get(ArrangingTests.Panel)).Items;
	}

	private static string Places(DocumentDesignerViewModel designer)
	{
		return string.Join(' ', ArrangingTests.Items(designer).Select(item => FormattableString.Invariant($"{item.X!.Value.Millimeters:0.##},{item.Y!.Value.Millimeters:0.##}")));
	}

	private static Arrangement[] Ways(DocumentDesignerViewModel designer)
	{
		return Enum.GetValues<Arrangement>().Where(way => designer.ArrangeCommand.CanExecute(way)).ToArray();
	}
}
