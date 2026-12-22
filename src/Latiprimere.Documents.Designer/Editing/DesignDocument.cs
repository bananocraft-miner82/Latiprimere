using System.Globalization;
using Latiprimere.Documents.Elements;
using Latiprimere.Documents.Layout;
using Latiprimere.Documents.Templates;

namespace Latiprimere.Documents.Designer.Editing;

/// <summary>
/// A document as the designer edits it: a template's parts, its page, and its model's name and culture, which the
/// designer keeps as they were (ADR 0081, D4). Immutable: each edit makes a new one, sharing what didn't change.
/// </summary>
internal sealed record DesignDocument
{
	/// <summary>Gets the page size and margins.</summary>
	public required PageSettings Page { get; init; }

	/// <summary>Gets the content, which flows from page to page.</summary>
	public required DocumentElement Content { get; init; }

	/// <summary>Gets the header, on every page, or <see langword="null"/> for none.</summary>
	public DocumentElement? Header { get; init; }

	/// <summary>Gets the footer, on every page, or <see langword="null"/> for none.</summary>
	public DocumentElement? Footer { get; init; }

	/// <summary>Gets the text style text has unless it says otherwise.</summary>
	public TextStyle DefaultTextStyle { get; init; } = TextStyle.Default;

	/// <summary>Gets the document's title, or <see langword="null"/>.</summary>
	public string? Title { get; init; }

	/// <summary>Gets the document's author, or <see langword="null"/>.</summary>
	public string? Author { get; init; }

	/// <summary>Gets the document's subject, or <see langword="null"/>.</summary>
	public string? Subject { get; init; }

	/// <summary>Gets the name of the model the template is filled from, or <see langword="null"/> for none.</summary>
	public string? ModelName { get; init; }

	/// <summary>Gets the culture the template's values are formatted in.</summary>
	public CultureInfo Culture { get; init; } = CultureInfo.InvariantCulture;

	/// <summary>
	/// Makes a designer's document from a template.
	/// </summary>
	/// <param name="template">The template.</param>
	/// <returns>The document.</returns>
	public static DesignDocument FromTemplate(DocumentTemplate template)
	{
		ArgumentNullException.ThrowIfNull(template);

		return new DesignDocument
		{
			Page = template.Page,
			Content = template.Content,
			Header = template.Header,
			Footer = template.Footer,
			DefaultTextStyle = template.DefaultTextStyle,
			Title = template.Title,
			Author = template.Author,
			Subject = template.Subject,
			ModelName = template.ModelName,
			Culture = template.Culture,
		};
	}

	/// <summary>
	/// Makes a template of the document, as it saves, with its model's name and culture.
	/// </summary>
	/// <returns>The template.</returns>
	/// <exception cref="ArgumentException">An element can't be printed or saved, such as text the standard fonts
	/// lack.</exception>
	public DocumentTemplate ToTemplate()
	{
		Document document = new Document(this.Page, this.Content)
		{
			Header = this.Header,
			Footer = this.Footer,
			DefaultTextStyle = this.DefaultTextStyle,
			Title = this.Title,
			Author = this.Author,
			Subject = this.Subject,
		};

		return DocumentTemplate.FromDocument(document, this.ModelName, this.Culture);
	}

	/// <summary>
	/// Gets the root of a part.
	/// </summary>
	/// <param name="part">The part.</param>
	/// <returns>Its root, or <see langword="null"/> for a header or footer the document hasn't.</returns>
	public DocumentElement? Root(DesignPart part)
	{
		return part switch
		{
			DesignPart.Header => this.Header,
			DesignPart.Footer => this.Footer,
			_                 => this.Content,
		};
	}

	/// <summary>
	/// Gets the element at a path.
	/// </summary>
	/// <param name="path">The path.</param>
	/// <returns>The element.</returns>
	/// <exception cref="ArgumentException">The document has no element at the path.</exception>
	public DocumentElement Get(ElementPath path)
	{
		ArgumentNullException.ThrowIfNull(path);

		DocumentElement root = this.Root(path.Part) ?? throw new ArgumentException("The document has no " + path.Part + ".", nameof(path));

		return ElementTree.Get(root, path.Indexes);
	}

	/// <summary>
	/// Makes a copy of the document with the element at a path replaced.
	/// </summary>
	/// <param name="path">The path.</param>
	/// <param name="element">The new element.</param>
	/// <returns>The new document.</returns>
	/// <exception cref="ArgumentException">The document has no element at the path.</exception>
	public DesignDocument With(ElementPath path, DocumentElement element)
	{
		ArgumentNullException.ThrowIfNull(path);
		ArgumentNullException.ThrowIfNull(element);

		DocumentElement root = this.Root(path.Part) ?? throw new ArgumentException("The document has no " + path.Part + ".", nameof(path));
		DocumentElement replaced = ElementTree.Replace(root, path.Indexes, element);

		return path.Part switch
		{
			DesignPart.Header => this with { Header = replaced },
			DesignPart.Footer => this with { Footer = replaced },
			_                 => this with { Content = replaced },
		};
	}

	/// <summary>
	/// Makes a copy with a part's top element replaced, or the part taken away.
	/// </summary>
	/// <param name="part">The part.</param>
	/// <param name="root">Its new top element; <see langword="null"/> for none, which only the header and the footer
	/// may have.</param>
	/// <returns>The new document.</returns>
	/// <exception cref="ArgumentNullException">The content is given no element.</exception>
	public DesignDocument WithRoot(DesignPart part, DocumentElement? root)
	{
		return part switch
		{
			DesignPart.Header => this with { Header = root },
			DesignPart.Footer => this with { Footer = root },
			_                 => this with { Content = root ?? throw new ArgumentNullException(nameof(root)) },
		};
	}

	/// <summary>
	/// Finds where an element is, by the object, not by its value: two elements alike are two places.
	/// </summary>
	/// <param name="element">The element.</param>
	/// <returns>Its path, or <see langword="null"/> if the document doesn't hold that object.</returns>
	public ElementPath? Find(DocumentElement element)
	{
		ArgumentNullException.ThrowIfNull(element);

		foreach (DesignPart part in new[] { DesignPart.Content, DesignPart.Header, DesignPart.Footer })
		{
			if (this.Root(part) is DocumentElement root && DesignDocument.Find(root, ElementPath.Root(part), element) is ElementPath found)
			{
				return found;
			}
		}

		return null;
	}

	/// <summary>
	/// Gets the text style around an element, which its text is in where it has none of its own: the document's, or that
	/// of a decoration, or of a table's header, around it.
	/// </summary>
	/// <param name="path">Where the element is.</param>
	/// <returns>The style.</returns>
	public TextStyle StyleAround(ElementPath path)
	{
		ArgumentNullException.ThrowIfNull(path);

		TextStyle style = this.DefaultTextStyle;
		DocumentElement element = this.Root(path.Part) ?? throw new ArgumentException("The document has no " + path.Part + ".", nameof(path));

		foreach (int index in path.Indexes)
		{
			style = element switch
			{
				DefaultTextStyleElement styled => styled.Style,
				TableElement { HeaderStyle: TextStyle header } table when ElementTree.Locate(table, index).Section == TableSection.Header => header,
				_                              => style,
			};

			element = ElementTree.Children(element)[index];
		}

		return style;
	}

	/// <summary>
	/// Checks a part's elements as a template's are checked, so a change that can't print is refused when it's made
	/// rather than when the document is saved. Placeholders, repetitions and conditions are allowed.
	/// </summary>
	/// <param name="part">The part.</param>
	/// <exception cref="ArgumentException">An element can't be printed, such as text the standard fonts lack.</exception>
	public void Validate(DesignPart part)
	{
		if (this.Root(part) is DocumentElement root)
		{
			DocumentValidator.ValidateTemplate(root, "document's " + part.ToString().ToLowerInvariant(), this.DefaultTextStyle);
		}
	}

	/// <summary>
	/// Finds an element below another, by the object.
	/// </summary>
	/// <param name="element">The element to search.</param>
	/// <param name="path">Its path.</param>
	/// <param name="wanted">The element to find.</param>
	/// <returns>The wanted element's path, or <see langword="null"/>.</returns>
	private static ElementPath? Find(DocumentElement element, ElementPath path, DocumentElement wanted)
	{
		if (ReferenceEquals(element, wanted))
		{
			return path;
		}

		IReadOnlyList<DocumentElement> children = ElementTree.Children(element);

		for (int index = 0; index < children.Count; index++)
		{
			if (DesignDocument.Find(children[index], path.Child(index), wanted) is ElementPath found)
			{
				return found;
			}
		}

		return null;
	}
}
