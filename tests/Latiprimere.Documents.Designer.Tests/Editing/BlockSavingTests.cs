using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Tests.Builders;
using Latiprimere.Documents.Elements;
using Latiprimere.Documents.Templates;
using Xunit;

namespace Latiprimere.Documents.Designer.Tests.Editing;

/// <summary>
/// Saving elements as blocks, and making elements of them (ADR 0081 as amended on 2026-12-26, step 7).
/// </summary>
public sealed class BlockSavingTests
{
	private static readonly ElementPath Content = ElementPath.Root(DesignPart.Content);

	private static readonly FontFamily Regular = FontFamily.Create("Our font", FontFace.FromFile(TestFontFiles.Regular));

	private static readonly FontFamily Bold = FontFamily.Create("Our font", FontFace.FromFile(TestFontFiles.Bold));

	[Fact]
	public void GivenOneElementWhenSavedThenItIsTheBlockWithItsDecorationsAndOnlyThat()
	{
		// Arrange
		BorderElement bordered = new BorderElement { Thickness = Edges.All(Length.FromPoints(1)), Content = BlockSavingTests.Text("Boxed") };
		DesignDocument document = BlockSavingTests.Document(PanelElement.Stacked([BlockSavingTests.Text("Other"), bordered])) with
		{
			Header = BlockSavingTests.Text("Header"),
			Footer = BlockSavingTests.Text("Footer"),
			Title = "Invoice",
			Author = "Someone"
		};

		// Act
		SavedBlock block = BlockSaving.Save(document, [BlockSavingTests.Content.Child(1).Child(0)], "Box");

		// Assert
		Assert.Equal("Box", block.Name);
		Assert.Equal("Box", block.Template.Title);
		Assert.Null(block.Template.Author);
		Assert.Null(block.Template.Header);
		Assert.Null(block.Template.Footer);
		Assert.False(block.IsReadOnly);
		Assert.Equal("Boxed", BlockSavingTests.Read(Assert.IsType<BorderElement>(BlockSavingTests.Again(block).Template.Content).Content));
	}

	[Fact]
	public void GivenAPlacedItemWhenSavedThenItKeepsItsSize()
	{
		// Arrange
		DesignDocument document = BlockSavingTests.Document(BlockSavingTests.Placed((10, 20, "Item")));

		// Act
		SavedBlock block = BlockSaving.Save(document, [BlockSavingTests.Content.Child(0)], "Item");

		// Assert
		SizeElement size = Assert.IsType<SizeElement>(block.Template.Content);
		Assert.Equal(25, size.Width!.Value.Millimeters, 0.01);
		Assert.Null(size.Height);
	}

	[Fact]
	public void GivenPlacedItemsWhenSavedTogetherThenTheyKeepTheirDistancesFromTheTopLeft()
	{
		// Arrange
		DesignDocument document = BlockSavingTests.Document(BlockSavingTests.Placed((10, 20, "One"), (90, 90, "Left out"), (40, 15, "Two")));

		// Act
		SavedBlock block = BlockSaving.Save(document, [BlockSavingTests.Content.Child(0), BlockSavingTests.Content.Child(2)], "Two items");
		PanelElement panel = Assert.IsType<PanelElement>(block.Template.Content);

		// Assert
		Assert.Equal(PanelMode.Absolute, panel.Mode);
		Assert.Equal(["One", "Two"], panel.Items.Select(item => BlockSavingTests.Read(item.Content)));
		Assert.Equal([0.0, 30], panel.Items.Select(item => Math.Round(item.X!.Value.Millimeters, 2)));
		Assert.Equal([5.0, 0], panel.Items.Select(item => Math.Round(item.Y!.Value.Millimeters, 2)));

		// In another such panel, it's as wide as they reach
		Assert.Equal(55, Panels.WidthPlaced(panel).Millimeters, 0.01);
	}

	[Fact]
	public void GivenItemsOfARepeatedRowWhenSavedTogetherThenTheyKeepTheirWidthsAndSpacingButNotTheRepeat()
	{
		// Arrange
		PanelElement row = new PanelElement
		{
			Mode = PanelMode.StackHorizontally,
			Spacing = Length.FromMillimeters(4),
			Repeat = "Lines",
			Items =
			[
				new PanelItem { Width = ItemWidth.Fixed(Length.FromMillimeters(20)), Content = BlockSavingTests.Text("Label") },
				new PanelItem { Width = ItemWidth.Relative(2), Content = BlockSavingTests.Text("Value") },
				new PanelItem { Width = ItemWidth.Relative(1), Content = BlockSavingTests.Text("Left out") }
			]
		};

		// Act
		SavedBlock block = BlockSaving.Save(BlockSavingTests.Document(row), [BlockSavingTests.Content.Child(0), BlockSavingTests.Content.Child(1)], "Line");
		PanelElement saved = Assert.IsType<PanelElement>(block.Template.Content);

		// Assert
		Assert.Equal(PanelMode.StackHorizontally, saved.Mode);
		Assert.Equal(4, saved.Spacing.Millimeters, 0.01);
		Assert.Null(saved.Repeat);
		Assert.Equal(row.Items.Take(2).Select(item => item.Width), saved.Items.Select(item => item.Width));
	}

	[Fact]
	public void GivenElementsOfDifferentPanelsWhenSavedTogetherThenTheyAreStacked()
	{
		// Arrange
		DesignDocument document = BlockSavingTests.Document(PanelElement.Stacked([BlockSavingTests.Text("One"), PanelElement.Stacked([BlockSavingTests.Text("Two")])]));

		// Act
		SavedBlock block = BlockSaving.Save(document, [BlockSavingTests.Content.Child(0), BlockSavingTests.Content.Child(1).Child(0)], "Both");
		PanelElement panel = Assert.IsType<PanelElement>(block.Template.Content);

		// Assert
		Assert.Equal(PanelMode.StackVertically, panel.Mode);
		Assert.Equal(["One", "Two"], panel.Items.Select(item => BlockSavingTests.Read(item.Content)));
	}

	[Fact]
	public void GivenABlockWithTheDocumentsFontNameWhenPlacedThenItHasTheDocumentsFontAndCanBeSaved()
	{
		// Arrange
		SavedBlock block = BlockSaving.Save(BlockSavingTests.Document(BlockSavingTests.Text("Block", TextStyle.Default.WithFamily(BlockSavingTests.Bold))), [BlockSavingTests.Content], "Block");
		DesignDocument document = BlockSavingTests.Document(PanelElement.Stacked([BlockSavingTests.Text("Own", TextStyle.Default.WithFamily(BlockSavingTests.Regular))]));

		// Act
		DesignDocument placed = EditCommands.InsertInto(document, BlockSavingTests.Content, 1, BlockSaving.Element(BlockSavingTests.Again(block), document)).Document;
		TextElement text = Assert.IsType<TextElement>(placed.Get(BlockSavingTests.Content.Child(1)));

		// Assert
		Assert.Equal(BlockSavingTests.Regular, text.Runs[0].Style!.Family);
		Assert.NotNull(BlockSavingTests.Again(new SavedBlock("All", placed.ToTemplate())));
	}

	[Fact]
	public void GivenABlockWithAFontTheDocumentLacksWhenPlacedThenItBringsIt()
	{
		// Arrange
		SavedBlock block = BlockSaving.Save(BlockSavingTests.Document(BlockSavingTests.Text("Block", TextStyle.Default.WithFamily(BlockSavingTests.Bold))), [BlockSavingTests.Content], "Block");
		DesignDocument document = BlockSavingTests.Document(PanelElement.Stacked([]));

		// Act
		TextElement text = Assert.IsType<TextElement>(BlockSaving.Element(BlockSavingTests.Again(block), document));

		// Assert
		Assert.Equal(BlockSavingTests.Bold, text.Runs[0].Style!.Family);
	}

	[Fact]
	public void GivenABlockWhenPlacedTwiceThenEachIsNewAndUnstyledTextHasNoStyleOfItsOwn()
	{
		// Arrange
		DesignDocument times = BlockSavingTests.Document(BlockSavingTests.Text("Plain")) with { DefaultTextStyle = TextStyle.Default.WithFamily(FontFamily.Times) };
		SavedBlock block = BlockSaving.Save(times, [BlockSavingTests.Content], "Plain");
		DesignDocument document = BlockSavingTests.Document(PanelElement.Stacked([]));

		// Act
		DocumentElement first = BlockSaving.Element(block, document);
		DocumentElement second = BlockSaving.Element(block, document);

		// Assert
		Assert.NotSame(first, second);
		Assert.Null(Assert.IsType<TextElement>(first).Runs[0].Style);
	}

	[Theory]
	[InlineData("Bill to:\nAda Lovelace", "Bill to")]
	[InlineData("  \nThanks for shopping with us", "Thanks for shopping with us")]
	[InlineData("Goods stay ours until they have been paid for in full", "Goods stay ours until they have been")]
	[InlineData("—", "Text")]
	public void GivenTextWhenANameIsSuggestedThenItIsItsFirstWords(string words, string expected)
	{
		// Arrange
		DesignDocument document = BlockSavingTests.Document(PanelElement.Stacked([BlockSavingTests.Text(words)]));

		// Act
		string name = BlockSaving.SuggestName(document, [BlockSavingTests.Content.Child(0)], _ => false);

		// Assert
		Assert.Equal(expected, name);
	}

	[Fact]
	public void GivenTheSuggestedNameIsTakenWhenSuggestedThenItIsNumbered()
	{
		// Arrange
		DesignDocument document = BlockSavingTests.Document(new LineElement());

		// Act
		string name = BlockSaving.SuggestName(document, [BlockSavingTests.Content], taken => taken is "Line" or "Line 2");

		// Assert
		Assert.Equal("Line 3", name);
	}

	[Fact]
	public void GivenABlockWhenRenamedThenItsTemplateIsTooAndHoldsTheSame()
	{
		// Arrange
		SavedBlock block = BlockSaving.Save(BlockSavingTests.Document(BlockSavingTests.Text("Words")), [BlockSavingTests.Content], "Old");

		// Act
		SavedBlock renamed = BlockSaving.Rename(block, "New");

		// Assert
		Assert.Equal("New", renamed.Name);
		Assert.Equal("New", renamed.Template.Title);
		Assert.Equal("Words", BlockSavingTests.Read(renamed.Template.Content));
	}

	private static DesignDocument Document(DocumentElement content)
	{
		return new DesignDocument { Page = PageSettings.For(MediaSize.A4), Content = content };
	}

	private static TextElement Text(string text, TextStyle? style = null)
	{
		return new TextElement { Runs = [new PlainTextRun { Text = text, Style = style }] };
	}

	private static string Read(DocumentElement element)
	{
		return TextRuns.Format(Assert.IsType<TextElement>(element).Runs);
	}

	private static PanelElement Placed(params (double X, double Y, string Text)[] items)
	{
		return new PanelElement
		{
			Mode = PanelMode.Absolute,
			Items = items.Select(item => new PanelItem
			{
				X = Length.FromMillimeters(item.X),
				Y = Length.FromMillimeters(item.Y),
				Width = ItemWidth.Fixed(Length.FromMillimeters(25)),
				Content = BlockSavingTests.Text(item.Text)
			}).ToList()
		};
	}

	/// <summary>
	/// Saves a block to a file and reads it again, as an application that keeps it does.
	/// </summary>
	private static SavedBlock Again(SavedBlock block)
	{
		using MemoryStream file = new MemoryStream();
		block.Template.Save(file);
		file.Position = 0;

		return new SavedBlock(block.Name, DocumentTemplate.Load(file));
	}
}
