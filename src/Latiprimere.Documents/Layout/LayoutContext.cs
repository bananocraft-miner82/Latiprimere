using System.Globalization;
using System.Runtime.CompilerServices;
using Latiprimere.Documents.Elements;
using Latiprimere.Documents.Resources;
using Latiprimere.Documents.Text;

namespace Latiprimere.Documents.Layout;

/// <summary>
/// What laying out a document keeps track of as it goes: the page's draw commands, which page it is, the text style
/// around the element, and the text already wrapped.
/// </summary>
internal sealed class LayoutContext
{
	/// <summary>Text already wrapped, by element, for the widths and styles it was wrapped at.</summary>
	private readonly ConditionalWeakTable<TextElement, List<(double Width, TextStyle Style, TextBlock Block)>> blocks = new ConditionalWeakTable<TextElement, List<(double Width, TextStyle Style, TextBlock Block)>>();

	/// <summary>Tables already placed, by element, with the column widths worked out for them.</summary>
	private readonly ConditionalWeakTable<TableElement, TableLayout.TablePlan> tables = new ConditionalWeakTable<TableElement, TableLayout.TablePlan>();

	/// <summary>
	/// Initialises a new instance of the <see cref="LayoutContext"/> class.
	/// </summary>
	/// <param name="defaultStyle">The document's text style.</param>
	/// <param name="pageCount">How many pages the document is taken to have, for page numbers.</param>
	public LayoutContext(TextStyle defaultStyle, int pageCount)
	{
		this.DefaultStyle = defaultStyle;
		this.PageCount = pageCount;
	}

	/// <summary>
	/// Gets or sets a value indicating whether where each element lands is recorded, as an <see cref="ElementMark"/>
	/// among the draw commands, for the designer. Printing never records them.
	/// </summary>
	public bool MarksElements { get; init; }

	/// <summary>
	/// Gets the size of a dot, in points, of the printer the document is laid out for, whose barcodes then have
	/// modules of whole dots (ADR 0090, D2), or <see langword="null"/> for a PDF, which has no dots.
	/// </summary>
	public double? Dot { get; init; }

	/// <summary>
	/// Gets or sets how many elements have been laid out, counting every page and every round of pagination, so a
	/// document can't take unbounded work: see <see cref="CountStep"/>.
	/// </summary>
	public long Steps { get; set; }

	/// <summary>
	/// Counts an element laid out.
	/// </summary>
	/// <exception cref="DocumentLayoutException">More than <see cref="DocumentPaginator.MaxLayoutSteps"/> have been
	/// laid out.</exception>
	public void CountStep()
	{
		if (++this.Steps > DocumentPaginator.MaxLayoutSteps)
		{
			throw new DocumentLayoutException(ExceptionMessages.FormatLayoutTooMuchWork(DocumentPaginator.MaxLayoutSteps));
		}
	}

	/// <summary>
	/// Gets the draw commands of the page being laid out.
	/// </summary>
	public List<DrawCommand> Commands { get; private set; } = new List<DrawCommand>();

	/// <summary>
	/// Gets or sets the number of the page being laid out, from 1.
	/// </summary>
	public int PageNumber { get; set; } = 1;

	/// <summary>
	/// Gets how many pages the document is taken to have.
	/// </summary>
	public int PageCount { get; }

	/// <summary>
	/// Gets or sets a value indicating whether a page number was printed, so the page count must be right.
	/// </summary>
	public bool UsesPageCount { get; set; }

	/// <summary>
	/// Gets or sets a value indicating whether what is being laid out is a repeat, such as a header after the first
	/// page, which <see cref="ShowOnceElement"/> leaves out.
	/// </summary>
	public bool IsRepeat { get; set; }

	/// <summary>
	/// Gets or sets the style of text whose runs give none.
	/// </summary>
	public TextStyle DefaultStyle { get; set; }

	/// <summary>
	/// Gets or sets the innermost element that didn't fit at the top of a page, with the width it had, for the
	/// message when the page can't be laid out.
	/// </summary>
	public (DocumentElement Element, double Width)? TooLarge { get; set; }

	/// <summary>
	/// Gets where the next draw command will go, to take back what comes after it.
	/// </summary>
	public int Mark
	{
		get
		{
			return this.Commands.Count;
		}
	}

	/// <summary>
	/// Starts a page's commands.
	/// </summary>
	/// <param name="number">The page's number.</param>
	public void StartPage(int number)
	{
		this.PageNumber = number;
		this.Commands = new List<DrawCommand>();
	}

	/// <summary>
	/// Takes back the draw commands since a mark.
	/// </summary>
	/// <param name="mark">The mark.</param>
	public void Rollback(int mark)
	{
		this.Commands.RemoveRange(mark, this.Commands.Count - mark);
	}

	/// <summary>
	/// Gets a table's cells placed, from the cache once it has been placed in this layout.
	/// </summary>
	/// <param name="table">The table.</param>
	/// <param name="plan">Places it, the first time.</param>
	/// <returns>Its plan.</returns>
	public TableLayout.TablePlan GetTablePlan(TableElement table, Func<TableElement, TableLayout.TablePlan> plan)
	{
		if (!this.tables.TryGetValue(table, out TableLayout.TablePlan? planned))
		{
			planned = plan(table);
			this.tables.Add(table, planned);
		}

		return planned;
	}

	/// <summary>
	/// Gets a paragraph wrapped to a width, from the cache when it holds no page numbers.
	/// </summary>
	/// <param name="text">The paragraph.</param>
	/// <param name="width">The width.</param>
	/// <returns>Its lines, cut to <see cref="TextElement.MaxLines"/>.</returns>
	public TextBlock GetBlock(TextElement text, double width)
	{
		bool hasPageNumbers = text.Runs.Any(run => run is PageNumberRun);

		if (!hasPageNumbers && this.blocks.TryGetValue(text, out List<(double Width, TextStyle Style, TextBlock Block)>? cached))
		{
			foreach ((double cachedWidth, TextStyle style, TextBlock block) in cached)
			{
				if (cachedWidth == width && ReferenceEquals(style, this.DefaultStyle))
				{
					return block;
				}
			}
		}

		List<StyledText> runs = new List<StyledText>(text.Runs.Count);

		foreach (TextRun run in text.Runs)
		{
			TextStyle style = run.Style ?? this.DefaultStyle;

			switch (run)
			{
				case PlainTextRun plain:
					runs.Add(new StyledText(plain.Text, style));
					break;

				case PageNumberRun pageNumber:
					runs.Add(new StyledText(string.Format(CultureInfo.InvariantCulture, pageNumber.Format, this.PageNumber, this.PageCount), style));
					this.UsesPageCount = true;
					break;
			}
		}

		if (runs.Count == 0)
		{
			runs.Add(new StyledText(string.Empty, this.DefaultStyle));
		}

		TextBlock laidOut = TextLayout.Layout(runs, width);

		if (text.MaxLines is int maxLines && laidOut.Lines.Count > maxLines)
		{
			List<TextLine> kept = laidOut.Lines.Take(maxLines).ToList();
			kept[^1] = text.Ellipsis ? TextLayout.Ellipsize(kept[^1], width) : kept[^1] with { EndsParagraph = true };
			laidOut = new TextBlock(kept);
		}

		if (!hasPageNumbers)
		{
			this.blocks.GetOrCreateValue(text).Add((width, this.DefaultStyle, laidOut));
		}

		return laidOut;
	}
}
