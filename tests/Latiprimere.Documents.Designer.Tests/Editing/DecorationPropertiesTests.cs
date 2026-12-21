using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Resources;
using Latiprimere.Documents.Designer.Tests.Builders;
using Latiprimere.Documents.Designer.ViewModels;
using Latiprimere.Documents.Elements;
using Xunit;

namespace Latiprimere.Documents.Designer.Tests.Editing;

/// <summary>
/// An element's decorations as its properties, under Layout, Appearance and Behaviour (ADR 0081, D7 as amended on
/// 2026-12-20, decorations as properties, step 3): each added in its place when given a value and taken away when
/// cleared; the margin and the border's colour shown once there's a border; Repeat, When and Unless on the outermost.
/// </summary>
public sealed class DecorationPropertiesTests
{
	/// <summary>The content's column.</summary>
	private static readonly ElementPath Content = ElementPath.Root(DesignPart.Content);

	/// <summary>The sample's first text.</summary>
	private static readonly ElementPath First = DecorationPropertiesTests.Content.Child(0);

	[Fact]
	public void GivenAnElementWithNoDecorationsWhenItsPropertiesAreShownThenEachHeadingHasItsOwn()
	{
		// Arrange
		DesignDocument document = SampleDocuments.Containers();

		// Act
		IReadOnlyList<DesignProperty> text = ElementProperties.For(document, DecorationPropertiesTests.First);
		IReadOnlyList<DesignProperty> row = ElementProperties.For(document, DecorationPropertiesTests.Content.Child(1));

		// Assert: no margin or border colour until there's a border; text has its own style, a row can be given one
		Assert.Equal(
			[DesignerStrings.PropertyWidth, DesignerStrings.PropertyHeight, DesignerStrings.PropertyMinHeight, DesignerStrings.PropertyAlignment, DesignerStrings.PropertyVerticalAlignment, DesignerStrings.PropertyPadding],
			DecorationPropertiesTests.Names(text, DesignerStrings.GroupLayout));
		Assert.Equal([DesignerStrings.PropertyBorder, DesignerStrings.PropertyBackground], DecorationPropertiesTests.Names(text, DesignerStrings.GroupAppearance));
		Assert.Equal([DesignerStrings.PropertyBorder, DesignerStrings.PropertyBackground, DesignerStrings.PropertyOwnTextStyle], DecorationPropertiesTests.Names(row, DesignerStrings.GroupAppearance));
		Assert.Equal([DesignerStrings.PropertyKeepTogether, DesignerStrings.PropertyShowOnce], DecorationPropertiesTests.Names(text, DesignerStrings.GroupBehaviour));
		Assert.All(text.Where(property => property.Group != DesignerStrings.GroupElement && property.Group != DesignerStrings.GroupTextStyle && property.Group != DesignerStrings.GroupData), property => Assert.True(property.Restructures, property.Name));
	}

	[Fact]
	public void GivenAnElementWhenItsGivenPaddingABorderAndAMarginThenTheyGoInTheirPlaces()
	{
		// Arrange
		DesignDocument document = SampleDocuments.Containers();
		TextElement text = (TextElement)document.Get(DecorationPropertiesTests.First);

		// Act: padding, then a border, then the margin the border brings
		DesignDocument padded = DecorationPropertiesTests.Text(document, DesignerStrings.PropertyPadding).Write(document, "2");
		DesignDocument bordered = DecorationPropertiesTests.Text(padded, DesignerStrings.PropertyBorder).Write(padded, "1");
		IReadOnlyList<DesignProperty> framed = ElementProperties.For(bordered, bordered.Find(text)!);
		DesignDocument margined = DecorationPropertiesTests.Text(bordered, DesignerStrings.PropertyMargin).Write(bordered, "3");

		// Assert: margin, border, padding, text
		Assert.Contains(DesignerStrings.PropertyMargin, DecorationPropertiesTests.Names(framed, DesignerStrings.GroupLayout));
		Assert.Contains(DesignerStrings.PropertyBorderColor, DecorationPropertiesTests.Names(framed, DesignerStrings.GroupAppearance));
		PaddingElement margin = Assert.IsType<PaddingElement>(margined.Get(DecorationPropertiesTests.First));
		BorderElement border = Assert.IsType<BorderElement>(margin.Content);
		PaddingElement padding = Assert.IsType<PaddingElement>(border.Content);
		Assert.Same(text, padding.Content);
		Assert.Equal(3, margin.Padding.Left.Millimeters, 6);
		Assert.Equal(2, padding.Padding.Left.Millimeters, 6);
		Assert.Equal("3", DecorationPropertiesTests.Text(margined, DesignerStrings.PropertyMargin).Read(margined));
		Assert.Equal("2", DecorationPropertiesTests.Text(margined, DesignerStrings.PropertyPadding).Read(margined));
	}

	[Fact]
	public void GivenDecorationsWhenTheirPropertiesAreClearedThenTheyreTakenAway()
	{
		// Arrange: text in a size, a border and a background, kept together
		TextElement text = SampleDocuments.Text("A");
		DesignDocument document = SampleDocuments.Containers().With(DecorationPropertiesTests.First, new KeepTogetherElement
		{
			Content = new SizeElement
			{
				Width = Length.FromMillimeters(40),
				Content = Decorate.Border(new BackgroundElement { Color = Color.White, Content = text }),
			},
		});

		// Act
		DesignDocument changed = DecorationPropertiesTests.Text(document, DesignerStrings.PropertyWidth).Write(document, string.Empty);
		changed = DecorationPropertiesTests.Text(changed, DesignerStrings.PropertyBorder).Write(changed, string.Empty);
		changed = DecorationPropertiesTests.Text(changed, DesignerStrings.PropertyBackground).Write(changed, string.Empty);
		changed = DecorationPropertiesTests.Flag(changed, DesignerStrings.PropertyKeepTogether).Write(changed, false);

		// Assert
		Assert.Same(text, changed.Get(DecorationPropertiesTests.First));
	}

	[Fact]
	public void GivenAnElementWhenItsKeptTogetherShownOnceAndGivenABackgroundThenTheyGoInOrder()
	{
		// Arrange
		DesignDocument document = SampleDocuments.Containers();

		// Act
		DesignDocument changed = DecorationPropertiesTests.Text(document, DesignerStrings.PropertyBackground).Write(document, "#EEEEEE");
		changed = DecorationPropertiesTests.Flag(changed, DesignerStrings.PropertyKeepTogether).Write(changed, true);
		changed = DecorationPropertiesTests.Flag(changed, DesignerStrings.PropertyShowOnce).Write(changed, true);

		// Assert: shown once, kept together, background
		ShowOnceElement once = Assert.IsType<ShowOnceElement>(changed.Get(DecorationPropertiesTests.First));
		KeepTogetherElement together = Assert.IsType<KeepTogetherElement>(once.Content);
		Assert.IsType<BackgroundElement>(together.Content);
		Assert.True(DecorationPropertiesTests.Flag(changed, DesignerStrings.PropertyShowOnce).Read(changed));
	}

	[Fact]
	public void GivenARowWhenItsGivenATextStyleThenItsStylesPropertiesAreShownAndChangeIt()
	{
		// Arrange
		DesignDocument document = SampleDocuments.Containers();
		ElementPath row = DecorationPropertiesTests.Content.Child(1);
		DocumentElement original = document.Get(row);

		// Act
		DesignDocument styled = DecorationPropertiesTests.Flag(document, DesignerStrings.PropertyOwnTextStyle, row).Write(document, true);
		ElementPath now = styled.Find(original)!;
		IReadOnlyList<DesignProperty> properties = ElementProperties.For(styled, now);

		// Assert: the style's own properties, under Text style, for the style around the row
		Assert.IsType<DefaultTextStyleElement>(styled.Get(now.Parent()));
		Assert.Contains(properties, property => property.Group == DesignerStrings.GroupTextStyle);
		Assert.DoesNotContain(ElementProperties.For(document, row), property => property.Group == DesignerStrings.GroupTextStyle);
	}

	[Fact]
	public void GivenAnElementInDecorationsWhenItsConditionsAreTypedThenTheyGoOnTheOutermost()
	{
		// Arrange
		TextElement text = SampleDocuments.Text("A");
		DesignDocument document = DecorationPropertiesTests.Around(Decorate.Border(Decorate.Padding(text)));

		// Act
		DesignDocument changed = DecorationPropertiesTests.Text(document, DesignerStrings.PropertyWhen).Write(document, "HasName");

		// Assert
		Assert.Equal("HasName", changed.Get(DecorationPropertiesTests.First).When);
		Assert.Null(changed.Get(changed.Find(text)!).When);
	}

	[Fact]
	public void GivenConditionsAlreadyFurtherInWhenShownThenTheyreEditedThereAndANoteSaysWhenTheyreInTwoPlaces()
	{
		// Arrange: a condition on the text inside its border, and then on the border as well
		TextElement text = SampleDocuments.Text("A") with { When = "HasName" };
		DesignDocument inner = DecorationPropertiesTests.Around(Decorate.Border(text));
		DesignDocument both = DecorationPropertiesTests.Around(Decorate.Border(text) with { Unless = "IsEmpty" });

		// Act
		TextDesignProperty when = DecorationPropertiesTests.Text(inner, DesignerStrings.PropertyWhen);
		DesignDocument changed = when.Write(inner, "HasTotal");

		// Assert
		Assert.Equal("HasName", when.Read(inner));
		Assert.Equal("HasTotal", changed.Get(DecorationPropertiesTests.First.Child(0)).When);
		Assert.Null(changed.Get(DecorationPropertiesTests.First).When);
		Assert.DoesNotContain(ElementProperties.For(inner, DecorationPropertiesTests.First.Child(0)), property => property.Name == DesignerStrings.PropertyNote);
		TextDesignProperty note = DecorationPropertiesTests.Text(both, DesignerStrings.PropertyNote, DesignerStrings.GroupData);
		Assert.Equal(DesignerStrings.NoteConditionsInPlaces, note.Read(both));
		Assert.Equal("IsEmpty", DecorationPropertiesTests.Text(both, DesignerStrings.PropertyUnless).Read(both));
	}

	[Fact]
	public void GivenARunOutOfOrderWhenShownThenANoteSaysSo()
	{
		// Arrange: two borders
		DesignDocument document = DecorationPropertiesTests.Around(Decorate.Border(Decorate.Border(SampleDocuments.Text("A"))));

		// Act
		TextDesignProperty note = DecorationPropertiesTests.Text(document, DesignerStrings.PropertyNote, DesignerStrings.GroupBehaviour);

		// Assert
		Assert.Equal(DesignerStrings.NoteDecorationsOutOfOrder, note.Read(document));
		Assert.True(note.IsReadOnly);
	}

	[Fact]
	public void GivenTheChosenElementWhenItsGivenPaddingInThePanelThenItStaysChosenAndFocusGoesBackToIt()
	{
		// Arrange
		DocumentDesignerViewModel designer = new DocumentDesignerViewModel(SampleDocuments.Containers(), TimeSpan.FromHours(1));
		designer.Choose(DecorationPropertiesTests.First);
		TextElement text = (TextElement)designer.Document.Get(DecorationPropertiesTests.First);
		DesignProperty? focused = null;
		designer.PropertyRestructured += (sender, property) => focused = property;
		TextPropertyEditorViewModel padding = designer.PropertyGroups.SelectMany(group => group.Editors).OfType<TextPropertyEditorViewModel>()
			.Single(editor => editor.Name == DesignerStrings.PropertyPadding);

		// Act
		padding.Text = "2";
		padding.CommitCommand.Execute(null);

		// Assert
		Assert.Null(padding.Error);
		Assert.Equal(OutlineTarget.Element(designer.Document.Find(text)!), designer.SelectedNode?.Target);
		Assert.Equal((DesignerStrings.GroupLayout, DesignerStrings.PropertyPadding), (focused?.Group, focused?.Name));
		Assert.Equal("2", designer.PropertyGroups.SelectMany(group => group.Editors).OfType<TextPropertyEditorViewModel>().Single(editor => editor.Name == DesignerStrings.PropertyPadding).Text);
	}

	/// <summary>
	/// Makes the sample with an element in place of its first text.
	/// </summary>
	/// <param name="element">The element, with any decorations around it.</param>
	/// <returns>The document.</returns>
	private static DesignDocument Around(DocumentElement element)
	{
		return SampleDocuments.Containers().With(DecorationPropertiesTests.First, element);
	}

	/// <summary>
	/// Gets the names of the properties under a heading, in order.
	/// </summary>
	/// <param name="properties">The properties.</param>
	/// <param name="group">The heading.</param>
	/// <returns>The names.</returns>
	private static string[] Names(IReadOnlyList<DesignProperty> properties, string group)
	{
		return properties.Where(property => property.Group == group).Select(property => property.Name).ToArray();
	}

	/// <summary>
	/// Finds a typed property of the element at, or in the decorations at, the sample's first place.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="name">The property's name.</param>
	/// <param name="group">Its heading, or <see langword="null"/> for Layout, Appearance or Data.</param>
	/// <returns>The property.</returns>
	private static TextDesignProperty Text(DesignDocument document, string name, string? group = null)
	{
		string[] groups = group is null ? [DesignerStrings.GroupLayout, DesignerStrings.GroupAppearance, DesignerStrings.GroupData] : [group];

		return ElementProperties.For(document, DecorationPropertiesTests.First).OfType<TextDesignProperty>()
			.Single(property => property.Name == name && groups.Contains(property.Group));
	}

	/// <summary>
	/// Finds an on-or-off property of an element.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="name">The property's name.</param>
	/// <param name="path">The element, or <see langword="null"/> for the sample's first.</param>
	/// <returns>The property.</returns>
	private static BooleanDesignProperty Flag(DesignDocument document, string name, ElementPath? path = null)
	{
		return ElementProperties.For(document, path ?? DecorationPropertiesTests.First).OfType<BooleanDesignProperty>().Single(property => property.Name == name);
	}
}
