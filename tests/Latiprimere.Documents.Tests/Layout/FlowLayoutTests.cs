using Latiprimere.Documents.Elements;
using Latiprimere.Documents.Layout;
using Xunit;

namespace Latiprimere.Documents.Tests.Layout;

/// <summary>
/// Panels whose items flow (ADR 0078, D1 as amended on 2026-12-20, one Panel, with modes): along lines that wrap at the
/// panel's width, or down columns that end at its height, across pages, and never splitting an item. Pages are 200 points
/// wide and 121 tall, and most items are cards 60 points wide, so three fit across with 10 between them.
/// </summary>
public sealed class FlowLayoutTests
{
	private const double Width = 200;  // The page's width, in points
	private const double Height = 121; // Its height: ten lines of text

	private static readonly Length Gap = Length.FromPoints(10);

	[Fact]
	public void GivenCardsWhenTheyFlowHorizontallyThenALineTakesAsManyAsFitAndTheRestGoOnTheNext()
	{
		// Arrange — three cards and the space between them are exactly as wide as the page
		Document document = FlowLayoutTests.Create(content => content.FlowHorizontally(flow => FlowLayoutTests.AddCards(flow, 5, 40), FlowLayoutTests.Gap, Length.FromPoints(5)));

		// Act
		List<FillCommand> cards = LaidOut.Fills(Assert.Single(document.Pages));

		// Assert
		Assert.Equal([(0.0, 0.0), (70, 0), (140, 0), (0, 45), (70, 45)], FlowLayoutTests.Places(cards));
		Assert.All(cards, card => Assert.Equal(60, card.Width, 3));
	}

	[Fact]
	public void GivenMoreLinesThanAPageHoldsWhenTheyFlowHorizontallyThenWholeLinesGoOnTheNextPageFromItsTop()
	{
		// Arrange — two lines fit on a page
		Document document = FlowLayoutTests.Create(content =>
		{
			content.FlowHorizontally(flow => FlowLayoutTests.AddCards(flow, 10, 40), FlowLayoutTests.Gap, Length.FromPoints(5));
			content.Text("After");
		});

		// Act
		IReadOnlyList<PageLayout> pages = document.Pages;

		// Assert
		Assert.Equal(2, pages.Count);
		Assert.Equal(6, LaidOut.Fills(pages[0]).Count);
		Assert.Equal([(0.0, 0.0), (70, 0), (140, 0), (0, 45)], FlowLayoutTests.Places(LaidOut.Fills(pages[1])));
		Assert.Equal(85, LaidOut.Lines(pages[1])[^1].Top, 6);
	}

	[Fact]
	public void GivenItemsWithNoWidthWhenTheyFlowHorizontallyThenEachIsAsWideAsItsContentAndAsTallAsItsLine()
	{
		// Arrange
		Document document = FlowLayoutTests.Create(content => content.FlowHorizontally(flow =>
		{
			flow.Item().Background(Color.Black).Text("One");
			flow.Item().Background(Color.Black).Text("Two\nlines");
			flow.Item().Background(Color.Black).AlignBottom().Text("Low");
			flow.Item().Background(Color.Black).Text("Wide enough to go on a line of its own");
		}, FlowLayoutTests.Gap));

		// Act
		PageLayout page = Assert.Single(document.Pages);
		List<FillCommand> items = LaidOut.Fills(page);
		List<LaidOut.Line> lines = LaidOut.Lines(page);

		// Assert
		Assert.Equal(lines[0].Width, items[0].Width, 3);
		Assert.Equal(items[0].Width + 10, items[1].X, 3);
		Assert.Equal([24.0, 24, 24, 12], items.Select(item => Math.Round(item.Height, 6)));
		Assert.Equal(12, lines.Single(line => line.Text == "Low").Top, 6);
		Assert.Equal((0.0, 24.0), (items[3].X, Math.Round(items[3].Y, 6)));
	}

	[Fact]
	public void GivenAnItemTallerThanAPageWhenItFlowsThenThrowsDocumentLayoutExceptionNamingTheItem()
	{
		// Arrange
		Document across = FlowLayoutTests.Create(content => content.FlowHorizontally(flow => FlowLayoutTests.AddTall(flow)));
		Document down = FlowLayoutTests.Create(content => content.FlowVertically(flow => FlowLayoutTests.AddTall(flow)));

		// Act and assert — the text of 20 lines, not the panel
		foreach (Document document in new[] { across, down })
		{
			DocumentLayoutException exception = Assert.Throws<DocumentLayoutException>(() => document.CountPages());
			Assert.Contains("240 pt", exception.Message, StringComparison.Ordinal);
			Assert.DoesNotContain("panel", exception.Message, StringComparison.OrdinalIgnoreCase);
		}
	}

	[Fact]
	public void GivenAnItemWiderThanThePanelWhenItFlowsThenThrowsDocumentLayoutException()
	{
		// Arrange
		Document across = FlowLayoutTests.Create(content => content.FlowHorizontally(flow => flow.Item(Length.FromPoints(250)).Text("Wide")));
		Document down = FlowLayoutTests.Create(content => content.FlowVertically(flow => flow.Item(Length.FromPoints(250)).Text("Wide")));

		// Act and assert
		Assert.Contains("250 pt", Assert.Throws<DocumentLayoutException>(() => across.CountPages()).Message, StringComparison.Ordinal);
		Assert.Contains("250 pt", Assert.Throws<DocumentLayoutException>(() => down.CountPages()).Message, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenAHeightWhenItemsFlowVerticallyThenAColumnEndsThereAndTheNextStartsToItsRight()
	{
		// Arrange — three cards and the space between them are exactly as tall as the panel
		Document document = FlowLayoutTests.Create(content =>
		{
			content.Height(Length.FromPoints(100)).FlowVertically(flow => FlowLayoutTests.AddCards(flow, 5, 30), Length.FromPoints(5), FlowLayoutTests.Gap);
			content.Text("After");
		});

		// Act
		PageLayout page = Assert.Single(document.Pages);

		// Assert
		Assert.Equal([(0.0, 0.0), (0, 35), (0, 70), (70, 0), (70, 35)], FlowLayoutTests.Places(LaidOut.Fills(page)));
		Assert.Equal(100, LaidOut.Lines(page)[^1].Top, 6);
	}

	[Fact]
	public void GivenNoHeightWhenItemsFlowVerticallyThenColumnsFillWhatsLeftOfThePageAndGoOnOnTheNext()
	{
		// Arrange — five lines of text leave room for one card down, and a whole page has room for three
		Document document = FlowLayoutTests.Create(content =>
		{
			content.Text(LaidOut.NumberedLines(5));
			content.FlowVertically(flow => FlowLayoutTests.AddCards(flow, 7, 40), columnSpacing: FlowLayoutTests.Gap);
		});

		// Act
		IReadOnlyList<PageLayout> pages = document.Pages;

		// Assert
		Assert.Equal(2, pages.Count);
		Assert.Equal([(0.0, 60.0), (70, 60), (140, 60)], FlowLayoutTests.Places(LaidOut.Fills(pages[0])));
		Assert.Equal([(0.0, 0.0), (0, 40), (0, 80), (70, 0)], FlowLayoutTests.Places(LaidOut.Fills(pages[1])));
	}

	[Fact]
	public void GivenItemsWithNoWidthWhenTheyFlowVerticallyThenEachIsAsWideAsTheWidestOfItsColumn()
	{
		// Arrange — two to a column
		Document document = FlowLayoutTests.Create(content => content.Height(Length.FromPoints(24)).FlowVertically(flow =>
		{
			flow.Item().Background(Color.Black).Text("A");
			flow.Item().Background(Color.Black).Text("Wider");
			flow.Item().Background(Color.Black).AlignRight().Text("B");
			flow.Item().Background(Color.Black).Text("Widest of all");
		}, default, FlowLayoutTests.Gap));

		// Act
		PageLayout page = Assert.Single(document.Pages);
		List<FillCommand> items = LaidOut.Fills(page);
		List<LaidOut.Line> lines = LaidOut.Lines(page);

		// Assert
		Assert.Equal([lines[1].Width, lines[1].Width, lines[3].Width, lines[3].Width], items.Select(item => item.Width), (one, other) => Math.Abs(one - other) < 0.001);
		Assert.Equal(lines[1].Width + 10, items[2].X, 3);
		Assert.Equal(items[2].X + items[2].Width, lines[2].Left + lines[2].Width, 3);
	}

	[Fact]
	public void GivenASpaceThatCantGoOnWhenItemsFlowThenTheyreCutAtTheLastWholeLineOrColumn()
	{
		// Arrange — a box one line of cards tall, and one three columns wide with cards for four
		Document across = FlowLayoutTests.Create(content => content.Height(Length.FromPoints(60)).FlowHorizontally(flow => FlowLayoutTests.AddCards(flow, 5, 40), FlowLayoutTests.Gap));
		Document down = FlowLayoutTests.Create(content => content.Height(Length.FromPoints(60)).FlowVertically(flow => FlowLayoutTests.AddCards(flow, 4, 40), default, FlowLayoutTests.Gap));

		// Act and assert
		Assert.Equal(3, LaidOut.Fills(Assert.Single(across.Pages)).Count);
		Assert.Equal(3, LaidOut.Fills(Assert.Single(down.Pages)).Count);
	}

	[Fact]
	public void GivenItemsEachWiderThanTheLastWhenTheyFlowVerticallyThenTheWorkGrowsWithTheItemsNotTheirSquare()
	{
		// Arrange — a thousand short items, each a little wider than the one before, most of them in one column:
		// measuring the column again for each would lay out half a million items
		DocumentElement content = Document.Create(
			PageSettings.For(MediaSize.A4),
			document => document.Content(
				content => content.FlowVertically(flow =>
							{
								for (int index = 0; index < 1_000; index++)
								{
									flow.Item().Text(new string('i', 1 + (index / 4)), TextStyle.Default.WithSize(1));
								}
							}
				)
			)
		).Content;

		LayoutContext context = new LayoutContext(TextStyle.Default, 1);

		// Act
		LayoutResult result = ElementLayout.Layout(content, new LayoutRegion(0, 0, 500, 800, 0, true, true), null, context);

		// Assert
		Assert.Equal(LayoutStatus.Complete, result.Status);
		Assert.InRange(context.Steps, 1_000, 30_000);
	}

	[Fact]
	public void GivenFlowsWithNothingInThemWhenLaidOutThenTheyTakeNoSpace()
	{
		// Arrange
		Document document = FlowLayoutTests.Create(content =>
		{
			content.FlowHorizontally(_ => { });
			content.FlowVertically(_ => { });
			content.Text("After");
		});

		// Act and assert
		Assert.Equal(0, Assert.Single(LaidOut.Lines(Assert.Single(document.Pages))).Top, 6);
	}

	/// <summary>
	/// Adds cards: a background 60 points wide and as tall as asked.
	/// </summary>
	/// <param name="flow">What to add them to.</param>
	/// <param name="count">How many.</param>
	/// <param name="height">How tall each is, in points.</param>
	private static void AddCards(FlowBuilder flow, int count, double height)
	{
		for (int index = 0; index < count; index++)
		{
			flow.Item(Length.FromPoints(60)).Background(Color.Black).Spacer(Length.FromPoints(height));
		}
	}

	/// <summary>
	/// Adds a short text, then one of 20 lines, twice as tall as a page.
	/// </summary>
	/// <param name="flow">What to add them to.</param>
	private static void AddTall(FlowBuilder flow)
	{
		flow.Item().Text("Short");
		flow.Item().Text(LaidOut.NumberedLines(20));
	}

	/// <summary>
	/// Gets where rectangles are, in the order they were drawn.
	/// </summary>
	/// <param name="fills">The rectangles.</param>
	/// <returns>Each one's left and top, in points.</returns>
	private static IEnumerable<(double X, double Y)> Places(IEnumerable<FillCommand> fills)
	{
		return fills.Select(fill => (Math.Round(fill.X, 4), Math.Round(fill.Y, 4)));
	}

	/// <summary>
	/// Makes a document of the test pages' size with content only.
	/// </summary>
	/// <param name="build">Adds the content.</param>
	/// <returns>The document.</returns>
	private static Document Create(Action<VerticalStackBuilder> build)
	{
		return Document.Create(LaidOut.Page(FlowLayoutTests.Width, FlowLayoutTests.Height), builder => builder.Content(build));
	}
}
