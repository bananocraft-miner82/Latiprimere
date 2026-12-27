using Latiprimere.Documents.Layout;
using Xunit;

namespace Latiprimere.Documents.Tests.Layout;

/// <summary>
/// Content flowing across pages: splitting paragraphs, keeping lines together at a break, page breaks, headers,
/// footers and page numbers, and the errors for what fits on no page. Text is Helvetica at 10 points, 12 points a
/// line, on pages 121 points tall, so ten lines fit on a page without a header or footer.
/// </summary>
public sealed class DocumentPaginationTests
{
	private const double Width = 200;  // The page's width, in points
	private const double Height = 121; // Its height: ten lines

	[Fact]
	public void GivenTextLongerThanAPageWhenLaidOutThenItFlowsOnToTheNextPages()
	{
		// Arrange
		Document document = DocumentPaginationTests.Create(content => content.Text(LaidOut.NumberedLines(25)));

		// Act
		IReadOnlyList<PageLayout> pages = document.Pages;

		// Assert
		Assert.Equal(3, document.CountPages());
		Assert.Equal(Enumerable.Range(1, 10).Select(number => "L" + number), LaidOut.Texts(pages[0]));
		Assert.Equal(Enumerable.Range(11, 10).Select(number => "L" + number), LaidOut.Texts(pages[1]));
		Assert.Equal(Enumerable.Range(21, 5).Select(number => "L" + number), LaidOut.Texts(pages[2]));
		Assert.Equal(0, LaidOut.Lines(pages[1])[0].Top, 9);
		Assert.Equal(108, LaidOut.Lines(pages[1])[9].Top, 9);
	}

	[Fact]
	public void GivenRoomForOneLineOfAParagraphWhenLaidOutThenTheWholeParagraphMovesOn()
	{
		// Arrange — nine lines, then a paragraph of three, whose first line alone would fit
		Document document = DocumentPaginationTests.Create(content =>
		{
			content.Text(LaidOut.NumberedLines(9));
			content.Text(LaidOut.NumberedLines(3, "M"));
		});

		// Act
		IReadOnlyList<PageLayout> pages = document.Pages;

		// Assert
		Assert.Equal(9, LaidOut.Texts(pages[0]).Length);
		Assert.Equal(["M1", "M2", "M3"], LaidOut.Texts(pages[1]));
	}

	[Fact]
	public void GivenAParagraphThatWouldLeaveOneLineForTheNextPageWhenSplitThenItCarriesTwo()
	{
		// Arrange — seven lines leave room for three of the next paragraph's four
		Document document = DocumentPaginationTests.Create(content =>
		{
			content.Text(LaidOut.NumberedLines(7));
			content.Text(LaidOut.NumberedLines(4, "M"));
		});

		// Act
		IReadOnlyList<PageLayout> pages = document.Pages;

		// Assert
		Assert.Equal(["M1", "M2"], LaidOut.Texts(pages[0]).Skip(7));
		Assert.Equal(["M3", "M4"], LaidOut.Texts(pages[1]));
	}

	[Fact]
	public void GivenTheFewestLinesAtABreakSetToOneWhenSplitThenEveryLineThatFitsIsUsed()
	{
		// Arrange
		Document document = DocumentPaginationTests.Create(content =>
		{
			content.Text(LaidOut.NumberedLines(9));
			content.Text(text => text.Span(LaidOut.NumberedLines(3, "M")).MinimumLinesAtPageBreak(1));
		});

		// Act
		IReadOnlyList<PageLayout> pages = document.Pages;

		// Assert
		Assert.Equal("M1", LaidOut.Texts(pages[0])[^1]);
		Assert.Equal(["M2", "M3"], LaidOut.Texts(pages[1]));
	}

	[Fact]
	public void GivenAPageBreakWhenLaidOutThenWhatFollowsStartsANewPage()
	{
		// Arrange
		Document document = DocumentPaginationTests.Create(content =>
		{
			content.Text("Before");
			content.PageBreak();
			content.Text("After");
		});

		// Act
		IReadOnlyList<PageLayout> pages = document.Pages;

		// Assert
		Assert.Equal(2, pages.Count);
		Assert.Equal(["Before"], LaidOut.Texts(pages[0]));
		Assert.Equal(["After"], LaidOut.Texts(pages[1]));
		Assert.Equal(0, LaidOut.Lines(pages[1])[0].Top, 9);
	}

	[Fact]
	public void GivenAKeepTogetherWhenItWouldSplitThenItMovesToTheNextPageWhole()
	{
		// Arrange — two lines of room for four
		Document kept = DocumentPaginationTests.Create(content =>
		{
			content.Text(LaidOut.NumberedLines(8));
			content.KeepTogether().Text(LaidOut.NumberedLines(4, "M"));
		});
		Document split = DocumentPaginationTests.Create(content =>
		{
			content.Text(LaidOut.NumberedLines(8));
			content.Text(LaidOut.NumberedLines(4, "M"));
		});

		// Act and Assert
		Assert.Equal(["M1", "M2", "M3", "M4"], LaidOut.Texts(kept.Pages[1]));
		Assert.Equal(["M3", "M4"], LaidOut.Texts(split.Pages[1]));
	}

	[Fact]
	public void GivenAKeepTogetherTallerThanAPageWhenLaidOutThenItSplitsFromThePagesTop()
	{
		// Arrange
		Document document = DocumentPaginationTests.Create(content =>
		{
			content.Text("Before");
			content.KeepTogether().Text(LaidOut.NumberedLines(15, "M"));
		});

		// Act
		IReadOnlyList<PageLayout> pages = document.Pages;

		// Assert
		Assert.Equal(["Before"], LaidOut.Texts(pages[0]));
		Assert.Equal(10, LaidOut.Texts(pages[1]).Length);
		Assert.Equal(5, LaidOut.Texts(pages[2]).Length);
	}

	[Fact]
	public void GivenAHeaderAndFooterWhenLaidOutThenEachPageHasThemAndTheContentFlowsBetween()
	{
		// Arrange — a line each, leaving eight lines for the content
		Document document = Document.Create(LaidOut.Page(DocumentPaginationTests.Width, DocumentPaginationTests.Height), builder =>
		{
			builder.Header(header => header.Text("Header"));
			builder.Content(content => content.Text(LaidOut.NumberedLines(10)));
			builder.Footer(footer => footer.Text("Footer"));
		});

		// Act
		IReadOnlyList<PageLayout> pages = document.Pages;

		// Assert
		Assert.Equal(2, pages.Count);
		Assert.All(pages, page =>
		{
			List<LaidOut.Line> lines = LaidOut.Lines(page);
			Assert.Equal(("Header", 0.0), (lines[0].Text, lines[0].Top));
			Assert.Equal("Footer", lines.Single(line => line.Text == "Footer").Text);
			Assert.Equal(DocumentPaginationTests.Height - 12, lines.Single(line => line.Text == "Footer").Top, 6);
		});
		Assert.Equal(12, LaidOut.Lines(pages[0]).Single(line => line.Text == "L1").Top, 9);
		Assert.Equal(["Header", "Footer", "L9", "L10"], LaidOut.Texts(pages[1]));
	}

	[Fact]
	public void GivenPageNumbersWithTheTotalWhenLaidOutThenEachPageShowsItsNumberAndTheCount()
	{
		// Arrange — nine lines of content a page
		Document document = Document.Create(LaidOut.Page(DocumentPaginationTests.Width, DocumentPaginationTests.Height), builder =>
		{
			builder.Content(content => content.Text(LaidOut.NumberedLines(25)));
			builder.Footer(footer => footer.AlignCenter().PageNumber("Page {0} of {1}"));
		});

		// Act
		IReadOnlyList<PageLayout> pages = document.Pages;

		// Assert
		Assert.Equal(3, pages.Count);
		Assert.Equal(["Page 1 of 3", "Page 2 of 3", "Page 3 of 3"], pages.Select(page => LaidOut.Texts(page)[0]));
	}

	[Fact]
	public void GivenShowOnceInAHeaderWhenLaidOutThenItIsOnTheFirstPageOnly()
	{
		// Arrange
		Document document = Document.Create(LaidOut.Page(DocumentPaginationTests.Width, DocumentPaginationTests.Height), builder =>
		{
			builder.Header(header =>
			{
				header.ShowOnce().Text("First page only");
				header.Text("Every page");
			});
			builder.Content(content => content.Text(LaidOut.NumberedLines(15)));
		});

		// Act
		IReadOnlyList<PageLayout> pages = document.Pages;

		// Assert — the first page's content starts below two header lines, the second's below one
		Assert.Equal(["First page only", "Every page"], LaidOut.Texts(pages[0]).Take(2));
		Assert.Equal("Every page", LaidOut.Texts(pages[1])[0]);
		Assert.DoesNotContain("First page only", LaidOut.Texts(pages[1]));
		Assert.Equal(12, LaidOut.Lines(pages[1])[1].Top, 9);
	}

	[Fact]
	public void GivenASpacerAtTheBottomOfAPageWhenLaidOutThenItIsntCarriedToTheNext()
	{
		// Arrange
		Document document = DocumentPaginationTests.Create(content =>
		{
			content.Text(LaidOut.NumberedLines(9));
			content.Spacing(Length.FromPoints(50));
			content.Text("Next");
		});

		// Act
		IReadOnlyList<PageLayout> pages = document.Pages;

		// Assert
		Assert.Equal(["Next"], LaidOut.Texts(pages[1]));
		Assert.Equal(0, LaidOut.Lines(pages[1])[0].Top, 9);
	}

	[Fact]
	public void GivenColumnSpacingWhenLaidOutThenItIsBetweenElementsButNotAtAPagesTop()
	{
		// Arrange — two lines with 6 points between, four times, on pages of ten lines
		Document document = DocumentPaginationTests.Create(content => content.StackVertically(column =>
		{
			for (int number = 1; number <= 8; number++)
			{
				column.Text("P" + number);
			}
		}, Length.FromPoints(6)));

		// Act
		IReadOnlyList<PageLayout> pages = document.Pages;

		// Assert — seven fit (7 × 12 + 6 × 6 = 120); the eighth starts the next page, at its top
		Assert.Equal([0, 18, 36, 54, 72, 90, 108], LaidOut.Lines(pages[0]).Select(line => Math.Round(line.Top, 6)));
		Assert.Equal(0, LaidOut.Lines(pages[1])[0].Top, 9);
	}

	[Fact]
	public void GivenAPanelStackedHorizontallyTallerThanAPageWhenLaidOutThenThrowsDocumentLayoutExceptionNamingIt()
	{
		// Arrange
		Document document = DocumentPaginationTests.Create(content => content.StackHorizontally(row => row.Item().Text(LaidOut.NumberedLines(20))));

		// Act
		Action layOut = () => document.CountPages();

		// Assert
		DocumentLayoutException exception = Assert.Throws<DocumentLayoutException>(layOut);
		Assert.Contains("A panel of 1 item", exception.Message, StringComparison.Ordinal);
		Assert.Contains("240 pt", exception.Message, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenAHeaderAndFooterTallerThanThePageWhenLaidOutThenThrowsDocumentLayoutException()
	{
		// Arrange
		Document document = Document.Create(LaidOut.Page(DocumentPaginationTests.Width, DocumentPaginationTests.Height), builder =>
		{
			builder.Header(header => header.Text(LaidOut.NumberedLines(6)));
			builder.Content(content => content.Text("Content"));
			builder.Footer(footer => footer.Text(LaidOut.NumberedLines(5)));
		});

		// Act
		Action layOut = () => document.CountPages();

		// Assert
		DocumentLayoutException exception = Assert.Throws<DocumentLayoutException>(layOut);
		Assert.Contains("header and footer", exception.Message, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenAHeaderOfThousandsOfElementsOnThousandsOfPagesWhenLaidOutThenItStopsAtTheMostWork()
	{
		// Arrange — 3,000 elements laid out on each of 9,000 pages: more than the most, though each page is small
		Document document = Document.Create(LaidOut.Page(DocumentPaginationTests.Width, DocumentPaginationTests.Height), builder =>
		{
			builder.Header(header => header.StackVertically(column =>
			{
				for (int index = 0; index < 3_000; index++)
				{
					column.Spacer(Length.Zero);
				}
			}));
			builder.Content(content =>
			{
				for (int page = 0; page < 9_000; page++)
				{
					content.PageBreak();
				}
			});
		});

		// Act
		Action layOut = () => document.CountPages();

		// Assert
		DocumentLayoutException exception = Assert.Throws<DocumentLayoutException>(layOut);
		Assert.Contains("more than 25000000 elements", exception.Message.Replace(",", string.Empty, StringComparison.Ordinal), StringComparison.Ordinal);
	}

	[Fact]
	public void GivenMoreThanTheMostPagesWhenLaidOutThenThrowsDocumentLayoutException()
	{
		// Arrange
		Document document = DocumentPaginationTests.Create(content =>
		{
			for (int page = 0; page <= Document.MaxPages; page++)
			{
				content.PageBreak();
			}
		});

		// Act
		Action layOut = () => document.CountPages();

		// Assert
		DocumentLayoutException exception = Assert.Throws<DocumentLayoutException>(layOut);
		Assert.Contains("10000", exception.Message, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenADocumentWhenLaidOutTwiceThenThePagesAreTheSame()
	{
		// Arrange
		Document document = DocumentPaginationTests.Create(content => content.Text(LaidOut.NumberedLines(25)));

		// Act
		byte[] first = document.ToPdf();
		byte[] second = document.ToPdf();

		// Assert
		Assert.Equal(first, second);
		Assert.Same(document.Pages, document.Pages);
	}

	/// <summary>
	/// Makes a document of the test pages' size with content only.
	/// </summary>
	/// <param name="build">Adds the content.</param>
	/// <returns>The document.</returns>
	private static Document Create(Action<VerticalStackBuilder> build)
	{
		return Document.Create(LaidOut.Page(DocumentPaginationTests.Width, DocumentPaginationTests.Height), builder => builder.Content(build));
	}
}
