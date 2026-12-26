using Latiprimere.Documents.Designer.Canvas;
using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Designer.Tests.Builders;
using Latiprimere.Documents.Designer.ViewModels;
using Latiprimere.Documents.Elements;
using Xunit;

namespace Latiprimere.Documents.Designer.Tests.ViewModels;

/// <summary>
/// The Panel (ADR 0081, D7 as amended on 2026-12-20): its mode changed in the properties, its items' placement by mode,
/// and the order placed ones are drawn. The content is a panel of one panel, with text after it.
/// </summary>
public sealed class PanelModeTests
{
	/// <summary>The content's panel.</summary>
	private static readonly ElementPath Content = ElementPath.Root(DesignPart.Content);

	/// <summary>The panel changed.</summary>
	private static readonly ElementPath Panel = PanelModeTests.Content.Child(0);

	/// <summary>Two places are the same to a tenth of a millimetre, as they're rounded.</summary>
	private static readonly Func<double, double, bool> Close = (one, other) => Math.Abs(one - other) < 0.3;

	[Theory]
	[InlineData(PanelMode.StackVertically)]
	[InlineData(PanelMode.StackHorizontally)]
	[InlineData(PanelMode.FlowHorizontally)]
	[InlineData(PanelMode.FlowVertically)]
	public async Task GivenAStackOrAFlowWhenPlacedAbsolutelyThenNothingMovesAndUndoPutsItBack(PanelMode from)
	{
		// Arrange — a text, one in a border, and an image's size
		PanelElement panel = new PanelElement
		{
			Mode    = from,
			Spacing = Length.FromMillimeters(3),
			Items   =
			[
				new PanelItem { Content = SampleDocuments.Text("One") },
				new PanelItem { Content = Decorate.Border(SampleDocuments.Text("Two")) },
				new PanelItem { Width = from == PanelMode.StackHorizontally ? ItemWidth.Auto() : null, Content = new SizeElement { Width = Length.FromMillimeters(25), Height = Length.FromMillimeters(20), Content = new BoxElement { Stroke = Color.Black } } },
			],
		};
		DocumentDesignerViewModel designer = await PanelModeTests.Show(panel);
		DesignDocument before = designer.Document;

		// Act
		PanelModeTests.SetMode(designer, PanelMode.Absolute);
		PanelElement placed = PanelModeTests.PanelOf(designer);
		double[] after = PanelModeTests.Boxes(designer.Document);
		designer.UndoCommand.Execute(null);

		// Assert
		Assert.Equal(PanelMode.Absolute, placed.Mode);
		Assert.All(placed.Items, item => Assert.False(item.Fill));
		Assert.Equal(PanelModeTests.Boxes(before), after, PanelModeTests.Close);

		// Text can still grow; what stretches to its row keeps the height it had there
		Assert.Null(placed.Items[0].Height);
		Assert.Equal(from is PanelMode.StackHorizontally or PanelMode.FlowHorizontally, placed.Items[1].Height is not null);

		// A size it came in is the item's now, not one more inside it
		Assert.IsType<BoxElement>(placed.Items[2].Content);
		Assert.Equal((25.0, 20.0), (Math.Round(placed.Items[2].Width!.Value.FixedWidth.Millimeters, 3), Math.Round(placed.Items[2].Height!.Value.Millimeters, 3)));
		Assert.Same(before, designer.Document);
	}

	[Fact]
	public async Task GivenPlacedItemsWhenStackedThenTheyGoInReadingOrderWithTheirSizes()
	{
		// Arrange — drawn in another order than they're read in: a pair side by side, and one under them
		PanelElement panel = PanelModeTests.Absolute(
			PanelModeTests.At("Under", 0, 30, 50, 12),
			PanelModeTests.At("Right", 60, 1, 40),
			PanelModeTests.At("Left", 5, 2, 30));

		// Act
		DocumentDesignerViewModel down = await PanelModeTests.Show(panel);
		PanelModeTests.SetMode(down, PanelMode.StackVertically);
		DocumentDesignerViewModel across = await PanelModeTests.Show(panel);
		PanelModeTests.SetMode(across, PanelMode.StackHorizontally);

		// Assert — widths are sizes one under another, and the items' own side by side; heights are sizes in both
		Assert.Equal(["Left", "Right", "Under"], PanelModeTests.Texts(down));
		Assert.Equal([30.0, 40, 50], PanelModeTests.PanelOf(down).Items.Select(item => Math.Round(((SizeElement)item.Content).Width!.Value.Millimeters, 3)));
		Assert.Equal(12, ((SizeElement)PanelModeTests.PanelOf(down).Items[2].Content).Height!.Value.Millimeters, 3);
		Assert.All(PanelModeTests.PanelOf(down).Items, item => Assert.Equal((null, null, null), (item.Width, item.X, item.Y)));
		Assert.Equal(["Left", "Right", "Under"], PanelModeTests.Texts(across));
		Assert.Equal([30.0, 40, 50], PanelModeTests.PanelOf(across).Items.Select(item => Math.Round(item.Width!.Value.FixedWidth.Millimeters, 3)));
		Assert.IsType<TextElement>(PanelModeTests.PanelOf(across).Items[0].Content);
		Assert.Null(((SizeElement)PanelModeTests.PanelOf(across).Items[2].Content).Width);
	}

	[Fact]
	public async Task GivenStacksWhenTurnedThenFixedWidthsAreKeptAndTheRestShare()
	{
		// Arrange
		PanelElement column = PanelElement.Stacked([SampleDocuments.Text("Shares"), new SizeElement { Width = Length.FromMillimeters(25), Content = SampleDocuments.Text("Sized") }]);
		PanelElement row = new PanelElement
		{
			Mode  = PanelMode.StackHorizontally,
			Items = [new PanelItem { Width = ItemWidth.Fixed(Length.FromMillimeters(30)), Content = SampleDocuments.Text("Fixed") }, new PanelItem { Width = ItemWidth.Relative(2), Content = SampleDocuments.Text("Shares") }],
		};

		// Act
		DocumentDesignerViewModel across = await PanelModeTests.Show(column);
		PanelModeTests.SetMode(across, PanelMode.StackHorizontally);
		DocumentDesignerViewModel down = await PanelModeTests.Show(row);
		PanelModeTests.SetMode(down, PanelMode.StackVertically);

		// Assert
		Assert.Equal([null, ItemWidth.Auto()], PanelModeTests.PanelOf(across).Items.Select(item => item.Width));
		Assert.Equal(30, Assert.IsType<SizeElement>(PanelModeTests.PanelOf(down).Items[0].Content).Width!.Value.Millimeters, 3);
		Assert.IsType<TextElement>(PanelModeTests.PanelOf(down).Items[1].Content);
	}

	[Theory]
	[InlineData(PanelMode.FlowHorizontally)]
	[InlineData(PanelMode.FlowVertically)]
	public async Task GivenAPanelWhenItsItemsFlowThenWidthsAreTheirSizesAndItsLinesAreAsFarApartAsItsItems(PanelMode mode)
	{
		// Arrange
		PanelElement row = new PanelElement
		{
			Mode    = PanelMode.StackHorizontally,
			Spacing = Length.FromMillimeters(3),
			Items   = [new PanelItem { Width = ItemWidth.Fixed(Length.FromMillimeters(30)), Content = SampleDocuments.Text("Fixed") }, new PanelItem { Width = ItemWidth.Relative(2), Content = SampleDocuments.Text("Shares") }],
		};
		DocumentDesignerViewModel fromRow = await PanelModeTests.Show(row);
		DocumentDesignerViewModel fromPlaces = await PanelModeTests.Show(PanelModeTests.Absolute(PanelModeTests.At("Under", 0, 30, 50), PanelModeTests.At("Over", 5, 2, 30)));

		// Act
		PanelModeTests.SetMode(fromRow, mode);
		PanelElement flow = PanelModeTests.PanelOf(fromRow);
		PanelModeTests.SetMode(fromPlaces, mode);
		PanelModeTests.SetMode(fromRow, PanelMode.StackHorizontally);

		// Assert
		Assert.Equal((mode, Length.FromMillimeters(3), Length.FromMillimeters(3)), (flow.Mode, flow.Spacing, flow.LineSpacing));
		Assert.All(flow.Items, item => Assert.Null(item.Width));
		Assert.Equal(30, Assert.IsType<SizeElement>(flow.Items[0].Content).Width!.Value.Millimeters, 3);
		Assert.IsType<TextElement>(flow.Items[1].Content);
		Assert.Equal(["Over", "Under"], PanelModeTests.Texts(fromPlaces));
		Assert.Equal([ItemWidth.Auto(), null], PanelModeTests.PanelOf(fromRow).Items.Select(item => item.Width));
	}

	[Fact]
	public async Task GivenAFlowWhenShownThenItHasTheSpaceBetweenItsLinesAndItsItemsHaveNoSecondWidth()
	{
		// Arrange
		PanelElement panel = new PanelElement
		{
			Mode  = PanelMode.FlowHorizontally,
			Items = [new PanelItem { Content = SampleDocuments.Text("One") }, new PanelItem { Width = ItemWidth.Fixed(Length.FromMillimeters(30)), Content = SampleDocuments.Text("Two") }],
		};
		DocumentDesignerViewModel designer = await PanelModeTests.Show(panel);

		// Act
		string[] own = designer.PropertyGroups[0].Editors.Select(editor => editor.Name).ToArray();
		PanelModeTests.Choose(designer, PanelModeTests.Panel.Child(0));
		bool placement = designer.PropertyGroups.Any(group => group.Name == DesignerStrings.GroupPlacement);
		PanelModeTests.Choose(designer, PanelModeTests.Panel.Child(1));
		string[] given = designer.PropertyGroups.Single(group => group.Name == DesignerStrings.GroupPlacement).Editors.Select(editor => editor.Name).ToArray();

		// Assert — a width the item has of its own, as from a template made in code, can be changed or cleared
		Assert.Equal([DesignerStrings.PropertyMode, DesignerStrings.PropertySpacing, DesignerStrings.PropertyLineSpacing], own);
		Assert.False(placement);
		Assert.Equal([DesignerStrings.PropertySlotWidth], given);
		Assert.Equal("Panel, flowing horizontally", designer.Outline[0].Children[0].Children[0].Title);
	}

	[Fact]
	public async Task GivenAnItemOfAFixedWidthWhenMovedIntoAFlowOrCopiedInItThenItKeepsItsWidth()
	{
		// Arrange — a flow of one item with a width of its own, and the text after it made an item of a row
		PanelElement flow = new PanelElement { Mode = PanelMode.FlowHorizontally, Items = [new PanelItem { Width = ItemWidth.Fixed(Length.FromMillimeters(30)), Content = SampleDocuments.Text("Card") }] };
		PanelElement row = new PanelElement { Mode = PanelMode.StackHorizontally, Items = [new PanelItem { Width = ItemWidth.Fixed(Length.FromMillimeters(40)), Content = SampleDocuments.Text("Fixed") }] };
		DocumentDesignerViewModel designer = await PanelModeTests.Show(flow);
		DesignDocument document = designer.Document.With(PanelModeTests.Content.Child(1), row);

		// Act
		PanelElement copied = (PanelElement)EditCommands.Duplicate(document, PanelModeTests.Panel.Child(0)).Document.Get(PanelModeTests.Panel);
		PanelElement moved = (PanelElement)EditCommands.Move(document, PanelModeTests.Content.Child(1).Child(0), PanelModeTests.Panel, 0).Document.Get(PanelModeTests.Panel);

		// Assert
		Assert.Equal([flow.Items[0].Width, flow.Items[0].Width], copied.Items.Select(item => item.Width));
		Assert.Null(moved.Items[0].Width);
		Assert.Equal(40, Assert.IsType<SizeElement>(moved.Items[0].Content).Width!.Value.Millimeters, 3);
	}

	[Fact]
	public async Task GivenAStackPlacedWhenStackedAgainThenWhatWasAsWideAsThePanelStillIs()
	{
		// Arrange
		DocumentDesignerViewModel designer = await PanelModeTests.Show(PanelElement.Stacked([SampleDocuments.Text("One"), SampleDocuments.Text("Two")]));

		// Act
		PanelModeTests.SetMode(designer, PanelMode.Absolute);
		await designer.Canvas.RedrawAsync(TimeSpan.Zero);
		PanelModeTests.SetMode(designer, PanelMode.StackVertically);

		// Assert
		Assert.Equal(["One", "Two"], PanelModeTests.Texts(designer));
		Assert.All(PanelModeTests.PanelOf(designer).Items, item => Assert.IsType<TextElement>(item.Content));
	}

	[Fact]
	public async Task GivenItemsThatCantBeWhereTheModePutsThemWhenItsChosenThenItsRefusedWithTheReason()
	{
		// Arrange — a stack over two pages, and two items too wide to be side by side
		DocumentDesignerViewModel over = await PanelModeTests.Show(PanelElement.Stacked([SampleDocuments.Text("One"), new PageBreakElement(), SampleDocuments.Text("Two")]));
		DocumentDesignerViewModel wide = await PanelModeTests.Show(PanelModeTests.Absolute(PanelModeTests.At("One", 0, 0, 120), PanelModeTests.At("Two", 0, 20, 120)));
		DesignDocument before = wide.Document;

		// Act
		ChoicePropertyEditorViewModel overMode = PanelModeTests.SetMode(over, PanelMode.Absolute);
		ChoicePropertyEditorViewModel wideMode = PanelModeTests.SetMode(wide, PanelMode.StackHorizontally);

		// Assert
		Assert.Equal(PanelMode.StackVertically, PanelModeTests.PanelOf(over).Mode);
		Assert.Contains(DesignerStrings.EditNotOnOnePage, overMode.Error, StringComparison.Ordinal);
		Assert.Same(before, wide.Document);
		Assert.False(string.IsNullOrEmpty(wideMode.Error));
	}

	[Fact]
	public async Task GivenItemsWhenChosenThenTheirPlacementIsWhatTheModeUses()
	{
		// Arrange
		DocumentDesignerViewModel designer = await PanelModeTests.Show(PanelElement.Stacked([SampleDocuments.Text("One"), Decorate.Border(SampleDocuments.Text("Two"))]));

		string[] placement(PanelMode mode, ElementPath item)
		{
			PanelModeTests.Choose(designer, PanelModeTests.Panel);
			PanelModeTests.SetMode(designer, mode);
			PanelModeTests.Choose(designer, item);

			return designer.PropertyGroups.FirstOrDefault(group => group.Name == DesignerStrings.GroupPlacement)?.Editors.Select(editor => editor.Name).ToArray() ?? [];
		}

		// Act
		string[] across = placement(PanelMode.StackHorizontally, PanelModeTests.Panel.Child(0));
		string[] down = placement(PanelMode.StackVertically, PanelModeTests.Panel.Child(0));
		await designer.Canvas.RedrawAsync(TimeSpan.Zero);
		string[] placed = placement(PanelMode.Absolute, PanelModeTests.Panel.Child(1).Child(0));

		// Assert — a bordered item is placed as any other
		Assert.Equal([DesignerStrings.PropertySlotWidth, DesignerStrings.PropertyShare, DesignerStrings.PropertyOnThePage], across);
		Assert.Empty(down);
		Assert.Equal([DesignerStrings.PropertyFillPanel, DesignerStrings.PropertyX, DesignerStrings.PropertyY, DesignerStrings.PropertyWidth, DesignerStrings.PropertyHeight], placed);
		Assert.DoesNotContain(designer.PropertyGroups.First(group => group.Name == DesignerStrings.GroupLayout).Editors, editor => editor.Name == DesignerStrings.PropertyWidth);
	}

	[Fact]
	public async Task GivenAPlacedItemWhenItFillsThePanelAndNoLongerDoesThenItsPlaceComesBack()
	{
		// Arrange
		DocumentDesignerViewModel designer = await PanelModeTests.Show(PanelModeTests.Absolute(PanelModeTests.At("One", 5, 6, 30), PanelModeTests.At("Two", 0, 20, 30)));
		PanelModeTests.Choose(designer, PanelModeTests.Panel.Child(0));
		PanelItem before = PanelModeTests.PanelOf(designer).Items[0];

		BooleanPropertyEditorViewModel fill()
		{
			return designer.PropertyGroups.SelectMany(group => group.Editors).OfType<BooleanPropertyEditorViewModel>().Single(editor => editor.Name == DesignerStrings.PropertyFillPanel);
		}

		// Act
		fill().Value = true;
		bool fills = PanelModeTests.PanelOf(designer).Items[0].Fill;
		string[] names = designer.PropertyGroups.First(group => group.Name == DesignerStrings.GroupPlacement).Editors.Select(editor => editor.Name).ToArray();
		fill().Value = false;

		// Assert
		Assert.True(fills);
		Assert.Equal([DesignerStrings.PropertyFillPanel], names);
		Assert.Equal(before, PanelModeTests.PanelOf(designer).Items[0]);
	}

	[Fact]
	public async Task GivenPlacedItemsWhenPutInFrontOrBehindThenTheyKeepTheirPlacesAndOnlyWhatCanMoveIsOffered()
	{
		// Arrange
		DocumentDesignerViewModel designer = await PanelModeTests.Show(PanelModeTests.Absolute(PanelModeTests.At("A", 1, 1, 30), PanelModeTests.At("B", 2, 2, 31), PanelModeTests.At("C", 3, 3, 32)));
		PanelItem[] items = PanelModeTests.PanelOf(designer).Items.ToArray();
		List<string> orders = new List<string>();
		PanelModeTests.Choose(designer, PanelModeTests.Panel.Child(0));
		(bool Forward, bool Backward) first = (designer.BringForwardCommand.CanExecute(null), designer.SendToBackCommand.CanExecute(null));

		// Act
		foreach (System.Windows.Input.ICommand command in new System.Windows.Input.ICommand[] { designer.BringForwardCommand, designer.BringToFrontCommand, designer.SendBackwardCommand, designer.SendToBackCommand })
		{
			command.Execute(null);
			orders.Add(string.Concat(PanelModeTests.Texts(designer)));
		}

		bool stillChosen = designer.SelectedNode!.Target.Equals(OutlineTarget.Element(PanelModeTests.Panel.Child(0)));
		PanelModeTests.Choose(designer, PanelModeTests.Content.Child(1));

		// Assert
		Assert.Equal((true, false), first);
		Assert.Equal(["BAC", "BCA", "BAC", "ABC"], orders);
		Assert.True(stillChosen);
		Assert.Equal(items.Select(item => (item.X, item.Y, item.Width)), PanelModeTests.PanelOf(designer).Items.Select(item => (item.X, item.Y, item.Width)));
		Assert.False(designer.BringToFrontCommand.CanExecute(null));
	}

	[Fact]
	public async Task GivenAPlacedItemInADecorationWhenMovedAndSizedThenTheItemIs()
	{
		// Arrange — as an image comes from the toolbox, in a size of its own
		PanelElement panel = PanelModeTests.Absolute(new PanelItem { X = Length.FromMillimeters(5), Y = Length.FromMillimeters(5), Width = ItemWidth.Fixed(Length.FromMillimeters(40)), Content = new SizeElement { Width = Length.FromMillimeters(40), Content = SampleDocuments.Text("Sized") } });
		DocumentDesignerViewModel designer = await PanelModeTests.Show(panel);
		ElementPath text = PanelModeTests.Panel.Child(0).Child(0);

		// Act
		bool moves = designer.HandlesOf(text).HasFlag(CanvasHandles.Move);
		designer.Move(text, Length.FromMillimeters(10).Points, 0, snap: false);
		double moved = PanelModeTests.PanelOf(designer).Items[0].X!.Value.Millimeters;
		designer.Size(text, Length.FromMillimeters(60).Points, null, snap: false);
		PanelItem sized = PanelModeTests.PanelOf(designer).Items[0];

		// Assert — one width, the item's
		Assert.True(moves);
		Assert.Equal(15, moved, 3);
		Assert.Equal(60, sized.Width!.Value.FixedWidth.Millimeters, 3);
		Assert.IsType<TextElement>(sized.Content);
	}

	[Fact]
	public async Task GivenAnImageWhenPutInAPanelPlacingItsItemsThenTheItemHasItsSizeAndTheImageIsChosen()
	{
		// Arrange
		DocumentDesignerViewModel designer = await PanelModeTests.Show(PanelModeTests.Absolute(PanelModeTests.At("A", 1, 1, 30)));

		// Act
		designer.InsertCommand.Execute(new NewElementSource(NewElementKind.Image));
		PanelItem item = PanelModeTests.PanelOf(designer).Items[1];

		// Assert
		Assert.IsType<ImageElement>(item.Content);
		Assert.Equal(40, item.Width!.Value.FixedWidth.Millimeters, 3);
		Assert.Equal(OutlineTarget.Element(PanelModeTests.Panel.Child(1)), designer.SelectedNode!.Target);
	}

	[Fact]
	public async Task GivenPanelsWhenOutlinedThenTheyreNamedByModeAndAPartByItself()
	{
		// Act
		DocumentDesignerViewModel designer = await PanelModeTests.Show(PanelModeTests.Absolute(PanelModeTests.At("A", 1, 1, 30)));
		OutlineNodeViewModel content = Assert.Single(designer.Outline[0].Children);

		// Assert
		Assert.Equal(("Content", "stacked vertically · 2 items"), (content.Title, content.Summary));
		Assert.Equal(("Panel, absolute positioning", "1 item"), (content.Children[0].Title, content.Children[0].Summary));
	}

	/// <summary>
	/// Makes a panel placing its items.
	/// </summary>
	/// <param name="items">The items.</param>
	/// <returns>The panel.</returns>
	private static PanelElement Absolute(params PanelItem[] items)
	{
		return new PanelElement { Mode = PanelMode.Absolute, Items = items };
	}

	/// <summary>
	/// Makes a placed text.
	/// </summary>
	/// <param name="text">The text.</param>
	/// <param name="x">Its left, in millimetres.</param>
	/// <param name="y">Its top.</param>
	/// <param name="width">Its width.</param>
	/// <param name="height">Its height, or <see langword="null"/>.</param>
	/// <returns>The item.</returns>
	private static PanelItem At(string text, double x, double y, double width, double? height = null)
	{
		return new PanelItem
		{
			X       = Length.FromMillimeters(x),
			Y       = Length.FromMillimeters(y),
			Width   = ItemWidth.Fixed(Length.FromMillimeters(width)),
			Height  = height is double tall ? Length.FromMillimeters(tall) : null,
			Content = SampleDocuments.Text(text),
		};
	}

	/// <summary>
	/// Opens a document of the panel, with text after it, laid out, and chooses the panel.
	/// </summary>
	/// <param name="panel">The panel.</param>
	/// <returns>The designer.</returns>
	private static async Task<DocumentDesignerViewModel> Show(PanelElement panel)
	{
		DesignDocument document = SampleDocuments.Containers() with { Header = null, Content = PanelElement.Stacked([panel, SampleDocuments.Text("After")]) };
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(document, TimeSpan.FromHours(1));
		await designer.Canvas.RedrawAsync(TimeSpan.Zero);
		PanelModeTests.Choose(designer, PanelModeTests.Panel);

		return designer;
	}

	/// <summary>
	/// Chooses an element.
	/// </summary>
	/// <param name="designer">The designer.</param>
	/// <param name="path">The element.</param>
	private static void Choose(DocumentDesignerViewModel designer, ElementPath path)
	{
		designer.SelectedNode = designer.Outline[0].Find(OutlineTarget.Element(path)) ?? throw new InvalidOperationException("The outline has no " + path + ".");
	}

	/// <summary>
	/// Chooses the panel's mode in its properties, of which it's the first.
	/// </summary>
	/// <param name="designer">The designer.</param>
	/// <param name="mode">The mode.</param>
	/// <returns>The property's editor.</returns>
	private static ChoicePropertyEditorViewModel SetMode(DocumentDesignerViewModel designer, PanelMode mode)
	{
		ChoicePropertyEditorViewModel editor = Assert.IsType<ChoicePropertyEditorViewModel>(designer.PropertyGroups[0].Editors[0]);
		Assert.Equal(DesignerStrings.PropertyMode, editor.Name);
		editor.SelectedIndex = (int)mode;

		return editor;
	}

	/// <summary>
	/// Gets the panel as it is now.
	/// </summary>
	/// <param name="designer">The designer.</param>
	/// <returns>The panel.</returns>
	private static PanelElement PanelOf(DocumentDesignerViewModel designer)
	{
		return (PanelElement)designer.Document.Get(PanelModeTests.Panel);
	}

	/// <summary>
	/// Gets the text in each of the panel's items.
	/// </summary>
	/// <param name="designer">The designer.</param>
	/// <returns>The texts.</returns>
	private static string[] Texts(DocumentDesignerViewModel designer)
	{
		return PanelModeTests.PanelOf(designer).Items.Select((item, index) =>
		{
			DocumentElement element = designer.Document.Get(Decorations.ElementOf(designer.Document, PanelModeTests.Panel.Child(index)));

			return string.Concat(((TextElement)element).Runs.OfType<PlainTextRun>().Select(run => run.Text));
		}).ToArray();
	}

	/// <summary>
	/// Lays a document out and gives where each item of the panel is, and what comes after it, in points.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <returns>Each one's left, top, width and height, one after another.</returns>
	private static double[] Boxes(DesignDocument document)
	{
		IReadOnlyList<ElementBox> boxes = CanvasLayout.LayOut(document).Pages[0].Boxes;

		return new[] { PanelModeTests.Panel.Child(0), PanelModeTests.Panel.Child(1), PanelModeTests.Panel.Child(2), PanelModeTests.Content.Child(1) }
			.Select(path => boxes.First(box => box.Path.Equals(path)))
			.SelectMany(box => new[] { box.X, box.Y, box.Width, box.Height })
			.ToArray();
	}
}
