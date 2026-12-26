using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Designer.Tests.Builders;
using Latiprimere.Documents.Designer.ViewModels;
using Latiprimere.Documents.Elements;
using Xunit;

namespace Latiprimere.Documents.Designer.Tests.ViewModels;

/// <summary>
/// The properties several elements share, in the panel's editors, without a window (ADR 0081 as amended on
/// 2026-12-26, step 2).
/// </summary>
public sealed class SharedPropertiesTests
{
	private static readonly ElementPath Content = ElementPath.Root(DesignPart.Content);

	[Fact]
	public void GivenTwoTextsWhenChosenThenTheirStyleIsSharedAndTheirWordsAreNot()
	{
		// Act
		DocumentDesignerViewModel designer = SharedPropertiesTests.Texts("A", "B");

		// Assert
		Assert.True(SharedPropertiesTests.Has(designer, DesignerStrings.GroupTextStyle, DesignerStrings.PropertySize));
		Assert.True(SharedPropertiesTests.Has(designer, DesignerStrings.GroupData, DesignerStrings.PropertyWhen));
		Assert.False(SharedPropertiesTests.Has(designer, DesignerStrings.GroupElement, DesignerStrings.PropertyText));
		Assert.DoesNotContain(SharedPropertiesTests.Editors(designer), editor => editor.IsReadOnly || editor is ActionPropertyEditorViewModel);
	}

	[Fact]
	public void GivenATextAndABoxWhenChosenThenOnlyWhatBothHaveIsShown()
	{
		// Act
		DocumentDesignerViewModel designer = SharedPropertiesTests.Designer(SampleDocuments.Text("A"), new BoxElement { Stroke = Color.Black });

		// Assert
		Assert.True(SharedPropertiesTests.Has(designer, DesignerStrings.GroupAppearance, DesignerStrings.PropertyBackground));
		Assert.False(SharedPropertiesTests.Has(designer, DesignerStrings.GroupElement, DesignerStrings.PropertyStroke));
		Assert.False(SharedPropertiesTests.Has(designer, DesignerStrings.GroupTextStyle, DesignerStrings.PropertySize));
	}

	[Fact]
	public void GivenSizesThatDifferWhenOneIsTypedThenAllHaveItInOneStepAndUndoShowsSeveralAgain()
	{
		// Arrange
		DocumentDesignerViewModel designer = SharedPropertiesTests.Texts("A", "B", "C");
		SharedPropertiesTests.Style(designer, 1, style => style.WithSize(20));
		NumberPropertyEditorViewModel size = SharedPropertiesTests.Size(designer);
		(string text, string? placeholder) = (size.Text, size.Placeholder);

		// Act
		size.Text = "14";
		size.Commit();

		// Assert
		Assert.Equal((string.Empty, DesignerStrings.SeveralValues), (text, placeholder));
		Assert.Equal([14, 14, 14], SharedPropertiesTests.Sizes(designer));
		Assert.Null(SharedPropertiesTests.Size(designer).Placeholder);
		Assert.Equal(3, designer.ChosenElements.Count);
		designer.UndoCommand.Execute(null);
		Assert.Equal(20, SharedPropertiesTests.Sizes(designer)[1]);
		Assert.Equal(3, designer.ChosenElements.Count);
		Assert.Equal(DesignerStrings.SeveralValues, SharedPropertiesTests.Size(designer).Placeholder);
	}

	[Fact]
	public void GivenSizesThatDifferWhenLookedAtOrCommittedUntouchedThenNothingChanges()
	{
		// Arrange
		DocumentDesignerViewModel designer = SharedPropertiesTests.Texts("A", "B");
		SharedPropertiesTests.Style(designer, 1, style => style.WithSize(20));
		DesignDocument before = designer.Document;

		// Act: as when the focus only passes through every box
		foreach (IValueBox box in SharedPropertiesTests.Editors(designer).OfType<IValueBox>().ToList())
		{
			box.Commit();
		}

		// Assert
		Assert.Same(before, designer.Document);
	}

	[Fact]
	public void GivenSizesThatDifferWhenSteppedThenEachStepsFromItsOwn()
	{
		// Arrange
		DocumentDesignerViewModel designer = SharedPropertiesTests.Texts("A", "B");
		double first = SharedPropertiesTests.Sizes(designer)[0];
		SharedPropertiesTests.Style(designer, 1, style => style.WithSize(20));

		// Act
		SharedPropertiesTests.Size(designer).Step(up: true, fine: false);

		// Assert
		Assert.Equal([first + 1, 21], SharedPropertiesTests.Sizes(designer));
	}

	[Fact]
	public void GivenBoldOnOneWhenTickedThenAllAreBoldAndTickedAgainThenNone()
	{
		// Arrange
		DocumentDesignerViewModel designer = SharedPropertiesTests.Texts("A", "B");
		SharedPropertiesTests.Style(designer, 1, style => style with { IsBold = true });
		BooleanPropertyEditorViewModel bold = SharedPropertiesTests.Editor<BooleanPropertyEditorViewModel>(designer, DesignerStrings.PropertyBold);
		bool? mixed = bold.Value;

		// Act: a box goes from neither to off
		bold.Value = false;
		bool[] ticked = SharedPropertiesTests.Styles(designer).Select(style => style.IsBold).ToArray();
		SharedPropertiesTests.Editor<BooleanPropertyEditorViewModel>(designer, DesignerStrings.PropertyBold).Value = false;

		// Assert
		Assert.Null(mixed);
		Assert.Equal([true, true], ticked);
		Assert.All(SharedPropertiesTests.Styles(designer), style => Assert.False(style.IsBold));
	}

	[Fact]
	public void GivenAlignmentsThatDifferWhenOneIsChosenThenAllHaveIt()
	{
		// Arrange
		DocumentDesignerViewModel designer = SharedPropertiesTests.Designer(
			SampleDocuments.Text("A"),
			SampleDocuments.Text("B") with { Alignment = TextAlignment.Center });
		ChoicePropertyEditorViewModel alignment = SharedPropertiesTests.Editor<ChoicePropertyEditorViewModel>(designer, DesignerStrings.PropertyAlignment);
		int mixed = alignment.SelectedIndex;

		// Act
		alignment.SelectedIndex = EnumChoices.IndexOf(TextAlignment.Right);

		// Assert
		Assert.Equal(-1, mixed);
		Assert.All(SharedPropertiesTests.Items(designer), item => Assert.Equal(TextAlignment.Right, ((TextElement)item).Alignment));
	}

	[Fact]
	public void GivenFontsThatDifferWhenOneIsChosenThenAllHaveItAndTheFallbackIsSharedOnlyThen()
	{
		// Arrange
		DocumentDesignerViewModel designer = SharedPropertiesTests.Texts("A", "B");
		SharedPropertiesTests.Style(designer, 1, style => style.WithFamily(FontFamily.Times));
		FontPropertyEditorViewModel font = SharedPropertiesTests.Editor<FontPropertyEditorViewModel>(designer, DesignerStrings.PropertyFont);
		(int mixed, bool fallback) = (font.SelectedIndex, SharedPropertiesTests.Has(designer, DesignerStrings.GroupTextStyle, DesignerStrings.PropertyFallbackFont));

		// Act
		font.SelectedIndex = font.Choices.ToList().IndexOf(FontFamily.Courier.Name);

		// Assert
		Assert.Equal((-1, false), (mixed, fallback));
		Assert.All(SharedPropertiesTests.Styles(designer), style => Assert.Equal(FontFamily.Courier.Name, style.Family.Name));
		Assert.True(SharedPropertiesTests.Has(designer, DesignerStrings.GroupTextStyle, DesignerStrings.PropertyFallbackFont));
	}

	[Fact]
	public void GivenABackgroundOnOneWhenAColourOrNoneIsUsedThenAllHaveItAndStayChosen()
	{
		// Arrange: a decoration, which changes what's around each element
		DocumentDesignerViewModel designer = SharedPropertiesTests.Designer(
			SampleDocuments.Text("A"),
			new BackgroundElement { Color = Color.Black, Content = SampleDocuments.Text("B") },
			SampleDocuments.Text("C"));
		ColorPropertyEditorViewModel background = SharedPropertiesTests.Editor<ColorPropertyEditorViewModel>(designer, DesignerStrings.PropertyBackground);
		(string? placeholder, bool none) = (background.Placeholder, background.HasNoColor);

		// Act
		background.Use("#FF0000");
		DocumentElement[] red = SharedPropertiesTests.Items(designer);
		int chosen = designer.ChosenElements.Count;
		designer.UndoCommand.Execute(null);
		SharedPropertiesTests.Editor<ColorPropertyEditorViewModel>(designer, DesignerStrings.PropertyBackground).Use(string.Empty);

		// Assert
		Assert.Equal((DesignerStrings.SeveralValues, false), (placeholder, none));
		Assert.All(red, item => Assert.Equal(Color.FromRgb(255, 0, 0), Assert.IsType<BackgroundElement>(item).Color));
		Assert.Equal(3, chosen);
		Assert.All(SharedPropertiesTests.Items(designer), item => Assert.IsType<TextElement>(item));
		Assert.Equal(3, designer.ChosenElements.Count);
	}

	[Fact]
	public void GivenPaddingsThatDifferWhenOneSideIsSetThenEachKeepsItsOthers()
	{
		// Arrange
		DocumentDesignerViewModel designer = SharedPropertiesTests.Designer(SharedPropertiesTests.Padded("2 3 4 5"), SharedPropertiesTests.Padded("2 6 4 5"));
		EdgesPropertyEditorViewModel padding = SharedPropertiesTests.Editor<EdgesPropertyEditorViewModel>(designer, DesignerStrings.PropertyPadding);
		string?[] shown = padding.Sides.Select(side => side.Placeholder ?? side.Text).ToArray();

		// Act
		padding.Sides[0].Text = "9";
		padding.Sides[0].Commit();

		// Assert
		Assert.False(padding.IsSame);
		Assert.Equal(["2", DesignerStrings.SeveralShort, "4", "5"], shown);
		Assert.Equal(["9 3 4 5", "9 6 4 5"], SharedPropertiesTests.Paddings(designer));
	}

	[Fact]
	public void GivenPaddingsThatDifferWhenSteppedOrEmptiedThenEachStepsOrLosesItsOwn()
	{
		// Arrange
		DocumentDesignerViewModel designer = SharedPropertiesTests.Designer(SharedPropertiesTests.Padded("2"), SharedPropertiesTests.Padded("6"));

		// Act
		EdgesPropertyEditorViewModel padding = SharedPropertiesTests.Editor<EdgesPropertyEditorViewModel>(designer, DesignerStrings.PropertyPadding);
		(bool same, string? placeholder) = (padding.IsSame, padding.All.Placeholder);
		padding.All.Step(up: true, fine: false);
		string[] stepped = SharedPropertiesTests.Paddings(designer);
		padding = SharedPropertiesTests.Editor<EdgesPropertyEditorViewModel>(designer, DesignerStrings.PropertyPadding);
		bool cleared = padding.All.Clear();
		padding.All.Commit();

		// Assert
		Assert.Equal((true, DesignerStrings.SeveralShort), (same, placeholder));
		Assert.Equal([PropertyValues.FormatLength(Length.FromMillimeters(2.5)), PropertyValues.FormatLength(Length.FromMillimeters(6.5))], stepped);
		Assert.True(cleared);
		Assert.All(SharedPropertiesTests.Items(designer), item => Assert.IsType<TextElement>(item));
	}

	[Fact]
	public void GivenWidthsThatDifferWhenEmptiedAndCommittedThenAllAreTakenAwayAndEscKeepsThem()
	{
		// Arrange
		DocumentDesignerViewModel designer = SharedPropertiesTests.Designer(SharedPropertiesTests.Sized(40), SharedPropertiesTests.Sized(50));
		NumberPropertyEditorViewModel width = SharedPropertiesTests.Editor<NumberPropertyEditorViewModel>(designer, DesignerStrings.PropertyWidth);

		// Act
		width.Clear();
		(string? emptied, bool canRevert) = (width.Placeholder, width.CanRevert);
		width.Revert();
		width.Commit();
		bool kept = SharedPropertiesTests.Items(designer).All(item => item is SizeElement);
		width.Clear();
		width.Commit();

		// Assert
		Assert.Equal((null, true), (emptied, canRevert));
		Assert.True(kept);
		Assert.All(SharedPropertiesTests.Items(designer), item => Assert.IsType<TextElement>(item));
	}

	[Fact]
	public void GivenAValueThatMustBeThereWhenEmptiedThenItIsNot()
	{
		// Arrange: a text always has a size
		DocumentDesignerViewModel designer = SharedPropertiesTests.Texts("A", "B");
		SharedPropertiesTests.Style(designer, 1, style => style.WithSize(20));

		// Act and assert
		Assert.False(SharedPropertiesTests.Size(designer).Clear());
	}

	[Fact]
	public void GivenAWidthOneHasNoRoomForWhenTypedThenNoneIsChangedAndItSaysWhy()
	{
		// Arrange: the second in a panel 60 mm wide
		DocumentDesignerViewModel designer = SharedPropertiesTests.Designer(
			SharedPropertiesTests.Sized(40),
			new SizeElement { Width = Length.FromMillimeters(60), Content = PanelElement.Stacked([SharedPropertiesTests.Sized(50)]) });
		designer.ChooseAll([SharedPropertiesTests.Content.Child(0), SharedPropertiesTests.Content.Child(1).Child(0).Child(0)], add: false);
		DesignDocument before = designer.Document;
		NumberPropertyEditorViewModel width = SharedPropertiesTests.Editor<NumberPropertyEditorViewModel>(designer, DesignerStrings.PropertyWidth);

		// Act
		width.Text = "100";
		width.Commit();

		// Assert
		Assert.Same(before, designer.Document);
		Assert.True(width.HasError);
		Assert.Equal(2, designer.ChosenElements.Count);
	}

	[Fact]
	public void GivenConditionsThatDifferWhenOneIsTypedThenAllHaveItOnTheOutside()
	{
		// Arrange
		DocumentDesignerViewModel designer = SharedPropertiesTests.Designer(
			SampleDocuments.Text("A") with { When = "Paid" },
			new BackgroundElement { Color = Color.Black, Content = SampleDocuments.Text("B") });
		PathPropertyEditorViewModel when = SharedPropertiesTests.Editor<PathPropertyEditorViewModel>(designer, DesignerStrings.PropertyWhen);
		string? placeholder = when.Placeholder;

		// Act
		when.Text = "Shown";
		when.Commit();

		// Assert
		Assert.Equal(DesignerStrings.SeveralValues, placeholder);
		Assert.All(SharedPropertiesTests.Items(designer), item => Assert.Equal("Shown", item.When));
	}

	[Fact]
	public void GivenPlacedItemsWhenOneXIsTypedThenAllAreThere()
	{
		// Arrange
		DocumentDesignerViewModel designer = SharedPropertiesTests.Open(new PanelElement { Mode = PanelMode.Absolute, Items = [SharedPropertiesTests.Placed(10), SharedPropertiesTests.Placed(40)] });
		NumberPropertyEditorViewModel x = SharedPropertiesTests.Editor<NumberPropertyEditorViewModel>(designer, DesignerStrings.PropertyX);

		// Act
		x.Text = "15";
		x.Commit();

		// Assert
		Assert.All(((PanelElement)designer.Document.Content).Items, placed => Assert.Equal(15, placed.X!.Value.Millimeters, 3));
	}

	private static DocumentDesignerViewModel Texts(params string[] texts)
	{
		return SharedPropertiesTests.Designer(texts.Select(text => (DocumentElement)SampleDocuments.Text(text)).ToArray());
	}

	private static DocumentDesignerViewModel Designer(params DocumentElement[] elements)
	{
		return SharedPropertiesTests.Open(PanelElement.Stacked(elements));
	}

	private static DocumentDesignerViewModel Open(PanelElement content)
	{
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(new DesignDocument { Page = PageSettings.For(MediaSize.A4), Content = content }, TimeSpan.FromHours(1));
		designer.SelectedNode = designer.Outline[0];
		designer.ChooseAllCommand.Execute(null);

		return designer;
	}

	private static PanelItem Placed(double x)
	{
		return new PanelItem { X = Length.FromMillimeters(x), Y = Length.Zero, Width = ItemWidth.Fixed(Length.FromMillimeters(20)), Content = SampleDocuments.Text("T") };
	}

	private static PaddingElement Padded(string edges)
	{
		return new PaddingElement { Padding = PropertyValues.ParseEdges(edges), Content = SampleDocuments.Text("P") };
	}

	private static SizeElement Sized(double width)
	{
		return new SizeElement { Width = Length.FromMillimeters(width), Content = SampleDocuments.Text("S") };
	}

	private static void Style(DocumentDesignerViewModel designer, int index, Func<TextStyle, TextStyle> change)
	{
		ElementPath path = SharedPropertiesTests.Content.Child(index);
		TextElement text = (TextElement)designer.Document.Get(path);
		designer.Change(document => document.With(path, text with { Runs = text.Runs.Select(run => run with { Style = change(run.Style ?? document.DefaultTextStyle) }).ToArray() }));
		designer.ChooseAllCommand.Execute(null);
	}

	private static DocumentElement[] Items(DocumentDesignerViewModel designer)
	{
		return ((PanelElement)designer.Document.Content).Items.Select(item => item.Content).ToArray();
	}

	private static TextStyle[] Styles(DocumentDesignerViewModel designer)
	{
		return SharedPropertiesTests.Items(designer).Select(item => ((TextElement)item).Runs[0].Style ?? designer.Document.DefaultTextStyle).ToArray();
	}

	private static double[] Sizes(DocumentDesignerViewModel designer)
	{
		return SharedPropertiesTests.Styles(designer).Select(style => style.Size).ToArray();
	}

	private static string[] Paddings(DocumentDesignerViewModel designer)
	{
		return SharedPropertiesTests.Items(designer).Select(item => PropertyValues.FormatEdges(((PaddingElement)item).Padding)).ToArray();
	}

	private static List<PropertyEditorViewModel> Editors(DocumentDesignerViewModel designer)
	{
		return designer.PropertyGroups.SelectMany(group => group.Editors).ToList();
	}

	private static bool Has(DocumentDesignerViewModel designer, string group, string name)
	{
		return designer.PropertyGroups.Any(shown => shown.Name == group && shown.Editors.Any(editor => editor.Name == name));
	}

	private static T Editor<T>(DocumentDesignerViewModel designer, string name)
		where T : PropertyEditorViewModel
	{
		return SharedPropertiesTests.Editors(designer).OfType<T>().First(editor => editor.Name == name);
	}

	private static NumberPropertyEditorViewModel Size(DocumentDesignerViewModel designer)
	{
		return SharedPropertiesTests.Editor<NumberPropertyEditorViewModel>(designer, DesignerStrings.PropertySize);
	}
}
