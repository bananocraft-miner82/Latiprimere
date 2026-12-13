using Latiprimere.Documents.Elements;
using Latiprimere.Documents.Resources;

namespace Latiprimere.Documents.Layout;

/// <summary>
/// Lays a whole document out, page by page, before anything is written (ADR 0078, D9): on each page the header at the
/// top and the footer at the bottom, then as much of the content as fits between them.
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
	/// <returns>Its pages.</returns>
	/// <exception cref="DocumentLayoutException">Something can't be placed on any page, or the document runs to more
	/// than <see cref="Document.MaxPages"/> pages.</exception>
	internal static IReadOnlyList<PageLayout> Paginate(Document document, bool marksElements)
	{
		int pageCount = 1;
		long steps = 0;
		List<PageLayout> pages = [];

		for (int round = 0; round < DocumentPaginator.MaxRounds; round++)
		{
			LayoutContext context = new LayoutContext(document.DefaultTextStyle, pageCount) { MarksElements = marksElements, Steps = steps };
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
			double footerHeight = 0;

			if (document.Footer is not null)
			{
				// Laid out at the top, then moved to the bottom once its height is known
				int mark = context.Mark;
				footerHeight = ElementLayout.Layout(document.Footer, edge with { Y = 0 }, null, context).Height;
				double footerTop = top + height - footerHeight;

				for (int index = mark; index < context.Commands.Count; index++)
				{
					context.Commands[index] = context.Commands[index].MovedDown(footerTop);
				}
			}

			double body = height - headerHeight - footerHeight;

			if (body <= ElementLayout.Tolerance)
			{
				throw new DocumentLayoutException(ExceptionMessages.FormatLayoutHeaderAndFooterTooTall(number, Length.FromPoints(headerHeight + footerHeight), Length.FromPoints(height)));
			}

			context.IsRepeat = false;
			context.TooLarge = null;
			LayoutRegion content = new LayoutRegion(left, top + headerHeight, width, body, 0, true, true);
			LayoutResult result = ElementLayout.Layout(document.Content, content, resume, context);

			switch (result.Status)
			{
				case LayoutStatus.Complete:
					pages.Add(new PageLayout(number, context.Commands));

					return pages;

				case LayoutStatus.Partial:
					pages.Add(new PageLayout(number, context.Commands));
					resume = result.Resume;
					break;

				default:
					throw DocumentPaginator.TooTall(context, document.Content, width, body);
			}
		}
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
