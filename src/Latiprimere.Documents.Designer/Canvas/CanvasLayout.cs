using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Models;
using Latiprimere.Documents.Elements;
using Latiprimere.Documents.Layout;

namespace Latiprimere.Documents.Designer.Canvas;

/// <summary>
/// A design laid out for the canvas (ADR 0081, D6): by <c>Latiprimere.Documents</c>'s own layout, so the pages are
/// the printout's, with where each element landed, and the pages written as PDF to be drawn.
/// </summary>
/// <param name="Pages">The pages, not yet drawn.</param>
/// <param name="Pdf">The pages as PDF.</param>
internal sealed record CanvasLayout(IReadOnlyList<CanvasPage> Pages, byte[] Pdf)
{
	/// <summary>Gets the width the text being typed in can have, or <see langword="null"/> when none is, or it's nowhere
	/// on the pages.</summary>
	public TypingRoom? Room { get; init; }

	/// <summary>How tall the content of a roll with nothing in it is shown, so there's room to drop into.</summary>
	private static readonly Length EmptyRollHeight = Length.FromMillimeters(40);

	/// <summary>
	/// Lays a design out.
	/// </summary>
	/// <param name="design">The design.</param>
	/// <returns>Its pages.</returns>
	/// <exception cref="DocumentLayoutException">Something can't be placed on any page.</exception>
	public static CanvasLayout LayOut(DesignDocument design)
	{
		return CanvasLayout.LayOut(new CanvasView(design, null, Filled: false));
	}

	/// <summary>
	/// Gets why a design can't be laid out, as its pages are drawn, without drawing them.
	/// </summary>
	/// <param name="design">The design, valid.</param>
	/// <returns>Why, or <see langword="null"/> when it can be.</returns>
	public static string? WhyNot(DesignDocument design)
	{
		ArgumentNullException.ThrowIfNull(design);

		try
		{
			DocumentPaginator.Paginate(DesignView.Build(design).Document, marksElements: false);

			return null;
		}
		catch (DocumentLayoutException exception)
		{
			return exception.Message;
		}
	}

	/// <summary>
	/// Finds where a design's elements land, without writing its pages to be drawn.
	/// </summary>
	/// <param name="design">The design, valid.</param>
	/// <returns>Its pages, or none when it can't be laid out.</returns>
	public static IReadOnlyList<CanvasPage> Measure(DesignDocument design)
	{
		ArgumentNullException.ThrowIfNull(design);

		try
		{
			(Document document, IReadOnlyDictionary<DocumentElement, ElementPath> paths) = DesignView.Build(design);

			return CanvasLayout.PagesOf(document, DocumentPaginator.Paginate(document, marksElements: true), paths);
		}
		catch (DocumentLayoutException)
		{
			return [];
		}
	}

	/// <summary>
	/// Lays out a view of a design: with its placeholders, those not in the model marked, or filled with the model's
	/// data (ADR 0081, D10).
	/// </summary>
	/// <param name="view">The view.</param>
	/// <returns>Its pages and its PDF.</returns>
	/// <exception cref="DocumentLayoutException">It can't be laid out.</exception>
	/// <exception cref="Templates.DocumentTemplateException">Filled, the data doesn't fit the template.</exception>
	/// <exception cref="ArgumentException">Filled, a value can't be printed where it goes.</exception>
	public static CanvasLayout LayOut(CanvasView view)
	{
		ArgumentNullException.ThrowIfNull(view);

		if (view is { Filled: true, Typing: TypedCopy typed })
		{
			view = view with { Design = DesignView.WithTyped(view.Design, typed.Path) };
		}

		(Document document, IReadOnlyDictionary<DocumentElement, ElementPath> paths) = CanvasLayout.Build(view);
		IReadOnlyList<PageLayout> laidOut = DocumentPaginator.Paginate(document, marksElements: true);
		IReadOnlyList<CanvasPage> pages = CanvasLayout.PagesOf(document, laidOut, paths);

		if (view.Typing is TypedCopy typing)
		{
			laidOut = CanvasLayout.Without(laidOut, paths, typing);
		}

		using MemoryStream pdf = new MemoryStream();
		DocumentRenderer.Write(document, laidOut, pdf);

		return new CanvasLayout(pages, pdf.ToArray()) { Room = CanvasLayout.RoomToType(view, pages) };
	}

	/// <summary>
	/// Makes the document a view shows.
	/// </summary>
	/// <param name="view">The view.</param>
	/// <returns>The document, and the path of each of the design's elements in it.</returns>
	private static (Document Document, IReadOnlyDictionary<DocumentElement, ElementPath> Paths) Build(CanvasView view)
	{
		DesignDocument design = view.Design;

		(Document document, IReadOnlyDictionary<DocumentElement, ElementPath> paths) = view switch
		{
			{ Filled: true, Model: DesignModel model } => FilledView.Build(design, model),
			{ Model: DesignModel model }               => DesignView.Build(design, TemplateProblems.Of(design, model)),
			_                                          => DesignView.Build(design),
		};

		return (design.Page.IsRoll && ElementTree.Children(design.Content).Count == 0 ? CanvasLayout.WithRoom(document) : document, paths);
	}

	/// <summary>
	/// Takes the words of the text being typed in off the pages, leaving everything where it is.
	/// </summary>
	/// <param name="laidOut">The pages.</param>
	/// <param name="paths">The design's elements in them.</param>
	/// <param name="typing">The text.</param>
	/// <returns>The pages without its words.</returns>
	private static List<PageLayout> Without(IReadOnlyList<PageLayout> laidOut, IReadOnlyDictionary<DocumentElement, ElementPath> paths, TypedCopy typing)
	{
		DocumentElement? typed = laidOut.SelectMany(page => page.Commands)
			.OfType<ElementMark>()
			.Select(mark => mark.Element)
			.Where(element => paths.TryGetValue(element, out ElementPath? path) && path.Equals(typing.Path))
			.Distinct(ReferenceEqualityComparer.Instance)
			.Cast<DocumentElement>()
			.ElementAtOrDefault(typing.Copy);

		// A text's mark comes straight after its words
		return laidOut
			.Select(page => page with
			{
				Commands = page.Commands
					.Where((command, index) => command is not TextCommand
						|| page.Commands.ElementAtOrDefault(index + 1) is not ElementMark mark
						|| !ReferenceEquals(mark.Element, typed))
					.ToList()
			})
			.ToList();
	}

	/// <summary>
	/// Finds how wide the text being typed in can be, by laying it out with more words than fit on a line: a box that's
	/// as wide as its words, such as a placed item's, grows, and any other stays as it is.
	/// </summary>
	/// <param name="view">The view.</param>
	/// <param name="pages">Its pages.</param>
	/// <returns>The room, or <see langword="null"/> when there's no such text on the pages.</returns>
	private static TypingRoom? RoomToType(CanvasView view, IReadOnlyList<CanvasPage> pages)
	{
		if (view.Typing is not TypedCopy typing || typing.FindIn(pages) is not (_, ElementBox box))
		{
			return null;
		}

		TextElement text = (TextElement)view.Design.Get(typing.Path);

		// Tiny letters fill the line to within a fraction of a point of its end
		TextStyle style = TextStyle.Default.WithSize(1);
		string line = new string('i', (int)Math.Clamp(pages[0].Width * 5, 100, 15000));

		try
		{
			(Document document, IReadOnlyDictionary<DocumentElement, ElementPath> paths) = CanvasLayout.Build(view with
			{
				Design = view.Design.With(typing.Path, text with { Runs = [new PlainTextRun { Text = line, Style = style }] }),
			});

			if (typing.FindIn(CanvasLayout.PagesOf(document, DocumentPaginator.Paginate(document, marksElements: true), paths)) is (_, ElementBox widest)
				&& widest.Width > box.Width + 0.01)
			{
				double left = Math.Abs(widest.X - box.X);
				double right = Math.Abs(widest.X + widest.Width - box.X - box.Width);

				return new TypingRoom(widest.X, widest.Width, left < 0.01 ? TextAlignment.Left : right < 0.01 ? TextAlignment.Right : TextAlignment.Center);
			}
		}
		catch (DocumentLayoutException)
		{
			// As it is, then
		}

		return new TypingRoom(box.X, box.Width, null);
	}

	/// <summary>
	/// Finds where the design's elements are on laid out pages.
	/// </summary>
	/// <param name="document">The document laid out.</param>
	/// <param name="laidOut">Its pages.</param>
	/// <param name="paths">The design's elements in it.</param>
	/// <returns>The pages, for the canvas.</returns>
	private static List<CanvasPage> PagesOf(Document document, IReadOnlyList<PageLayout> laidOut, IReadOnlyDictionary<DocumentElement, ElementPath> paths)
	{
		double width = document.Page.Width.Points;
		List<CanvasPage> pages = new List<CanvasPage>(laidOut.Count);
		Dictionary<ElementPath, List<DocumentElement>> copies = new Dictionary<ElementPath, List<DocumentElement>>();

		foreach (PageLayout page in laidOut)
		{
			List<ElementBox> boxes = new List<ElementBox>();
			List<ElementBox> cells = new List<ElementBox>();

			foreach (DrawCommand command in page.Commands)
			{
				// Elements the layout makes itself, such as a cell's padding, aren't in the design
				if (command is ElementMark mark && paths.TryGetValue(mark.Element, out ElementPath? path))
				{
					boxes.Add(new ElementBox(path, mark.X, mark.Y, mark.Width, mark.Height) { Copy = CanvasLayout.CopyOf(copies, path, mark.Element) });
				}
				else if (command is CellMark cell && paths.TryGetValue(cell.Content, out ElementPath? content))
				{
					cells.Add(new ElementBox(content, cell.X, cell.Y, cell.Width, cell.Height));
				}
			}

			pages.Add(new CanvasPage(width, page.Height, CanvasLayout.FillContent(boxes, document.Page, page.Height)) { Cells = cells });
		}

		return pages;
	}

	/// <summary>
	/// Finds which of an element's copies one is, by the object, as they're met on the pages.
	/// </summary>
	/// <param name="copies">The copies met so far.</param>
	/// <param name="path">The element's path in the design.</param>
	/// <param name="element">The copy.</param>
	/// <returns>Which it is, from 0.</returns>
	private static int CopyOf(Dictionary<ElementPath, List<DocumentElement>> copies, ElementPath path, DocumentElement element)
	{
		if (!copies.TryGetValue(path, out List<DocumentElement>? met))
		{
			copies[path] = met = new List<DocumentElement>();
		}

		// Most often the last met, and never searched for long in a list of many items
		int index = met.FindLastIndex(copy => ReferenceEquals(copy, element));

		if (index < 0)
		{
			met.Add(element);
			index = met.Count - 1;
		}

		return index;
	}

	/// <summary>
	/// Gives an empty roll's content room on the canvas. Printed, its page is only its margins, header and footer.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <returns>It, with its content at least <see cref="EmptyRollHeight"/> tall.</returns>
	private static Document WithRoom(Document document)
	{
		return new Document(document.Page, new SizeElement { MinHeight = CanvasLayout.EmptyRollHeight, Content = document.Content })
		{
			Header           = document.Header,
			Footer           = document.Footer,
			DefaultTextStyle = document.DefaultTextStyle,
			Title            = document.Title,
			Author           = document.Author,
			Subject          = document.Subject
		};
	}

	/// <summary>
	/// Makes the content's box fill the space it has on the page, from below the header, or the top margin, to the
	/// footer, or the bottom margin, however little of it its elements take. The content is the document's own
	/// invisible column, so a click or a drop on a page's blank space goes into it, as on an empty document. Only the
	/// canvas sees this; the pages print as laid out.
	/// </summary>
	/// <param name="boxes">The page's boxes, as laid out.</param>
	/// <param name="page">The page's settings.</param>
	/// <param name="height">The page's height, in points.</param>
	/// <returns>The boxes, with the content's filling its space, first so its elements stay innermost.</returns>
	private static List<ElementBox> FillContent(List<ElementBox> boxes, PageSettings page, double height)
	{
		ElementPath content = ElementPath.Root(DesignPart.Content);
		ElementBox? header = boxes.FirstOrDefault(box => box.Path.Equals(ElementPath.Root(DesignPart.Header)));
		ElementBox? footer = boxes.FirstOrDefault(box => box.Path.Equals(ElementPath.Root(DesignPart.Footer)));
		double top = header is null ? page.Margins.Top.Points : header.Y + header.Height;
		double bottom = footer?.Y ?? height - page.Margins.Bottom.Points;

		List<ElementBox> filled = new List<ElementBox>(boxes.Count + 1)
		{
			new ElementBox(content, page.Margins.Left.Points, top, page.ContentWidth.Points, Math.Max(0, bottom - top)),
		};

		filled.AddRange(boxes.Where(box => !box.Path.Equals(content)));

		return filled;
	}
}
