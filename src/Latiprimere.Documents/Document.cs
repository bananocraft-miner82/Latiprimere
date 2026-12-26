using Latiprimere.Documents.Elements;
using Latiprimere.Documents.Layout;

namespace Latiprimere.Documents;

/// <summary>
/// A document: pages of one size, with content that flows from one to the next, and a header and footer on each,
/// laid out once and written as PDF to print, preview or save (ADR 0078, D1 and D9).
/// </summary>
/// <remarks>
/// <para>
/// Make one with <see cref="Create"/>, whose builder describes the content, or from elements directly. A document is
/// immutable: it is laid out the first time it is needed, and can then be written any number of times, from several
/// threads.
/// </para>
/// <para>
/// The text is in PDF's standard fonts, which every PDF reader and printer has, so nothing is embedded. They hold the
/// characters of Western European languages, Windows-1252's.
/// </para>
/// </remarks>
/// <example>
/// <code>
/// Document slip = Document.Create(PageSettings.ForPrinter(capabilities, MediaSize.A4), document =>
/// {
///     document.Header(header => header.Text("Packing slip", TextStyle.Default.WithSize(18).Bold()));
///     document.Content(content =>
///     {
///         content.Text($"Order {order.Number}");
///         content.Spacing(Length.FromMillimeters(4));
///         content.Text(order.Notes);
///     });
///     document.Footer(footer => footer.AlignCenter().PageNumber("Page {0} of {1}"));
/// });
///
/// IPrintJob job = await printer.SubmitAsync(slip.ToPrintContent(), PrintOptions.Default);
/// </code>
/// </example>
public sealed class Document
{
	/// <summary>
	/// The most pages a document may have: 10,000, so content added in a loop without end can't fill memory.
	/// </summary>
	public const int MaxPages = 10_000;

	/// <summary>The document's pages, laid out the first time they're needed.</summary>
	private readonly Lazy<IReadOnlyList<PageLayout>> pages;

	/// <summary>
	/// Initialises a new instance of the <see cref="Document"/> class from elements.
	/// </summary>
	/// <param name="page">The page size and margins.</param>
	/// <param name="content">The content, which flows from page to page: usually a <see cref="PanelElement"/> stacked vertically.</param>
	/// <exception cref="ArgumentNullException"><paramref name="page"/> or <paramref name="content"/> is
	/// <see langword="null"/>.</exception>
	public Document(PageSettings page, DocumentElement content)
	{
		ArgumentNullException.ThrowIfNull(page);
		ArgumentNullException.ThrowIfNull(content);

		this.Page = page;
		this.Content = content;
		this.pages = new Lazy<IReadOnlyList<PageLayout>>(this.LayOut);
	}

	/// <summary>
	/// Gets the page size and margins, the same for every page.
	/// </summary>
	public PageSettings Page { get; }

	/// <summary>
	/// Gets the content, which flows from page to page between the header and footer.
	/// </summary>
	public DocumentElement Content { get; }

	/// <summary>
	/// Gets the header, at the top of every page inside the margins, or <see langword="null"/> for none. It isn't
	/// split; text in it is cut at its last whole line rather than run on.
	/// </summary>
	public DocumentElement? Header { get; init; }

	/// <summary>
	/// Gets the footer, at the bottom of every page inside the margins, or <see langword="null"/> for none.
	/// </summary>
	public DocumentElement? Footer { get; init; }

	/// <summary>
	/// Gets the style of text that gives none of its own: <see cref="TextStyle.Default"/> unless given.
	/// </summary>
	public TextStyle DefaultTextStyle { get; init; } = TextStyle.Default;

	/// <summary>
	/// Gets the document's title, in the PDF's information, which readers show, or <see langword="null"/>.
	/// </summary>
	public string? Title { get; init; }

	/// <summary>
	/// Gets the document's author, in the PDF's information, or <see langword="null"/>.
	/// </summary>
	public string? Author { get; init; }

	/// <summary>
	/// Gets the document's subject, in the PDF's information, or <see langword="null"/>.
	/// </summary>
	public string? Subject { get; init; }

	/// <summary>
	/// Gets the document's pages, laid out.
	/// </summary>
	internal IReadOnlyList<PageLayout> Pages
	{
		get
		{
			return this.pages.Value;
		}
	}

	/// <summary>
	/// Makes a document, describing its header, content and footer with a builder.
	/// </summary>
	/// <param name="page">The page size and margins: <see cref="PageSettings.ForPrinter"/> for a printer's paper.</param>
	/// <param name="build">Describes the document.</param>
	/// <returns>The document, its elements checked.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="page"/> or <paramref name="build"/> is
	/// <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException">Something described is out of range, or text holds a character its font
	/// can't print and its style gives no <see cref="TextStyle.MissingCharacter"/>.</exception>
	public static Document Create(PageSettings page, Action<DocumentBuilder> build)
	{
		ArgumentNullException.ThrowIfNull(page);
		ArgumentNullException.ThrowIfNull(build);

		DocumentBuilder builder = new DocumentBuilder();
		build(builder);
		Document document = builder.Build(page);
		document.Validate();

		return document;
	}

	/// <summary>
	/// Gets the paper to print the document on: its page's or, for a roll, paper as wide as the roll and as long as the
	/// longest page, which lays the document out, if it hasn't been.
	/// </summary>
	/// <remarks>
	/// <see cref="DocumentPrinting.PrintAsync(IPrinter, Document, PrintOptions?, CancellationToken)"/> asks for it. Give it as
	/// <see cref="PrintOptions.MediaSize"/> when submitting the PDF yourself.
	/// </remarks>
	/// <returns>The paper.</returns>
	/// <exception cref="ArgumentException">An element is out of range, or text can't be printed.</exception>
	/// <exception cref="DocumentLayoutException">It is a roll, and its pages can't be laid out.</exception>
	public MediaSize GetPaper()
	{
		return this.Page.IsRoll
			? MediaSize.Custom(this.Page.Size.WidthMillimeters, Length.FromPoints(this.Pages.Max(page => page.Height)).Millimeters)
			: this.Page.Size;
	}

	/// <summary>
	/// Lays the document out, if it hasn't been, and counts its pages.
	/// </summary>
	/// <returns>How many pages it has.</returns>
	/// <exception cref="ArgumentException">An element is out of range, or text can't be printed.</exception>
	/// <exception cref="DocumentLayoutException">Something can't be placed on any page, or there would be more than
	/// <see cref="MaxPages"/> pages, or laying it out would take too much work, such as a header of thousands of
	/// elements on every page.</exception>
	public int CountPages()
	{
		return this.Pages.Count;
	}

	/// <summary>
	/// Writes the document as PDF, to a file or an e-mail's attachment, synchronously. The stream needn't seek, and is
	/// left open. For a stream that refuses synchronous writes, such as an ASP.NET Core response's body, use
	/// <see cref="WritePdfAsync"/>.
	/// </summary>
	/// <param name="output">Where the PDF goes.</param>
	/// <exception cref="ArgumentNullException"><paramref name="output"/> is <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException">An element is out of range, or text can't be printed.</exception>
	/// <exception cref="DocumentLayoutException">Something can't be placed on any page, or there would be more than
	/// <see cref="MaxPages"/> pages, or laying it out would take too much work, such as a header of thousands of
	/// elements on every page.</exception>
	public void WritePdf(Stream output)
	{
		ArgumentNullException.ThrowIfNull(output);

		DocumentRenderer.Write(this, this.Pages, output);
	}

	/// <summary>
	/// Writes the document as PDF without blocking on the stream: for one that refuses synchronous writes, such as an
	/// ASP.NET Core response's body. The document is laid out and written in memory, then copied to the stream, which
	/// needn't seek, and is left open.
	/// </summary>
	/// <param name="output">Where the PDF goes.</param>
	/// <param name="cancellationToken">Stops the copy.</param>
	/// <returns>When the PDF has been written.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="output"/> is <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException">An element is out of range, or text can't be printed.</exception>
	/// <exception cref="DocumentLayoutException">Something can't be placed on any page, or there would be more than
	/// <see cref="MaxPages"/> pages, or laying it out would take too much work, such as a header of thousands of
	/// elements on every page.</exception>
	/// <exception cref="OperationCanceledException">The copy was stopped.</exception>
	public Task WritePdfAsync(Stream output, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(output);

		return core();

		async Task core()
		{
			cancellationToken.ThrowIfCancellationRequested();

			byte[] pdf = this.ToPdf();

			await output.WriteAsync(pdf, cancellationToken).ConfigureAwait(false);
		}
	}

	/// <summary>
	/// Gives the document as PDF.
	/// </summary>
	/// <returns>The PDF's bytes.</returns>
	/// <exception cref="ArgumentException">An element is out of range, or text can't be printed.</exception>
	/// <exception cref="DocumentLayoutException">Something can't be placed on any page, or there would be more than
	/// <see cref="MaxPages"/> pages, or laying it out would take too much work, such as a header of thousands of
	/// elements on every page.</exception>
	public byte[] ToPdf()
	{
		using MemoryStream output = new MemoryStream();
		this.WritePdf(output);

		return output.ToArray();
	}

	/// <summary>
	/// Gives the document to print, as PDF, over a stream that can seek, so a busy printer can be sent it again.
	/// </summary>
	/// <returns>The content.</returns>
	/// <exception cref="ArgumentException">An element is out of range, or text can't be printed.</exception>
	/// <exception cref="DocumentLayoutException">Something can't be placed on any page, or there would be more than
	/// <see cref="MaxPages"/> pages, or laying it out would take too much work, such as a header of thousands of
	/// elements on every page.</exception>
	public PrintContent ToPrintContent()
	{
		return PrintContent.FromPdf(new MemoryStream(this.ToPdf(), writable: false));
	}

	/// <summary>
	/// Checks the document's elements.
	/// </summary>
	/// <exception cref="ArgumentException">Something is missing or out of range, or text can't be printed.</exception>
	internal void Validate()
	{
		if (this.DefaultTextStyle is null)
		{
			throw new ArgumentException(Resources.ExceptionMessages.FormatElementMissing("document's default text style"), nameof(this.DefaultTextStyle));
		}

		DocumentValidator.Validate(this.Content, "document's content", this.DefaultTextStyle);

		if (this.Header is not null)
		{
			DocumentValidator.Validate(this.Header, "document's header", this.DefaultTextStyle);
		}

		if (this.Footer is not null)
		{
			DocumentValidator.Validate(this.Footer, "document's footer", this.DefaultTextStyle);
		}
	}

	/// <summary>
	/// Checks the document and lays it out.
	/// </summary>
	/// <returns>Its pages.</returns>
	private IReadOnlyList<PageLayout> LayOut()
	{
		this.Validate();

		return DocumentPaginator.Paginate(this);
	}
}
