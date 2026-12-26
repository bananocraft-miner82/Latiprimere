using Latiprimere.Documents.Designer.Editing;
using Latiprimere.Documents.Designer.Models;
using Latiprimere.Documents.Elements;
using Latiprimere.Documents.Templates;

namespace Latiprimere.Documents.Designer.Canvas;

/// <summary>
/// Makes the document the canvas shows filled (ADR 0081, D10): the template built with the model's data, as it will
/// print, with each element it made traced to the template's element it came from, so a click still chooses it.
/// </summary>
internal static class FilledView
{
	/// <summary>
	/// Builds the design with its model's data.
	/// </summary>
	/// <param name="design">The design.</param>
	/// <param name="model">The model, with its sample data or values made up.</param>
	/// <returns>The document, and the design's path of each element in it, by the element object.</returns>
	/// <exception cref="DocumentTemplateException">The data doesn't fit the template.</exception>
	/// <exception cref="ArgumentException">A value can't be printed where it goes.</exception>
	public static (Document Document, IReadOnlyDictionary<DocumentElement, ElementPath> Paths) Build(DesignDocument design, DesignModel model)
	{
		ArgumentNullException.ThrowIfNull(design);
		ArgumentNullException.ThrowIfNull(model);

		// The design's elements by the object, as the template is made of them, then each filled one by its origin
		Dictionary<DocumentElement, ElementPath> origins = new Dictionary<DocumentElement, ElementPath>(ReferenceEqualityComparer.Instance);

		foreach (DesignPart part in new[] { DesignPart.Header, DesignPart.Content, DesignPart.Footer })
		{
			if (design.Root(part) is DocumentElement root)
			{
				FilledView.Note(root, ElementPath.Root(part), origins);
			}
		}

		Dictionary<DocumentElement, ElementPath> paths = new Dictionary<DocumentElement, ElementPath>(ReferenceEqualityComparer.Instance);
		// Dates and times as such, as an application's own objects have them, so a placeholder's format is seen
		IReadOnlyDictionary<string, object?> data = SampleData.Typed(model);

		Document document = design.ToTemplate().Build(DocumentModel.FromDictionary(data), (filled, from) =>
		{
			if (origins.TryGetValue(from, out ElementPath? path))
			{
				paths.TryAdd(filled, path);
			}
		});

		return (document, paths);
	}

	/// <summary>
	/// Notes the path of an element and what it holds.
	/// </summary>
	/// <param name="element">The element.</param>
	/// <param name="path">Its path.</param>
	/// <param name="origins">Where each goes.</param>
	private static void Note(DocumentElement element, ElementPath path, Dictionary<DocumentElement, ElementPath> origins)
	{
		// An element the design holds twice is the first place it's in
		origins.TryAdd(element, path);
		IReadOnlyList<DocumentElement> children = ElementTree.Children(element);

		for (int index = 0; index < children.Count; index++)
		{
			FilledView.Note(children[index], path.Child(index), origins);
		}
	}
}
