using Latiprimere.Documents.Elements;
using Latiprimere.Documents.Layout;
using Xunit;

namespace Latiprimere.Documents.Tests.Layout;

/// <summary>
/// Where each element puts what it holds: rows and their widths, layers, placed areas, padding, borders, backgrounds,
/// alignment, sizes, cut text and text styles. Text is Helvetica at 10 points, 12 points a line, and H is 7.22 points
/// wide, on a page 200 points wide with no margins.
/// </summary>
public sealed class ElementLayoutTests
{
	private const double Width = 200;  // The page's width, in points
	private const double Height = 300; // Its height, in points
	private const double H = 7.22;     // The width of H

	private static readonly Color Red = Color.FromRgb(255, 0, 0);
	private static readonly Color Blue = Color.FromRgb(0, 0, 255);

	[Fact]
	public void GivenFixedAndRelativeItemsWhenARowIsLaidOutThenFixedTakeTheirWidthAndRelativeShareTheRest()
	{
		// Arrange — 50 fixed and 2 × 10 of spacing leave 130, shared 1 to 2
		PageLayout page = ElementLayoutTests.LayOut(content => content.Row(row =>
		{
			row.Item(Length.FromPoints(50)).Background(ElementLayoutTests.Red).Text("A");
			row.Item().Background(ElementLayoutTests.Red).Text("B");
			row.RelativeItem(2).Background(ElementLayoutTests.Red).Text("C");
		}, Length.FromPoints(10)));

		// Act
		List<FillCommand> fills = LaidOut.Fills(page);

		// Assert
		Assert.Equal([0, 60, 60 + (130 / 3.0) + 10], fills.Select(fill => fill.X), new ToleranceComparer());
		Assert.Equal([50, 130 / 3.0, 260 / 3.0], fills.Select(fill => fill.Width), new ToleranceComparer());
	}

	[Fact]
	public void GivenAnAutomaticItemWhenARowIsLaidOutThenItIsAsWideAsItsContent()
	{
		// Arrange
		PageLayout page = ElementLayoutTests.LayOut(content => content.Row(row =>
		{
			row.AutoItem().Text("HH");
			row.Item().Text("X");
		}));

		// Act
		List<LaidOut.Line> lines = LaidOut.Lines(page);

		// Assert
		Assert.Equal(2 * ElementLayoutTests.H, lines[1].Left, 4);
	}

	[Fact]
	public void GivenItemsOfDifferentHeightsWhenARowIsLaidOutThenEachItemsSpaceIsAsTallAsTheRow()
	{
		// Arrange
		PageLayout page = ElementLayoutTests.LayOut(content => content.Row(row =>
		{
			row.Item().Background(ElementLayoutTests.Red).Text("One line");
			row.Item().Background(ElementLayoutTests.Blue).Text(LaidOut.NumberedLines(3));
		}));

		// Act
		List<FillCommand> fills = LaidOut.Fills(page);

		// Assert
		Assert.Equal([36.0, 36.0], fills.Select(fill => fill.Height));
	}

	[Fact]
	public void GivenAnItemAlignedToTheMiddleWhenARowIsLaidOutThenItSitsHalfwayDown()
	{
		// Arrange
		PageLayout page = ElementLayoutTests.LayOut(content => content.Row(row =>
		{
			row.Item().Text(LaidOut.NumberedLines(3));
			row.Item().AlignMiddle().Text("Middle");
			row.Item().AlignBottom().Text("Bottom");
		}));

		// Act
		List<LaidOut.Line> lines = LaidOut.Lines(page);

		// Assert
		Assert.Equal(12, lines.Single(line => line.Text == "Middle").Top, 9);
		Assert.Equal(24, lines.Single(line => line.Text == "Bottom").Top, 9);
	}

	[Fact]
	public void GivenABorderBackgroundAndPaddingWhenLaidOutThenEachIsInsideTheOneBefore()
	{
		// Arrange
		PageLayout page = ElementLayoutTests.LayOut(content =>
		{
			content.Border(Length.FromPoints(2), ElementLayoutTests.Blue).Background(ElementLayoutTests.Red).Padding(Length.FromPoints(5)).Text("H");
			content.Text("After");
		});

		// Act
		List<FillCommand> fills = LaidOut.Fills(page);
		List<LaidOut.Line> lines = LaidOut.Lines(page);

		// Assert — the background first, under the text, then the border's four sides over it
		Assert.Equal(new FillCommand(2, 2, 196, 22, ElementLayoutTests.Red), fills[0]);
		Assert.Equal(
			[new FillCommand(0, 0, 200, 2, ElementLayoutTests.Blue), new FillCommand(0, 24, 200, 2, ElementLayoutTests.Blue), new FillCommand(0, 2, 2, 22, ElementLayoutTests.Blue), new FillCommand(198, 2, 2, 22, ElementLayoutTests.Blue)],
			fills.Skip(1));
		Assert.Equal((7.0, 7.0), (lines[0].Left, lines[0].Top));
		Assert.Equal(26, lines[1].Top, 9);
	}

	[Theory]
	[InlineData(HorizontalAlignment.Left, 0)]
	[InlineData(HorizontalAlignment.Center, (ElementLayoutTests.Width - (2 * ElementLayoutTests.H)) / 2)]
	[InlineData(HorizontalAlignment.Right, ElementLayoutTests.Width - (2 * ElementLayoutTests.H))]
	public void GivenAnAlignmentWhenLaidOutThenTheElementTakesOnlyItsWidthThere(HorizontalAlignment alignment, double expectedLeft)
	{
		// Arrange
		PageLayout page = ElementLayoutTests.LayOut(content => content.Element(new AlignElement
		{
			Horizontal = alignment,
			Content = new BackgroundElement { Color = ElementLayoutTests.Red, Content = new TextElement { Runs = [new PlainTextRun { Text = "HH" }] } },
		}));

		// Act
		FillCommand fill = Assert.Single(LaidOut.Fills(page));

		// Assert
		Assert.Equal(expectedLeft, fill.X, 4);
		Assert.Equal(2 * ElementLayoutTests.H, fill.Width, 4);
	}

	[Fact]
	public void GivenAFixedHeightWhenTextIsTallerThenItIsCutAtItsLastWholeLineAndWhatFollowsSitsBelowTheBox()
	{
		// Arrange
		PageLayout page = ElementLayoutTests.LayOut(content =>
		{
			content.Height(Length.FromPoints(30)).Text(LaidOut.NumberedLines(5));
			content.Height(Length.FromPoints(30)).Text(text => text.Span(LaidOut.NumberedLines(5, "E")).Ellipsis());
			content.Text("After");
		});

		// Act
		string[] texts = LaidOut.Texts(page);

		// Assert
		Assert.Equal(["L1", "L2", "E1", "E2\u2026", "After"], texts);
		Assert.Equal(60, LaidOut.Lines(page)[^1].Top, 9);
	}

	[Fact]
	public void GivenMostLinesWhenTextHasMoreThenItIsCutWithAnEllipsisThatFits()
	{
		// Arrange
		PageLayout page = ElementLayoutTests.LayOut(content => content.Width(Length.FromPoints(60)).Text(text => text.Span("One two three four five six seven eight nine ten").MaxLines(2)));

		// Act
		List<LaidOut.Line> lines = LaidOut.Lines(page);

		// Assert
		Assert.Equal(2, lines.Count);
		Assert.EndsWith("\u2026", lines[1].Text, StringComparison.Ordinal);
		Assert.True(lines[1].Width <= 60 + 1e-6, $"The last line is {lines[1].Width} points wide");
	}

	[Fact]
	public void GivenPlacedElementsWhenLaidOutThenEachIsAtItsPositionAndWhatFollowsIsBelowTheArea()
	{
		// Arrange
		PageLayout page = ElementLayoutTests.LayOut(content =>
		{
			content.Absolute(area =>
			{
				area.At(Length.FromPoints(10), Length.FromPoints(20)).Text("A");
				area.At(Length.FromPoints(50), Length.FromPoints(5), Length.FromPoints(30), Length.FromPoints(12)).Text(LaidOut.NumberedLines(3, "B"));
			}, height: Length.FromPoints(40));
			content.Text("After");
		});

		// Act
		List<LaidOut.Line> lines = LaidOut.Lines(page);

		// Assert — the box 12 points tall holds one line of three
		Assert.Equal(("A", 10.0, 20.0), (lines[0].Text, lines[0].Left, lines[0].Top));
		Assert.Equal(("B1", 50.0, 5.0), (lines[1].Text, lines[1].Left, lines[1].Top));
		Assert.Equal(("After", 40.0), (lines[2].Text, lines[2].Top));
		Assert.Equal(3, lines.Count);
	}

	[Fact]
	public void GivenLayersWhenLaidOutThenTheyShareTheSpaceAsTallAsTheTallest()
	{
		// Arrange
		PageLayout page = ElementLayoutTests.LayOut(content => content.Layers(layers =>
		{
			layers.Layer().Background(ElementLayoutTests.Red).Text("Behind");
			layers.Layer().Text(LaidOut.NumberedLines(2));
		}));

		// Act
		FillCommand fill = Assert.Single(LaidOut.Fills(page));

		// Assert — drawn first, so under the second layer
		Assert.Equal(new FillCommand(0, 0, 200, 24, ElementLayoutTests.Red), fill);
		Assert.Equal([0, 0, 12], LaidOut.Lines(page).Select(line => line.Top));
	}

	[Fact]
	public void GivenAWidthWiderThanTheSpaceWhenLaidOutThenThrowsDocumentLayoutException()
	{
		// Arrange
		Document document = Document.Create(LaidOut.Page(ElementLayoutTests.Width, ElementLayoutTests.Height), builder => builder.Content(content => content.Width(Length.FromPoints(250)).Text("Wide")));

		// Act
		Action layOut = () => document.CountPages();

		// Assert
		DocumentLayoutException exception = Assert.Throws<DocumentLayoutException>(layOut);
		Assert.Contains("250 pt", exception.Message, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenADefaultTextStyleWhenLaidOutThenTextWithoutAStyleTakesIt()
	{
		// Arrange — 20 points, 24 a line, for the first; the document's 10 for the second
		PageLayout page = ElementLayoutTests.LayOut(content =>
		{
			content.DefaultTextStyle(TextStyle.Default.WithSize(20)).Text("Large");
			content.Text("Small");
		});

		// Act
		List<LaidOut.Line> lines = LaidOut.Lines(page);

		// Assert
		Assert.Equal(24, lines[1].Top, 9);
	}

	[Fact]
	public void GivenTheDocumentsDefaultTextStyleWhenLaidOutThenTextWithoutAStyleTakesIt()
	{
		// Arrange
		Document document = Document.Create(LaidOut.Page(ElementLayoutTests.Width, ElementLayoutTests.Height), builder =>
		{
			builder.DefaultTextStyle(TextStyle.Default.WithSize(20));
			builder.Content(content =>
			{
				content.Text("Large");
				content.Text("Small", TextStyle.Default);
				content.Text("After");
			});
		});

		// Act
		List<LaidOut.Line> lines = LaidOut.Lines(document.Pages[0]);

		// Assert
		Assert.Equal([0, 24, 36], lines.Select(line => line.Top));
	}

	[Fact]
	public void GivenAPlaceUsedTwiceWhenBuiltThenThrowsInvalidOperation()
	{
		// Arrange
		Action create = () => Document.Create(LaidOut.Page(ElementLayoutTests.Width, ElementLayoutTests.Height), builder => builder.Content(content => content.Row(row =>
		{
			ElementSlot item = row.Item();
			item.Text("One");
			item.Text("Two");
		})));

		// Act and Assert
		Assert.Throws<InvalidOperationException>(create);
	}

	[Fact]
	public void GivenElementsMadeDirectlyWhenLaidOutThenTheyLayOutAsTheBuildersDo()
	{
		// Arrange
		PageSettings settings = LaidOut.Page(ElementLayoutTests.Width, ElementLayoutTests.Height);
		Document direct = new Document(settings, new ColumnElement
		{
			Children = [new PaddingElement { Padding = Edges.All(Length.FromPoints(4)), Content = new TextElement { Runs = [new PlainTextRun { Text = "Hello" }] } }],
		});
		Document built = Document.Create(settings, builder => builder.Content(content => content.Padding(Length.FromPoints(4)).Text("Hello")));

		// Act and Assert
		Assert.Equal(LaidOut.Lines(built.Pages[0]), LaidOut.Lines(direct.Pages[0]));
	}

	[Theory]
	[MemberData(nameof(ElementLayoutTests.InvalidElements))]
	public void GivenAnElementOutOfRangeWhenTheDocumentIsMadeThenThrowsArgumentException(DocumentElement element, string expected)
	{
		// Arrange
		PageSettings settings = LaidOut.Page(ElementLayoutTests.Width, ElementLayoutTests.Height);

		// Act
		Action create = () => Document.Create(settings, builder => builder.Content(content => content.Element(element)));

		// Assert
		ArgumentException exception = Assert.Throws<ArgumentException>(create);
		Assert.Contains(expected, exception.Message, StringComparison.Ordinal);
	}

	/// <summary>
	/// Gets elements out of range, with words their messages hold.
	/// </summary>
	/// <returns>The elements and words.</returns>
	public static TheoryData<DocumentElement, string> InvalidElements()
	{
		TextElement text = new TextElement { Runs = [new PlainTextRun { Text = "x" }] };

		return new TheoryData<DocumentElement, string>
		{
			{ new ColumnElement { Spacing = Length.FromPoints(-1) }, "spacing of a column" },
			{ new ColumnElement { Children = [null!] }, "column" },
			{ new TextElement { Runs = [new PlainTextRun { Text = "Caf\u00E9 \u0100" }] }, "U+0100" },
			{ new TextElement { Runs = [new PageNumberRun { Format = "Page {2}" }] }, "Page {2}" },
			{ new TextElement { Runs = [new PlainTextRun { Text = "x" }], MaxLines = 0 }, "most lines" },
			{ new SizeElement { MinHeight = Length.FromPoints(20), MaxHeight = Length.FromPoints(10), Content = text }, "minimum height" },
			{ new PaddingElement { Padding = Edges.All(Length.FromPoints(-2)), Content = text }, "padding" },
			{ new RowElement { Items = [new RowItem { Width = ItemWidth.Relative(0), Content = text }] }, "share" },
		};
	}

	/// <summary>
	/// Lays a one-page document out.
	/// </summary>
	/// <param name="build">Adds the content.</param>
	/// <returns>The page.</returns>
	private static PageLayout LayOut(Action<ColumnBuilder> build)
	{
		Document document = Document.Create(LaidOut.Page(ElementLayoutTests.Width, ElementLayoutTests.Height), builder => builder.Content(build));

		return Assert.Single(document.Pages);
	}

	/// <summary>
	/// Compares numbers to within a millionth.
	/// </summary>
	private sealed class ToleranceComparer : IEqualityComparer<double>
	{
		/// <inheritdoc/>
		public bool Equals(double x, double y)
		{
			return Math.Abs(x - y) < 1e-6;
		}

		/// <inheritdoc/>
		public int GetHashCode(double obj)
		{
			return 0;
		}
	}
}
