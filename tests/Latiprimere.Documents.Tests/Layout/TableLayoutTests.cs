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
			{ new TableElement { Columns = [TableColumn.Relative(1)], Rows = [new TableRow { Cells = [cell, cell] }] }, "Row 1 of the table needs 2 columns" },
			{ new TableElement { Columns = [TableColumn.Relative(1)], Rows = [new TableRow { Cells = [cell with { RowSpan = 2 }] }] }, "spans 2 rows" },
			{ new TableElement { Columns = [TableColumn.Relative(1), TableColumn.Relative(1)], Rows = [new TableRow { Cells = [cell with { RowSpan = 2 }, cell] }, new TableRow { Cells = [cell, cell] }] }, "Row 2 of the table needs 3 columns" },
			{ new TableElement { Columns = [TableColumn.Relative(0)] }, "share of a table column" },
			{ new TableElement { Columns = [TableColumn.Relative(1)], Rows = [new TableRow { Cells = [cell with { ColumnSpan = 0 }] }] }, "column span" },

			// Spans large enough to overflow a sum, as a template could give, are refused the same way
			{ new TableElement { Columns = [TableColumn.Relative(1)], Rows = [new TableRow { Cells = [cell] }, new TableRow { Cells = [cell with { RowSpan = int.MaxValue }] }] }, "spans 2147483647 rows" },
			{ new TableElement { Columns = [TableColumn.Relative(1), TableColumn.Relative(1)], Rows = [new TableRow { Cells = [cell, cell with { ColumnSpan = int.MaxValue }] }] }, "Row 1 of the table needs 2147483648 columns" },

			// Lines and columns out of range
			{ new TableElement { Columns = [TableColumn.Relative()], Lines = new TableLines { Outer = true, Thickness = Length.FromPoints(-1) } }, "line thickness" },
			{ new TableElement { Columns = [TableColumn.Relative()], Lines = new TableLines { Outer = true, Style = (LineStyle)9 } }, "line style" },
			{ new TableElement { Columns = [TableColumn.Relative(alignment: (HorizontalAlignment)9)] }, "alignment" },
			{ new TableElement { Columns = [null!] }, "table" },
		};
	}

	[Fact]
	public void GivenAColumnAlignedRightWhenLaidOutThenItsCellsEndAtTheColumnsRightEdge()
	{
		// Act — two columns of 100 points, the second right-aligned, with text given its own centring kept
		PageLayout page = TableLayoutTests.LayOut(table =>
		{
			table.Columns(columns => columns.Relative().Relative(alignment: HorizontalAlignment.Right));
			table.Row("A", "12.50");
			table.Row(row =>
			{
				row.Cell().Text("B");
				row.Cell().Text("Mid", alignment: TextAlignment.Center);
			});
		});

		// Assert
		List<LaidOut.Line> lines = LaidOut.Lines(page);
		LaidOut.Line amount = lines.Single(line => line.Text == "12.50");
		LaidOut.Line centred = lines.Single(line => line.Text == "Mid");
		Assert.Equal(200, amount.Left + amount.Width, 4);
		Assert.Equal(150, centred.Left + (centred.Width / 2), 4);
		Assert.Equal(0, lines.Single(line => line.Text == "A").Left, 6);
	}

	[Fact]
	public void GivenEveryLineWhenLaidOutThenEachEdgeIsDrawnOnce()
	{
		// Act — a header and two rows of two 100-point columns, each row 12 points
		PageLayout page = TableLayoutTests.LayOut(table =>
		{
			table.Columns(columns => columns.Relative().Relative());
			table.Header("H1", "H2");
			table.Row("A", "B");
			table.Row("C", "D");
			table.Lines(TableLines.Grid);
		});

		// Assert — between columns once per row, under the header, between the rows, and four around
		List<LineCommand> lines = page.Commands.OfType<LineCommand>().ToList();
		Assert.Equal(3, lines.Count(line => line.X1 == 100 && line.X2 == 100));
		Assert.Equal(2, lines.Count(line => line.Y1 == 12 && line.Y2 == 12));
		Assert.Equal(2, lines.Count(line => line.Y1 == 24 && line.Y2 == 24));
		Assert.Equal(4, lines.Count(line => line.Cap == LineCap.Square));
		Assert.Equal(11, lines.Count);
		Assert.All(lines, line => Assert.Equal((0.5, Color.Black, LineStyle.Solid), (line.Thickness, line.Color, line.Style)));
	}

	[Fact]
	public void GivenOnlyTheLineUnderTheHeaderWhenLaidOutThenNoOtherLineIsDrawn()
	{
		// Act
		PageLayout page = TableLayoutTests.LayOut(table =>
		{
			table.Columns(columns => columns.Relative().Relative());
			table.Header("H1", "H2");
			table.Row("A", "B");
			table.Row("C", "D");
			table.Lines(new TableLines { UnderHeader = true, Thickness = Length.FromPoints(1), Color = TableLayoutTests.Gray, Style = LineStyle.Dashed });
		});

		// Assert — one line for each of the body's first cells
		List<LineCommand> lines = page.Commands.OfType<LineCommand>().ToList();
		Assert.Equal([(0.0, 100.0), (100.0, 200.0)], lines.Select(line => (line.X1, line.X2)));
		Assert.All(lines, line => Assert.Equal((12.0, 1.0, TableLayoutTests.Gray, LineStyle.Dashed), (line.Y1, line.Thickness, line.Color, line.Style)));
	}

	[Fact]
	public void GivenACellSpanningColumnsWhenLaidOutThenNoLineCrossesIt()
	{
		// Act
		PageLayout page = TableLayoutTests.LayOut(table =>
		{
			table.Columns(columns => columns.Relative().Relative());
			table.Row("A", "B");
			table.Row(row => row.Cell(columnSpan: 2).Text("Both"));
			table.Lines(new TableLines { BetweenColumns = true });
		});

		// Assert — the line between the columns only beside the first row
		LineCommand line = Assert.Single(page.Commands.OfType<LineCommand>());
		Assert.Equal((100.0, 0.0, 100.0, 12.0), (line.X1, line.Y1, line.X2, line.Y2));
	}

	[Fact]
	public void GivenATableAcrossPagesWithLinesAroundItWhenLaidOutThenEachPageIsClosedAndItsHeaderRuled()
	{
		// Act — a header and fifteen rows: nine after the header on the first page of ten lines
		Document document = TableLayoutTests.Create(table =>
		{
			table.Columns(columns => columns.Relative());
			table.Header("Heading");

			for (int row = 1; row <= 15; row++)
			{
				table.Row($"R{row}");
			}

			table.Lines(new TableLines { Outer = true, UnderHeader = true });
		});

		// Assert — on each page, the box around what's there, and the line under the repeated header
		Assert.Equal(2, document.Pages.Count);

		foreach (PageLayout page in document.Pages)
		{
			List<LineCommand> lines = page.Commands.OfType<LineCommand>().ToList();
			double bottom = lines.Where(line => line.Cap == LineCap.Square).Max(line => Math.Max(line.Y1, line.Y2));
			Assert.Equal(12 * (1 + LaidOut.Texts(page).Length - 1), bottom, 6);
			Assert.Single(lines, line => line.Cap == LineCap.Butt && line.Y1 == 12);
		}
	}

	[Fact]
	public void GivenAHeaderBackgroundWhenLaidOutThenItIsBehindTheHeaderRowsOnly()
	{
		// Act
		PageLayout page = TableLayoutTests.LayOut(table =>
		{
			table.Columns(columns => columns.Relative());
			table.Header("Heading");
			table.Row("Row");
			table.HeaderBackground(TableLayoutTests.Gray);
		});

		// Assert
		Assert.Equal(new FillCommand(0, 0, 200, 12, TableLayoutTests.Gray), Assert.Single(LaidOut.Fills(page)));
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
