using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Tests.Builders;
using Latiprimere.Documents.Elements;
using Xunit;

namespace Latiprimere.Documents.Designer.Tests.Editing;

/// <summary>
/// An element's decorations read and written as its properties (ADR 0081, D7 as amended on 2026-12-20, decorations as
/// properties): in the designer's order and not, two of a kind, conditions kept on the outermost, and a part's top
/// that's a decoration.
/// </summary>
public sealed class DecorationsTests
{
	/// <summary>The content's column.</summary>
	private static readonly ElementPath Content = ElementPath.Root(DesignPart.Content);

	/// <summary>Where the sample's first text is, and the decorations put around it.</summary>
	private static readonly ElementPath First = DecorationsTests.Content.Child(0);

	[Fact]
	public void GivenARunInOrderWhenReadThenEachDecorationIsInItsSlot()
	{
		// Arrange: every kind, outermost first, padding as a margin outside the border and a padding inside it
		TextElement text = SampleDocuments.Text("A");
		DocumentElement run = new ShowOnceElement
		{
			Content = new KeepTogetherElement
			{
				Content = new AlignElement
				{
					Horizontal = HorizontalAlignment.Center,
					Content = new SizeElement
					{
						Width = Length.FromMillimeters(40),
						Content = new PaddingElement
						{
							Padding = Edges.All(Length.FromMillimeters(1)),
							Content = new BorderElement
							{
								Thickness = Edges.All(Length.FromPoints(1)),
								Content = new BackgroundElement
								{
									Color = Color.White,
									Content = new PaddingElement
									{
										Padding = Edges.All(Length.FromMillimeters(2)),
										Content = new DefaultTextStyleElement { Style = TextStyle.Default, Content = text },
									},
								},
							},
						},
					},
				},
			},
		};
		DesignDocument document = SampleDocuments.Containers().With(DecorationsTests.First, run);

		// Act: from the element, and from a decoration around it
		DecorationRun read = Decorations.Read(document, document.Find(text)!);
		DecorationRun fromSize = Decorations.Read(document, DecorationsTests.First.Child(0).Child(0).Child(0));

		// Assert
		Assert.True(read.InOrder);
		Assert.Equal(DecorationsTests.First, read.Outermost);
		Assert.Equal(document.Find(text), read.Element);
		Assert.Equal(read.Element, fromSize.Element);
		Assert.Equal(Enum.GetValues<DecorationSlot>(), read.Slots.Keys.Order());
		Assert.Equal(1, ((PaddingElement)document.Get(read[DecorationSlot.Margin]!)).Padding.Left.Millimeters, 6);
		Assert.Equal(2, ((PaddingElement)document.Get(read[DecorationSlot.Padding]!)).Padding.Left.Millimeters, 6);
	}

	[Fact]
	public void GivenPaddingWhenReadThenItsAMarginOnlyWithABorderOrBackgroundInsideIt()
	{
		// Arrange
		DesignDocument alone = DecorationsTests.Around(new PaddingElement { Padding = Edges.All(Length.FromMillimeters(1)), Content = SampleDocuments.Text("A") });
		DesignDocument outside = DecorationsTests.Around(new PaddingElement
		{
			Padding = Edges.All(Length.FromMillimeters(1)),
			Content = new BackgroundElement { Color = Color.White, Content = SampleDocuments.Text("A") },
		});

		// Act and assert
		Assert.Equal([DecorationSlot.Padding], Decorations.Read(alone, DecorationsTests.First).Slots.Keys);
		Assert.Equal([DecorationSlot.Background, DecorationSlot.Margin], Decorations.Read(outside, DecorationsTests.First).Slots.Keys.Order().Reverse());
	}

	[Fact]
	public void GivenARunOutOfOrderWhenReadThenEachSlotHasTheNearestOfItsKind()
	{
		// Arrange: two borders, and a size inside a border
		BorderElement inner = new BorderElement { Thickness = Edges.All(Length.FromPoints(2)), Content = SampleDocuments.Text("A") };
		DesignDocument document = DecorationsTests.Around(new BorderElement
		{
			Thickness = Edges.All(Length.FromPoints(1)),
			Content = new SizeElement { Width = Length.FromMillimeters(30), Content = inner },
		});

		// Act
		DecorationRun read = Decorations.Read(document, DecorationsTests.First);

		// Assert
		Assert.False(read.InOrder);
		Assert.Equal(3, read.Paths.Count);
		Assert.Same(inner, document.Get(read[DecorationSlot.Border]!));
		Assert.IsType<SizeElement>(document.Get(read[DecorationSlot.Size]!));
	}

	[Fact]
	public void GivenAnElementInABorderWhenDecorationsAreAddedThenEachGoesInItsSlot()
	{
		// Arrange
		TextElement text = SampleDocuments.Text("A");
		DesignDocument document = DecorationsTests.Around(new BorderElement { Thickness = Edges.All(Length.FromPoints(1)), Content = text });

		// Act: a padding, a size and a margin, in that order
		EditResult padded = Decorations.Set(document, DecorationsTests.First, DecorationSlot.Padding, _ => new PaddingElement { Padding = Edges.All(Length.FromMillimeters(2)), Content = Decorations.Nothing });
		EditResult sized = Decorations.Set(padded.Document, padded.Selection.Path!, DecorationSlot.Size, _ => new SizeElement { Width = Length.FromMillimeters(40), Content = Decorations.Nothing });
		EditResult margined = Decorations.Set(sized.Document, sized.Selection.Path!, DecorationSlot.Margin, _ => new PaddingElement { Padding = Edges.All(Length.FromMillimeters(1)), Content = Decorations.Nothing });

		// Assert: size, margin, border, padding, text; the text chosen throughout
		DocumentElement run = margined.Document.Get(DecorationsTests.First);
		SizeElement size = Assert.IsType<SizeElement>(run);
		PaddingElement margin = Assert.IsType<PaddingElement>(size.Content);
		BorderElement border = Assert.IsType<BorderElement>(margin.Content);
		PaddingElement padding = Assert.IsType<PaddingElement>(border.Content);
		Assert.Same(text, padding.Content);
		Assert.Equal(OutlineTarget.Element(margined.Document.Find(text)!), margined.Selection);
		Assert.True(Decorations.Read(margined.Document, margined.Selection.Path!).InOrder);
	}

	[Fact]
	public void GivenADecorationWhenChangedOrLeftDoingNothingThenItsChangedInPlaceOrTakenAway()
	{
		// Arrange: a size around a border around text
		TextElement text = SampleDocuments.Text("A");
		BorderElement border = new BorderElement { Thickness = Edges.All(Length.FromPoints(1)), Content = text };
		DesignDocument document = DecorationsTests.Around(new SizeElement { Width = Length.FromMillimeters(30), Content = border });

		// Act
		EditResult wider = Decorations.Set(document, DecorationsTests.First, DecorationSlot.Size, old => ((SizeElement)old!) with { Width = Length.FromMillimeters(50) });
		EditResult gone = Decorations.Set(wider.Document, wider.Selection.Path!, DecorationSlot.Size, _ => null);
		EditResult nothing = Decorations.Set(gone.Document, gone.Selection.Path!, DecorationSlot.Background, _ => null);

		// Assert: the border kept inside the wider size, then in its place; asking for no background changes nothing
		Assert.Same(border, ((SizeElement)wider.Document.Get(DecorationsTests.First)).Content);
		Assert.Equal(50, ((SizeElement)wider.Document.Get(DecorationsTests.First)).Width!.Value.Millimeters, 6);
		Assert.Same(border, gone.Document.Get(DecorationsTests.First));
		Assert.Same(gone.Document, nothing.Document);
	}

	[Fact]
	public void GivenConditionsWhenTheRunChangesThenTheyStayOnTheOutermost()
	{
		// Arrange: text shown only when there's a name
		TextElement text = SampleDocuments.Text("A") with { When = "HasName" };
		DesignDocument document = DecorationsTests.Around(text);

		// Act: a border round it, then a background inside the border, then the border taken away
		EditResult bordered = Decorations.Set(document, DecorationsTests.First, DecorationSlot.Border, _ => new BorderElement { Thickness = Edges.All(Length.FromPoints(1)), Content = Decorations.Nothing });
		EditResult filled = Decorations.Set(bordered.Document, bordered.Selection.Path!, DecorationSlot.Background, _ => new BackgroundElement { Color = Color.White, Content = Decorations.Nothing });
		EditResult unbordered = Decorations.Set(filled.Document, filled.Selection.Path!, DecorationSlot.Border, _ => null);

		// Assert
		BorderElement border = Assert.IsType<BorderElement>(filled.Document.Get(DecorationsTests.First));
		Assert.Equal("HasName", border.When);
		Assert.Null(((BackgroundElement)border.Content).When);
		Assert.Null(((BackgroundElement)border.Content).Content.When);
		Assert.Equal("HasName", unbordered.Document.Get(DecorationsTests.First).When);
	}

	[Fact]
	public void GivenConditionsInTwoPlacesWhenTheOuterIsTakenAwayThenItsRefused()
	{
		// Arrange
		DesignDocument document = DecorationsTests.Around(new BorderElement
		{
			When = "HasName",
			Thickness = Edges.All(Length.FromPoints(1)),
			Content = SampleDocuments.Text("A") with { Unless = "IsEmpty" },
		});

		// Act and assert
		Assert.Throws<InvalidOperationException>(() => Decorations.Set(document, DecorationsTests.First, DecorationSlot.Border, _ => null));
	}

	[Fact]
	public void GivenARunOutOfOrderWhenADecorationIsAddedThenOuterOnesGoRoundItAllAndInnerOnesRoundTheElement()
	{
		// Arrange: two borders
		TextElement text = SampleDocuments.Text("A");
		DesignDocument document = DecorationsTests.Around(new BorderElement
		{
			Thickness = Edges.All(Length.FromPoints(1)),
			Content = new BorderElement { Thickness = Edges.All(Length.FromPoints(2)), Content = text },
		});

		// Act
		EditResult sized = Decorations.Set(document, DecorationsTests.First, DecorationSlot.Size, _ => new SizeElement { Width = Length.FromMillimeters(30), Content = Decorations.Nothing });
		EditResult padded = Decorations.Set(sized.Document, sized.Selection.Path!, DecorationSlot.Padding, _ => new PaddingElement { Padding = Edges.All(Length.FromMillimeters(1)), Content = Decorations.Nothing });

		// Assert
		Assert.IsType<SizeElement>(padded.Document.Get(DecorationsTests.First));
		ElementPath element = padded.Document.Find(text)!;
		Assert.IsType<PaddingElement>(padded.Document.Get(element.Parent()));
		Assert.IsType<BorderElement>(padded.Document.Get(element.Parent().Parent()));
	}

	[Fact]
	public void GivenAPartsTopThatsADecorationWhenReadAndChangedThenItsRunIsTheColumns()
	{
		// Arrange: the content's column in a background
		DesignDocument sample = SampleDocuments.Containers();
		DocumentElement column = sample.Get(DecorationsTests.Content);
		DesignDocument document = sample.With(DecorationsTests.Content, new BackgroundElement { Color = Color.White, Content = column });

		// Act
		DecorationRun read = Decorations.Read(document, DecorationsTests.Content);
		EditResult padded = Decorations.Set(document, DecorationsTests.Content, DecorationSlot.Padding, _ => new PaddingElement { Padding = Edges.All(Length.FromMillimeters(5)), Content = Decorations.Nothing });

		// Assert: the column is the element; padding goes inside the background
		Assert.Equal(DecorationsTests.Content.Child(0), read.Element);
		Assert.Equal(DecorationsTests.Content, read.Outermost);
		BackgroundElement background = Assert.IsType<BackgroundElement>(padded.Document.Get(DecorationsTests.Content));
		Assert.Same(column, Assert.IsType<PaddingElement>(background.Content).Content);
	}

	[Fact]
	public void GivenTheSizeHandlesWhenTheyMakeASizeThenItGoesOutsideTheElementsBorder()
	{
		// Arrange: text in a border, with no size
		TextElement text = SampleDocuments.Text("A");
		DesignDocument document = DecorationsTests.Around(new BorderElement { Thickness = Edges.All(Length.FromPoints(1)), Content = text });

		// Act
		EditResult sized = EditCommands.SizeAround(document, DecorationsTests.First.Child(0), Length.FromMillimeters(30), null);

		// Assert: what the handles measure, before the edit, is the border's box, which the size will be
		Assert.Equal(DecorationsTests.First, Decorations.WhereNew(document, DecorationsTests.First.Child(0), DecorationSlot.Size));
		Assert.IsType<BorderElement>(Assert.IsType<SizeElement>(sized.Document.Get(DecorationsTests.First)).Content);
		Assert.Equal(OutlineTarget.Element(sized.Document.Find(text)!), sized.Selection);
	}

	/// <summary>
	/// Makes the sample with an element in place of its first text.
	/// </summary>
	/// <param name="element">The element, with any decorations around it.</param>
	/// <returns>The document.</returns>
	private static DesignDocument Around(DocumentElement element)
	{
		return SampleDocuments.Containers().With(DecorationsTests.First, element);
	}
}
