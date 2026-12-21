namespace Latiprimere.Documents;

/// <summary>
/// Describes a document for <see cref="Document.Create"/>: its header, content and footer, each elements stacked
/// vertically, its default text style and its information.
/// </summary>
public sealed class DocumentBuilder
{
	/// <summary>The header's elements.</summary>
	private readonly VerticalStackBuilder header = new VerticalStackBuilder();

	/// <summary>The content's elements.</summary>
	private readonly VerticalStackBuilder content = new VerticalStackBuilder();

	/// <summary>The footer's elements.</summary>
	private readonly VerticalStackBuilder footer = new VerticalStackBuilder();

	/// <summary>The default text style.</summary>
	private TextStyle defaultTextStyle = TextStyle.Default;

	/// <summary>The information.</summary>
	private string? title;
	private string? author;
	private string? subject;

	/// <summary>
	/// Initialises a new instance of the <see cref="DocumentBuilder"/> class.
	/// </summary>
	internal DocumentBuilder()
	{
	}

	/// <summary>
	/// Describes the header, at the top of every page. Called again, it adds to it.
	/// </summary>
	/// <param name="build">Adds the header's elements, one under another.</param>
	/// <exception cref="ArgumentNullException"><paramref name="build"/> is <see langword="null"/>.</exception>
	public void Header(Action<VerticalStackBuilder> build)
	{
		ArgumentNullException.ThrowIfNull(build);
		build(this.header);
	}

	/// <summary>
	/// Describes the content, which flows from page to page. Called again, it adds to it.
	/// </summary>
	/// <param name="build">Adds the content's elements, one under another.</param>
	/// <exception cref="ArgumentNullException"><paramref name="build"/> is <see langword="null"/>.</exception>
	public void Content(Action<VerticalStackBuilder> build)
	{
		ArgumentNullException.ThrowIfNull(build);
		build(this.content);
	}

	/// <summary>
	/// Describes the footer, at the bottom of every page. Called again, it adds to it.
	/// </summary>
	/// <param name="build">Adds the footer's elements, one under another.</param>
	/// <exception cref="ArgumentNullException"><paramref name="build"/> is <see langword="null"/>.</exception>
	public void Footer(Action<VerticalStackBuilder> build)
	{
		ArgumentNullException.ThrowIfNull(build);
		build(this.footer);
	}

	/// <summary>
	/// Sets the style of text that gives none of its own.
	/// </summary>
	/// <param name="style">The style.</param>
	/// <exception cref="ArgumentNullException"><paramref name="style"/> is <see langword="null"/>.</exception>
	public void DefaultTextStyle(TextStyle style)
	{
		ArgumentNullException.ThrowIfNull(style);
		this.defaultTextStyle = style;
	}

	/// <summary>
	/// Sets the document's title, author and subject, in the PDF's information.
	/// </summary>
	/// <param name="title">The title, or <see langword="null"/>.</param>
	/// <param name="author">The author, or <see langword="null"/>.</param>
	/// <param name="subject">The subject, or <see langword="null"/>.</param>
	public void Information(string? title = null, string? author = null, string? subject = null)
	{
		this.title = title;
		this.author = author;
		this.subject = subject;
	}

	/// <summary>
	/// Makes the document described.
	/// </summary>
	/// <param name="page">The page settings.</param>
	/// <returns>The document.</returns>
	internal Document Build(PageSettings page)
	{
		return new Document(page, this.content.Build())
		{
			Header = this.header.IsEmpty ? null : this.header.Build(),
			Footer = this.footer.IsEmpty ? null : this.footer.Build(),
			DefaultTextStyle = this.defaultTextStyle,
			Title = this.title,
			Author = this.author,
			Subject = this.subject,
		};
	}
}
