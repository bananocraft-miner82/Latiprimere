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

		DesignDocument design = view.Design;

		(Document document, IReadOnlyDictionary<DocumentElement, ElementPath> paths) = view switch
		{
			{ Filled: true, Model: DesignModel model } => FilledView.Build(design, model),
			{ Model: DesignModel model }               => DesignView.Build(design, TemplateProblems.Of(design, model)),
			_                                          => DesignView.Build(design),
		};

		IReadOnlyList<PageLayout> laidOut = DocumentPaginator.Paginate(document, marksElements: true);
		double width = document.Page.Width.Points;
		double height = document.Page.Height.Points;
		List<CanvasPage> pages = new List<CanvasPage>(laidOut.Count);

		foreach (PageLayout page in laidOut)
		{
			List<ElementBox> boxes = new List<ElementBox>();

			foreach (DrawCommand command in page.Commands)
			{
				// Elements the layout makes itself, such as a cell's padding, aren't in the design
				if (command is ElementMark mark && paths.TryGetValue(mark.Element, out ElementPath? path))
				{
					boxes.Add(new ElementBox(path, mark.X, mark.Y, mark.Width, mark.Height));
				}
			}

			pages.Add(new CanvasPage(width, height, boxes));
		}

		using MemoryStream pdf = new MemoryStream();
		DocumentRenderer.Write(document, laidOut, pdf);

		return new CanvasLayout(pages, pdf.ToArray());
	}
}
