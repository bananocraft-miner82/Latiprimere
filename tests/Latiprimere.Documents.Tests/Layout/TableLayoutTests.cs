using Latiprimere.Documents.Elements;
using Latiprimere.Documents.Layout;
using Xunit;

namespace Latiprimere.Documents.Tests.Layout;

/// <summary>
/// Tables (ADR 0078, D6): column widths, cells placed past spans, rows as tall as their tallest cells, rows moved to
/// the next page whole, the header repeated, the footer at the end, and the errors. Text is Helvetica at 10 points,
/// 12 points a line, on pages 200 points wide and 121 tall, so ten lines fit on a page.
/// </summary>
public sealed class TableLayoutTests
{
	private const double Width = 200;  // The page's width, in points
	private const double Height = 121; // Its height: ten lines

	private static readonly Color Gray = Color.FromGray(230);

	[Fact]
	public void GivenFixedAndRelativeColumnsWhenLaidOutThenEachCellStartsAtItsColumn()
	{
		// Act — 50 fixed leave 150, shared 2 to 1
		PageLayout page = TableLayoutTests.LayOut(table =>
		{
			table.Columns(columns => columns.Fixed(Length.FromPoints(50)).Relative(2).Relative());
			table.Row("A", "B", "C");
		});

		// Assert
		Assert.Equal([0, 50, 150], LaidOut.Lines(page).Select(line => Math.Round(line.Left, 6)));
	}

	[Fact]
	public void GivenAnAutomaticColumnWhenLaidOutThenItIsAsWideAsItsWidestCell()
	{
		// Act — H is 7.22 points wide
		PageLayout page = TableLayoutTests.LayOut(table =>
		{
			table.Columns(columns => columns.Auto().Relative());
			table.Row("H", "X");
			table.Row("HHH", "Y");
		});

		// Assert
		Assert.Equal(3 * 7.22, LaidOut.Lines(page).Single(line => line.Text == "X").Left, 4);
	}

	[Fact]
	public void GivenCellsOfDifferentHeightsWhenLaidOutThenEachRowIsAsTallAsItsTallestCell()
	{
		// Act
		PageLayout page = TableLayoutTests.LayOut(table =>
		{
			table.Columns(columns => columns.Relative().Relative());
			table.Row(LaidOut.NumberedLines(3), "Short");
			table.Row("Next", "Row");
		});

		// Assert
		Assert.Equal(36, LaidOut.Lines(page).Single(line => line.Text == "Next").Top, 9);
	}

	[Fact]
	public void GivenMoreRowsThanAPageHoldsWhenLaidOutThenTheHeaderIsRepeatedOnEachPage()
	{
		// Act — a header and 25 rows: nine rows a page under the header
		Document document = TableLayoutTests.Create(table =>
		{
			table.Columns(columns => columns.Relative());
			table.Header("Item");

			for (int number = 1; number <= 25; number++)
			{
				table.Row("R" + number);
			}
		});

		// Assert
		IReadOnlyList<PageLayout> pages = document.Pages;
		Assert.Equal(3, pages.Count);
		Assert.All(pages, page => Assert.Equal(("Item", 0.0), (LaidOut.Lines(page)[0].Text, LaidOut.Lines(page)[0].Top)));
		Assert.Equal(["Item", .. Enumerable.Range(10, 9).Select(number => "R" + number)], LaidOut.Texts(pages[1]));
		Assert.Equal(["Item", .. Enumerable.Range(19, 7).Select(number => "R" + number)], LaidOut.Texts(pages[2]));
	}

	[Fact]
	public void GivenATableOfSixtyThousandRowsWithAnAutomaticColumnWhenLaidOutThenItsRowsArePlacedAndMeasuredOnce()
	{
		// Arrange — nine rows a page, so about 6,700 pages. Placing every row and measuring the automatic column on
		// each page would be 400 million cells, past the 25 million elements a layout may take, and minutes of work
		Document document = TableLayoutTests.Create(table =>
		{
			table.Columns(columns => columns.Auto().Relative());
			table.Header("Item", "Note");

			for (int number = 1; number <= 60_000; number++)
			{
				table.Row("R" + number, "Note");
			}
		});

		// Act
		IReadOnlyList<PageLayout> pages = document.Pages;

		// Assert
		Assert.Equal(6_667, pages.Count);
		Assert.Equal(["Item", "Note", "R59995", "Note", "R59996", "Note", "R59997", "Note", "R59998", "Note", "R59999", "Note", "R60000", "Note"], LaidOut.Texts(pages[^1]));
	}

	[Fact]
	public void GivenAFooterWhenTheLastRowWouldLeaveNoRoomForItThenTheLastRowMovesWithIt()
	{
		// Act — ten rows fill the page; the footer needs an eleventh line
		Document document = TableLayoutTests.Create(table =>
		{
			table.Columns(columns => columns.Relative());

			for (int number = 1; number <= 10; number++)
			{
				table.Row("R" + number);
			}

			table.Footer("Total");
		});

		// Assert
		IReadOnlyList<PageLayout> pages = document.Pages;
		Assert.Equal(Enumerable.Range(1, 9).Select(number => "R" + number), LaidOut.Texts(pages[0]));
		Assert.Equal(["R10", "Total"], LaidOut.Texts(pages[1]));
	}

	[Fact]
	public void GivenACellSpanningRowsWhenItNeedsMoreThanTheyGiveThenTheLastRowIsMadeTaller()
	{
		// Act — the spanning cell has three lines; its two rows one each
		PageLayout page = TableLayoutTests.LayOut(table =>
		{
			table.Columns(columns => columns.Relative().Relative());
			table.Row(row =>
			{
				row.Cell(1, 2).Text(LaidOut.NumberedLines(3));
				row.Cell().Text("A");
			});
			table.Row(row => row.Cell().Text("B"));
			table.Row("After", string.Empty);
		});

		// Assert
		List<LaidOut.Line> lines = LaidOut.Lines(page);
		Assert.Equal(100, lines.Single(line => line.Text == "B").Left, 6);
		Assert.Equal(12, lines.Single(line => line.Text == "B").Top, 9);
		Assert.Equal(36, lines.Single(line => line.Text == "After").Top, 9);
	}

	[Fact]
	public void GivenRowsLinkedByASpanningCellWhenTheyWouldSplitThenTheyMoveToTheNextPageTogether()
	{
		// Act — eight rows, then two linked rows with room for one
		Document document = TableLayoutTests.Create(table =>
		{
			table.Columns(columns => columns.Relative().Relative());

			for (int number = 1; number <= 9; number++)
			{
				table.Row("R" + number, string.Empty);
			}

			table.Row(row =>
			{
				row.Cell(1, 2).Text("Span");
				row.Cell().Text("S1");
			});
			table.Row(row => row.Cell().Text("S2"));
		});

		// Assert
		Assert.Equal(["Span", "S1", "S2"], LaidOut.Texts(document.Pages[1]));
	}

	[Fact]
	public void GivenACellSpanningColumnsWhenLaidOutThenTheNextCellIsPastIt()
	{
		// Act
		PageLayout page = TableLayoutTests.LayOut(table =>
		{
			table.Columns(columns => columns.Fixed(Length.FromPoints(40)).Fixed(Length.FromPoints(60)).Relative());
			table.Row(row =>
			{
				row.Cell(2).Background(TableLayoutTests.Gray).Text("Wide");
				row.Cell().Text("Last");
			});
		});

		// Assert
		Assert.Equal(100, Assert.Single(LaidOut.Fills(page)).Width, 9);
		Assert.Equal(100, LaidOut.Lines(page).Single(line => line.Text == "Last").Left, 9);
	}

	[Fact]
	public void GivenAnAlternateRowBackgroundWhenLaidOutThenEverySecondRowHasIt()
	{
		// Act
		PageLayout page = TableLayoutTests.LayOut(table =>
		{
			table.Columns(columns => columns.Relative());
			table.Header("Header");
			table.AlternateRowBackground(TableLayoutTests.Gray);

			for (int number = 1; number <= 4; number++)
			{
				table.Row("R" + number);
			}
		});

		// Assert — the header, then rows at 12, 24, 36 and 48: the second and fourth shaded
		Assert.Equal([new FillCommand(0, 24, 200, 12, TableLayoutTests.Gray), new FillCommand(0, 48, 200, 12, TableLayoutTests.Gray)], LaidOut.Fills(page));
	}

	[Fact]
	public void GivenAHeaderStyleAndCellPaddingWhenLaidOutThenTheHeaderTakesTheStyleAndEachCellIsPadded()
	{
		// Act
		PageLayout page = TableLayoutTests.LayOut(table =>
		{
			table.Columns(columns => columns.Relative());
			table.HeaderStyle(TextStyle.Default.WithSize(20));
			table.CellPadding(Length.FromPoints(3));
			table.Header("Big");
			table.Row("Small");
		});

		// Assert — 20 points is 24 a line, and 3 above and below
		List<LaidOut.Line> lines = LaidOut.Lines(page);
		Assert.Equal((3.0, 3.0), (lines[0].Left, lines[0].Top));
		Assert.Equal(33, lines[1].Top, 9);
	}

	[Fact]
	public void GivenATableInARowWhenItIsTallerThanThePageThenItIsCutAtItsLastWholeRow()
	{
		// Act
		Document document = Document.Create(LaidOut.Page(TableLayoutTests.Width, TableLayoutTests.Height), builder => builder.Content(content =>
			content.Height(Length.FromPoints(30)).Table(table =>
			{
				table.Columns(columns => columns.Relative());

				for (int number = 1; number <= 5; number++)
				{
					table.Row("R" + number);
				}
			})));

		// Assert
		Assert.Equal(["R1", "R2"], LaidOut.Texts(Assert.Single(document.Pages)));
	}

	[Fact]
	public void GivenARowTallerThanAPageWhenLaidOutThenThrowsDocumentLayoutException()
	{
		// Arrange
		Document document = TableLayoutTests.Create(table =>
		{
			table.Columns(columns => columns.Relative());
			table.Row(LaidOut.NumberedLines(12));
		});

		// Act
		Action layOut = () => document.CountPages();

		// Assert
		DocumentLayoutException exception = Assert.Throws<DocumentLayoutException>(layOut);
		Assert.Contains("A table of 1 row", exception.Message, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenFixedColumnsWiderThanTheSpaceWhenLaidOutThenThrowsDocumentLayoutException()
	{
		// Arrange
		Document document = TableLayoutTests.Create(table =>
		{
			table.Columns(columns => columns.Fixed(Length.FromPoints(150)).Fixed(Length.FromPoints(100)));
			table.Row("A", "B");
		});

		// Act
		Action layOut = () => document.CountPages();

		// Assert
		DocumentLayoutException exception = Assert.Throws<DocumentLayoutException>(layOut);
		Assert.Contains("250 pt", exception.Message, StringComparison.Ordinal);
	}

	[Theory]
	[MemberData(nameof(TableLayoutTests.InvalidTables))]
	public void GivenATableOutOfRangeWhenTheDocumentIsMadeThenThrowsArgumentException(TableElement table, string expected)
	{
		// Act
		Action create = () => Document.Create(LaidOut.Page(TableLayoutTests.Width, TableLayoutTests.Height), builder => builder.Content(content => content.Element(table)));

		// Assert
		ArgumentException exception = Assert.Throws<ArgumentException>(create);
		Assert.Contains(expected, exception.Message, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenASpanLessThanOneWhenACellIsAddedThenThrowsArgumentOutOfRange()
	{
		// Act
		Action create = () => TableLayoutTests.Create(table => table.Row(row => row.Cell(0)));

		// Assert
		Assert.Throws<ArgumentOutOfRangeException>(create);
	}

	/// <summary>
	/// Gets tables out of range, with words their messages hold.
	/// </summary>
	/// <returns>The tables and words.</returns>
	public static TheoryData<TableElement, string> InvalidTables()
	{
		TableCell cell = new TableCell { Content = new SpacerElement() };

		return new TheoryData<TableElement, string>
		{
			{ new TableElement { Rows = [new TableRow { Cells = [cell] }] }, "no columns" },
			{ new TableElement { Columns = [ItemWidth.Relative(1)], Rows = [new TableRow { Cells = [cell, cell] }] }, "Row 1 of the table needs 2 columns" },
			{ new TableElement { Columns = [ItemWidth.Relative(1)], Rows = [new TableRow { Cells = [cell with { RowSpan = 2 }] }] }, "spans 2 rows" },
			{ new TableElement { Columns = [ItemWidth.Relative(1), ItemWidth.Relative(1)], Rows = [new TableRow { Cells = [cell with { RowSpan = 2 }, cell] }, new TableRow { Cells = [cell, cell] }] }, "Row 2 of the table needs 3 columns" },
			{ new TableElement { Columns = [ItemWidth.Relative(0)] }, "share of a table column" },
			{ new TableElement { Columns = [ItemWidth.Relative(1)], Rows = [new TableRow { Cells = [cell with { ColumnSpan = 0 }] }] }, "column span" },

			// Spans large enough to overflow a sum, as a template could give, are refused the same way
			{ new TableElement { Columns = [ItemWidth.Relative(1)], Rows = [new TableRow { Cells = [cell] }, new TableRow { Cells = [cell with { RowSpan = int.MaxValue }] }] }, "spans 2147483647 rows" },
			{ new TableElement { Columns = [ItemWidth.Relative(1), ItemWidth.Relative(1)], Rows = [new TableRow { Cells = [cell, cell with { ColumnSpan = int.MaxValue }] }] }, "Row 1 of the table needs 2147483648 columns" },
		};
	}

	/// <summary>
	/// Makes a document of one table.
	/// </summary>
	private static Document Create(Action<TableBuilder> build)
	{
		return Document.Create(LaidOut.Page(TableLayoutTests.Width, TableLayoutTests.Height), builder => builder.Content(content => content.Table(build)));
	}

	/// <summary>
	/// Lays a one-page document of one table out.
	/// </summary>
	private static PageLayout LayOut(Action<TableBuilder> build)
	{
		return Assert.Single(TableLayoutTests.Create(build).Pages);
	}
}
