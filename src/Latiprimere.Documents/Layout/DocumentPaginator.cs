using Latiprimere.Documents.Elements;
using Latiprimere.Documents.Resources;

namespace Latiprimere.Documents.Layout;

/// <summary>
/// Lays a whole document out, page by page, before anything is written (ADR 0078, D9): on each page the header at the
/// top and the footer at the bottom, then as much of the content as fits between them. A page of a roll has room for
/// the longest page, and then ends where its content does, with the footer right under it (ADR 0090, D6).
/// </summary>
/// <remarks>
/// A page number with the total ("Page 2 of 5") needs the total before it is known: the document is laid out taking
/// it to have one page, and again with the count that gave, until the count holds, as a wider total can push text on
/// to another page.
/// </remarks>
internal static class DocumentPaginator
{
	/// <summary>The most times a document is laid out again for its page count to hold.</summary>
	private const int MaxRounds = 5;

	/// <summary>The shortest page, in points: PDF has none shorter, and a roll's page may have nothing on it.</summary>
	private const double MinPageHeight = 3;

	/// <summary>
	/// The most elements laid out for one document, counting every page and round: headers and footers are laid out on
	/// every page, so a small document can otherwise ask for unbounded work.
	/// </summary>
	internal const long MaxLayoutSteps = 25_000_000;

	/// <summary>
	/// Lays a document out.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <returns>Its pages.</returns>
	/// <exception cref="DocumentLayoutException">Something can't be placed on any page, or the document runs to more
	/// than <see cref="Document.MaxPages"/> pages.</exception>
	internal static IReadOnlyList<PageLayout> Paginate(Document document)
	{
		return DocumentPaginator.Paginate(document, marksElements: false);
	}

	/// <summary>
	/// Lays a document out, recording where each element lands if asked, for the designer (ADR 0081, D6).
	/// </summary>
	/// <param name="document">The document.</param>
	/// <param name="marksElements">Whether each page's commands include an <see cref="ElementMark"/> for each element
	/// on it.</param>
	/// <param name="dot">The size of a printer's dot, in points, to lay barcodes out in whole dots (ADR 0090, D2), or
	/// <see langword="null"/> for a PDF.</param>
	/// <returns>Its pages.</returns>
	/// <exception cref="DocumentLayoutException">Something can't be placed on any page, or the document runs to more
	/// than <see cref="Document.MaxPages"/> pages.</exception>
	internal static IReadOnlyList<PageLayout> Paginate(Document document, bool marksElements, double? dot = null)
	{
		int pageCount = 1;
		long steps = 0;
		List<PageLayout> pages = [];

		for (int round = 0; round < DocumentPaginator.MaxRounds; round++)
		{
			LayoutContext context = new LayoutContext(document.DefaultTextStyle, pageCount) { MarksElements = marksElements, Dot = dot, Steps = steps };
			pages = DocumentPaginator.PaginateOnce(document, context);
			steps = context.Steps;

			if (!context.UsesPageCount || pages.Count == pageCount)
			{
				break;
			}

			pageCount = pages.Count;
		}

		return pages;
	}

	/// <summary>
	/// Lays a document out once, with a page count taken as known.
	/// </summary>
	private static List<PageLayout> PaginateOnce(Document document, LayoutContext context)
	{
		PageSettings page = document.Page;
		double left = page.Margins.Left.Points;
		double top = page.Margins.Top.Points;
		double width = page.ContentWidth.Points;
		double height = page.ContentHeight.Points;
		List<PageLayout> pages = new List<PageLayout>();
		object? resume = null;

		for (int number = 1; ; number++)
		{
			if (number > Document.MaxPages)
			{
				throw new DocumentLayoutException(ExceptionMessages.FormatLayoutTooManyPages(Document.MaxPages));
			}

			context.StartPage(number);
			context.IsRepeat = number > 1;
			LayoutRegion edge = new LayoutRegion(left, top, width, double.PositiveInfinity, 0, false, false);
			double headerHeight = document.Header is null ? 0 : ElementLayout.Layout(document.Header, edge, null, context).Height;

			// Laid out at the top, then moved under the content once its height is known
			int footerStart = context.Mark;
			double footerHeight = document.Footer is null ? 0 : ElementLayout.Layout(document.Footer, edge with { Y = 0 }, null, context).Height;
			int footerEnd = context.Mark;
			double body = height - headerHeight - footerHeight;

			if (body <= ElementLayout.Tolerance)
			{
				throw new DocumentLayoutException(ExceptionMessages.FormatLayoutHeaderAndFooterTooTall(number, Length.FromPoints(headerHeight + footerHeight), Length.FromPoints(height)));
			}

			context.IsRepeat = false;
			context.TooLarge = null;
			LayoutRegion content = new LayoutRegion(left, top + headerHeight, width, body, 0, true, true);
			LayoutResult result = ElementLayout.Layout(document.Content, content, resume, context);

			if (result.Status == LayoutStatus.NothingFits)
			{
				throw DocumentPaginator.TooTall(context, document.Content, width, body);
			}

			double used = page.IsRoll ? headerHeight + result.Height + footerHeight : height;

			for (int index = footerStart; index < footerEnd; index++)
			{
				context.Commands[index] = context.Commands[index].MovedDown(top + used - footerHeight);
			}

			double pageHeight = page.IsRoll ? DocumentPaginator.RollPageHeight(page.Margins.Vertical.Points + used) : page.Height.Points;
			pages.Add(new PageLayout(number, pageHeight, context.Commands));

			if (result.Status == LayoutStatus.Complete)
			{
				return pages;
			}

			resume = result.Resume;
		}
	}

	/// <summary>
	/// Rounds a roll's page's height up to a hundredth of a millimetre, as paper sizes are kept, so that the page and the
	/// paper it is printed on are the same length.
	/// </summary>
	private static double RollPageHeight(double points)
	{
		double hundredths = Length.FromPoints(Math.Max(DocumentPaginator.MinPageHeight, points)).Millimeters * 100;

		return Length.FromMillimeters(Math.Ceiling(hundredths - 1e-6) / 100).Points;
	}

	/// <summary>
	/// Makes the exception for an element that fits on no page, measuring how tall it is.
	/// </summary>
	private static DocumentLayoutException TooTall(LayoutContext context, DocumentElement content, double width, double body)
	{
		(DocumentElement element, double elementWidth) = context.TooLarge ?? (content, width);
		LayoutRegion unlimited = new LayoutRegion(0, 0, elementWidth, double.PositiveInfinity, 0, false, false);
		double height = ElementLayout.Measure(element, unlimited, null, context).Height;

		return new DocumentLayoutException(ExceptionMessages.FormatLayoutTooTall(ElementDescriber.Describe(element), Length.FromPoints(height), Length.FromPoints(body)));
	}
}
