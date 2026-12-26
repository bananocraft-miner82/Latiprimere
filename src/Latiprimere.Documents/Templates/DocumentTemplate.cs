using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Latiprimere.Documents.Elements;
using Latiprimere.Documents.Layout;
using Latiprimere.Documents.Resources;

namespace Latiprimere.Documents.Templates;

/// <summary>
/// A document with placeholders, saved as an <c>.lpdt</c> file and filled from a model to build documents (ADR 0079):
/// one layout, built once, and filled with each order, label or invoice.
/// </summary>
/// <remarks>
/// <para>
/// Make one with <see cref="Create"/>, as <see cref="Document.Create"/> makes a document, with
/// <see cref="Placeholder"/>s where values go, and <c>Repeat</c>, <c>When</c> and <c>Unless</c> on elements and table
/// rows. Save it with <see cref="Save"/>; load it with <see cref="Load(Stream)"/>; fill it with <see cref="Build(DocumentModel)"/>.
/// A template is immutable, and can build documents on several threads.
/// </para>
/// <para>
/// A file is a ZIP of <c>manifest.json</c>, <c>document.json</c> and the images in <c>assets/</c>. Loading one never
/// runs code or reads anything outside it, within <see cref="DocumentTemplateLimits"/>, so templates can come from
/// others; nothing in it this release doesn't know is ignored.
/// </para>
/// </remarks>
/// <example>
/// <code>
/// DocumentTemplate&lt;Order&gt; template = DocumentTemplate.Create(OrderModels.Default.Order, PageSettings.For(MediaSize.A4), document =>
/// {
///     document.Content(content =>
///     {
///         content.Text(Placeholder.For("Number"), TextStyle.Default.WithSize(18).Bold());
///         content.Barcode(BarcodeKind.Code128, Placeholder.For("Number"));
///     });
/// });
///
/// template.Save(File.Create("packing-slip.lpdt"));
/// Document slip = DocumentTemplate.Load(File.OpenRead("packing-slip.lpdt"), OrderModels.Default.Order).Build(order);
/// </code>
/// </example>
public class DocumentTemplate
{
	/// <summary>
	/// The version of the file format this release writes, and the latest it reads: 1.
	/// </summary>
	public const int FormatVersion = 1;

	/// <summary>
	/// A template file's extension: <c>.lpdt</c>, for "Latiprimere document template".
	/// </summary>
	public const string FileExtension = ".lpdt";

	/// <summary>
	/// A template file's media type, for web services.
	/// </summary>
	public const string MediaType = "application/vnd.latiprimere.document-template+zip";

	/// <summary>The paths used, listed the first time they're asked for.</summary>
	private readonly Lazy<IReadOnlyList<string>> paths;

	/// <summary>
	/// Initialises a new instance of the <see cref="DocumentTemplate"/> class.
	/// </summary>
	/// <param name="page">The page settings.</param>
	/// <param name="parts">The document.</param>
	/// <param name="modelName">The model's name, or <see langword="null"/>.</param>
	/// <param name="culture">The culture values are formatted in.</param>
	private protected DocumentTemplate(PageSettings page, TemplateParts parts, string? modelName, CultureInfo culture)
	{
		this.Page = page;
		this.Parts = parts;
		this.ModelName = modelName;
		this.Culture = culture;
		this.paths = new Lazy<IReadOnlyList<string>>(() =>
		{
			TemplateChecker lister = new TemplateChecker(null);
			DocumentTemplate.Walk(parts, (element, location) => lister.Check(element, null, false, location));

			return lister.Paths;
		});
	}

	/// <summary>
	/// Gets the page size and margins.
	/// </summary>
	public PageSettings Page { get; }

	/// <summary>
	/// Gets the content, with its placeholders.
	/// </summary>
	public DocumentElement Content
	{
		get
		{
			return this.Parts.Content;
		}
	}

	/// <summary>
	/// Gets the header, or <see langword="null"/>.
	/// </summary>
	public DocumentElement? Header
	{
		get
		{
			return this.Parts.Header;
		}
	}

	/// <summary>
	/// Gets the footer, or <see langword="null"/>.
	/// </summary>
	public DocumentElement? Footer
	{
		get
		{
			return this.Parts.Footer;
		}
	}

	/// <summary>
	/// Gets the style of text that gives none of its own.
	/// </summary>
	public TextStyle DefaultTextStyle
	{
		get
		{
			return this.Parts.DefaultTextStyle;
		}
	}

	/// <summary>
	/// Gets the documents' title, or <see langword="null"/>.
	/// </summary>
	public string? Title
	{
		get
		{
			return this.Parts.Title;
		}
	}

	/// <summary>
	/// Gets the documents' author, or <see langword="null"/>.
	/// </summary>
	public string? Author
	{
		get
		{
			return this.Parts.Author;
		}
	}

	/// <summary>
	/// Gets the documents' subject, or <see langword="null"/>.
	/// </summary>
	public string? Subject
	{
		get
		{
			return this.Parts.Subject;
		}
	}

	/// <summary>
	/// Gets the name of the model the template is for, as its file gives it, or <see langword="null"/> for one made
	/// without a model type.
	/// </summary>
	public string? ModelName { get; }

	/// <summary>
	/// Gets the culture values are formatted in: dates, numbers and money. <see cref="CultureInfo.InvariantCulture"/>
	/// unless given with <see cref="WithCulture"/>.
	/// </summary>
	public CultureInfo Culture { get; }

	/// <summary>
	/// Gets every path the template uses, for its placeholders, repetition and conditions, each once, in the order
	/// first used: what a model must give.
	/// </summary>
	public IReadOnlyList<string> Paths
	{
		get
		{
			return this.paths.Value;
		}
	}

	/// <summary>
	/// Gets the document, as a template holds it.
	/// </summary>
	private protected TemplateParts Parts { get; }

	/// <summary>
	/// Makes a template, filled from untyped data: JSON or a dictionary.
	/// </summary>
	/// <param name="page">The page size and margins.</param>
	/// <param name="build">Describes the document, with placeholders.</param>
	/// <returns>The template.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="page"/> or <paramref name="build"/> is
	/// <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException">Something described is out of range, or a path isn't one.</exception>
	public static DocumentTemplate Create(PageSettings page, Action<DocumentBuilder> build)
	{
		ArgumentNullException.ThrowIfNull(page);
		ArgumentNullException.ThrowIfNull(build);

		return new DocumentTemplate(page, DocumentTemplate.Describe(page, build), null, CultureInfo.InvariantCulture);
	}

	/// <summary>
	/// Makes a template for a model type, its paths checked against the type.
	/// </summary>
	/// <typeparam name="TModel">The model's type.</typeparam>
	/// <param name="model">The model's type, as its <see cref="DocumentModelContext"/> describes it.</param>
	/// <param name="page">The page size and margins.</param>
	/// <param name="build">Describes the document, with placeholders.</param>
	/// <returns>The template.</returns>
	/// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException">Something described is out of range, or a path isn't one.</exception>
	/// <exception cref="DocumentTemplateException">A path isn't in the model, or reaches the wrong kind of value for
	/// where it is used. Every problem is listed.</exception>
	public static DocumentTemplate<TModel> Create<TModel>(DocumentModelType<TModel> model, PageSettings page, Action<DocumentBuilder> build)
	{
		ArgumentNullException.ThrowIfNull(model);
		ArgumentNullException.ThrowIfNull(page);
		ArgumentNullException.ThrowIfNull(build);

		TemplateParts parts = DocumentTemplate.Describe(page, build);
		DocumentTemplate.Bind(parts, model);

		return new DocumentTemplate<TModel>(page, parts, model, CultureInfo.InvariantCulture);
	}

	/// <summary>
	/// Makes a template of a document, to save it: a template of a fixed document, without placeholders.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <returns>The template.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="document"/> is <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException">An element is out of range.</exception>
	public static DocumentTemplate FromDocument(Document document)
	{
		ArgumentNullException.ThrowIfNull(document);

		TemplateParts parts = new TemplateParts(document.Content, document.Header, document.Footer, document.DefaultTextStyle, document.Title, document.Author, document.Subject);
		DocumentTemplate.Check(parts);

		return new DocumentTemplate(document.Page, parts, null, CultureInfo.InvariantCulture);
	}

	/// <summary>
	/// Creates a template of a document, with the model's name and the culture given, as the visual designer saves a
	/// template it has edited (ADR 0081, D6). The model's name isn't checked against a type, as the designer has none.
	/// </summary>
	/// <param name="document">The document, with any placeholders.</param>
	/// <param name="modelName">The model's name, or <see langword="null"/> for none.</param>
	/// <param name="culture">The culture its values are formatted in.</param>
	/// <returns>The template.</returns>
	/// <exception cref="ArgumentException">The document has an element a template can't hold.</exception>
	internal static DocumentTemplate FromDocument(Document document, string? modelName, CultureInfo culture)
	{
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(culture);

		TemplateParts parts = new TemplateParts(document.Content, document.Header, document.Footer, document.DefaultTextStyle, document.Title, document.Author, document.Subject);
		DocumentTemplate.Check(parts);

		return new DocumentTemplate(document.Page, parts, modelName, culture);
	}

	/// <summary>
	/// Loads a template, to fill from untyped data, within the default limits.
	/// </summary>
	/// <param name="stream">The <c>.lpdt</c> file. It isn't disposed.</param>
	/// <returns>The template.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="stream"/> is <see langword="null"/>.</exception>
	/// <exception cref="DocumentTemplateException">The file isn't a template, is beyond a limit, is of a later
	/// version, or holds something out of range.</exception>
	public static DocumentTemplate Load(Stream stream)
	{
		return DocumentTemplate.Load(stream, DocumentTemplateLimits.Default);
	}

	/// <summary>
	/// Loads a template, to fill from untyped data, within limits.
	/// </summary>
	/// <param name="stream">The <c>.lpdt</c> file. It isn't disposed.</param>
	/// <param name="limits">The most the file may hold.</param>
	/// <returns>The template.</returns>
	/// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
	/// <exception cref="DocumentTemplateException">The file isn't a template, is beyond a limit, is of a later
	/// version, or holds something out of range.</exception>
	public static DocumentTemplate Load(Stream stream, DocumentTemplateLimits limits)
	{
		(string? modelName, CultureInfo culture, PageSettings page, TemplateParts parts) = DocumentTemplate.Read(stream, limits);

		return new DocumentTemplate(page, parts, modelName, culture);
	}

	/// <summary>
	/// Loads a template for a model type, within the default limits, its paths checked against the type.
	/// </summary>
	/// <typeparam name="TModel">The model's type.</typeparam>
	/// <param name="stream">The <c>.lpdt</c> file. It isn't disposed.</param>
	/// <param name="model">The model's type, as its <see cref="DocumentModelContext"/> describes it.</param>
	/// <returns>The template.</returns>
	/// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
	/// <exception cref="DocumentTemplateException">The file isn't a template, is beyond a limit, is of a later
	/// version, holds something out of range, or is for another model; or a path isn't in the model, or reaches the
	/// wrong kind of value. Every problem with paths is listed.</exception>
	public static DocumentTemplate<TModel> Load<TModel>(Stream stream, DocumentModelType<TModel> model)
	{
		return DocumentTemplate.Load(stream, model, DocumentTemplateLimits.Default);
	}

	/// <summary>
	/// Loads a template for a model type, within limits, its paths checked against the type.
	/// </summary>
	/// <typeparam name="TModel">The model's type.</typeparam>
	/// <param name="stream">The <c>.lpdt</c> file. It isn't disposed.</param>
	/// <param name="model">The model's type, as its <see cref="DocumentModelContext"/> describes it.</param>
	/// <param name="limits">The most the file may hold.</param>
	/// <returns>The template.</returns>
	/// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
	/// <exception cref="DocumentTemplateException">The file isn't a template, is beyond a limit, is of a later
	/// version, holds something out of range, or is for another model; or a path isn't in the model, or reaches the
	/// wrong kind of value. Every problem with paths is listed.</exception>
	public static DocumentTemplate<TModel> Load<TModel>(Stream stream, DocumentModelType<TModel> model, DocumentTemplateLimits limits)
	{
		ArgumentNullException.ThrowIfNull(model);

		(string? modelName, CultureInfo culture, PageSettings page, TemplateParts parts) = DocumentTemplate.Read(stream, limits);

		if (modelName is not null && modelName != model.Name)
		{
			throw DocumentTemplateException.One(TemplatePackage.Manifest + ": (manifest).model", null, ExceptionMessages.FormatTemplateModelMismatch(modelName, model.Name));
		}

		DocumentTemplate.Bind(parts, model);

		return new DocumentTemplate<TModel>(page, parts, model, culture);
	}

	/// <summary>
	/// Loads a template, to fill from untyped data, within the default limits, without blocking: for a stream that
	/// refuses synchronous reads, such as an ASP.NET Core request's body.
	/// </summary>
	/// <param name="stream">The <c>.lpdt</c> file. It isn't disposed.</param>
	/// <param name="cancellationToken">Stops reading the file.</param>
	/// <returns>The template.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="stream"/> is <see langword="null"/>.</exception>
	/// <exception cref="DocumentTemplateException">The file isn't a template, is beyond a limit, is of a later
	/// version, or holds something out of range.</exception>
	/// <exception cref="OperationCanceledException">Reading was stopped.</exception>
	[SuppressMessage
	(
		"ApiDesign",
		"RS0027:API with optional parameter(s) should have the most parameters amongst its public overloads",
		Justification = "The limits are rarely given, and then with the token, so the short form keeps its default."
	)]
	public static Task<DocumentTemplate> LoadAsync(Stream stream, CancellationToken cancellationToken = default)
	{
		return DocumentTemplate.LoadAsync(stream, DocumentTemplateLimits.Default, cancellationToken);
	}

	/// <summary>
	/// Loads a template, to fill from untyped data, within limits, without blocking: for a stream that refuses
	/// synchronous reads, such as an ASP.NET Core request's body.
	/// </summary>
	/// <param name="stream">The <c>.lpdt</c> file. It isn't disposed.</param>
	/// <param name="limits">The most the file may hold.</param>
	/// <param name="cancellationToken">Stops reading the file.</param>
	/// <returns>The template.</returns>
	/// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
	/// <exception cref="DocumentTemplateException">The file isn't a template, is beyond a limit, is of a later
	/// version, or holds something out of range.</exception>
	/// <exception cref="OperationCanceledException">Reading was stopped.</exception>
	public static Task<DocumentTemplate> LoadAsync(Stream stream, DocumentTemplateLimits limits, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(stream);
		ArgumentNullException.ThrowIfNull(limits);

		return core();

		async Task<DocumentTemplate> core()
		{
			using MemoryStream copy = await TemplatePackage.CopyAsync(stream, limits, cancellationToken).ConfigureAwait(false);

			return DocumentTemplate.Load(copy, limits);
		}
	}

	/// <summary>
	/// Loads a template for a model type, within the default limits, its paths checked against the type, without
	/// blocking: for a stream that refuses synchronous reads, such as an ASP.NET Core request's body.
	/// </summary>
	/// <typeparam name="TModel">The model's type.</typeparam>
	/// <param name="stream">The <c>.lpdt</c> file. It isn't disposed.</param>
	/// <param name="model">The model's type, as its <see cref="DocumentModelContext"/> describes it.</param>
	/// <param name="cancellationToken">Stops reading the file.</param>
	/// <returns>The template.</returns>
	/// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
	/// <exception cref="DocumentTemplateException">The file isn't a template, is beyond a limit, is of a later
	/// version, holds something out of range, or is for another model; or a path isn't in the model, or reaches the
	/// wrong kind of value. Every problem with paths is listed.</exception>
	/// <exception cref="OperationCanceledException">Reading was stopped.</exception>
	[SuppressMessage
	(
		"ApiDesign",
		"RS0026:Do not add multiple public overloads with optional parameters",
		Justification = "The model's overload matches the untyped one, the model's type telling the two apart."
	)]
	public static Task<DocumentTemplate<TModel>> LoadAsync<TModel>(Stream stream, DocumentModelType<TModel> model, CancellationToken cancellationToken = default)
	{
		return DocumentTemplate.LoadAsync(stream, model, DocumentTemplateLimits.Default, cancellationToken);
	}

	/// <summary>
	/// Loads a template for a model type, within limits, its paths checked against the type, without blocking: for a
	/// stream that refuses synchronous reads, such as an ASP.NET Core request's body.
	/// </summary>
	/// <typeparam name="TModel">The model's type.</typeparam>
	/// <param name="stream">The <c>.lpdt</c> file. It isn't disposed.</param>
	/// <param name="model">The model's type, as its <see cref="DocumentModelContext"/> describes it.</param>
	/// <param name="limits">The most the file may hold.</param>
	/// <param name="cancellationToken">Stops reading the file.</param>
	/// <returns>The template.</returns>
	/// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
	/// <exception cref="DocumentTemplateException">The file isn't a template, is beyond a limit, is of a later
	/// version, holds something out of range, or is for another model; or a path isn't in the model, or reaches the
	/// wrong kind of value. Every problem with paths is listed.</exception>
	/// <exception cref="OperationCanceledException">Reading was stopped.</exception>
	public static Task<DocumentTemplate<TModel>> LoadAsync<TModel>(Stream stream, DocumentModelType<TModel> model, DocumentTemplateLimits limits, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(stream);
		ArgumentNullException.ThrowIfNull(model);
		ArgumentNullException.ThrowIfNull(limits);

		return core();

		async Task<DocumentTemplate<TModel>> core()
		{
			using MemoryStream copy = await TemplatePackage.CopyAsync(stream, limits, cancellationToken).ConfigureAwait(false);

			return DocumentTemplate.Load(copy, model, limits);
		}
	}

	/// <summary>
	/// Gives the template with another culture for formatting values.
	/// </summary>
	/// <param name="culture">The culture.</param>
	/// <returns>The template.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="culture"/> is <see langword="null"/>.</exception>
	public DocumentTemplate WithCulture(CultureInfo culture)
	{
		ArgumentNullException.ThrowIfNull(culture);

		return this.WithCultureCore(culture);
	}

	/// <summary>
	/// Gives the template naming another model, or none, as a template designed without the model's type is saved
	/// (ADR 0081, D11). Loading the template with a model type then checks that it names that model.
	/// </summary>
	/// <param name="modelName">The model's name, as <see cref="DocumentModelType.Name"/> gives it, or
	/// <see langword="null"/> for none.</param>
	/// <returns>The template, which is untyped: a typed template's model is its type's, so naming another can't keep
	/// the type.</returns>
	/// <exception cref="ArgumentException"><paramref name="modelName"/> is empty or white space.</exception>
	public DocumentTemplate WithModelName(string? modelName)
	{
		if (modelName is not null)
		{
			ArgumentException.ThrowIfNullOrWhiteSpace(modelName);
		}

		return new DocumentTemplate(this.Page, this.Parts, modelName, this.Culture);
	}

	/// <summary>
	/// Builds a document, filling the placeholders from a model, in the template's culture.
	/// </summary>
	/// <param name="model">The model.</param>
	/// <returns>The document, its elements checked.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="model"/> is <see langword="null"/>.</exception>
	/// <exception cref="DocumentTemplateException">An untyped model lacks a path, or a path reaches the wrong kind of
	/// value, or a format doesn't fit its value, or filling it makes more than
	/// <see cref="DocumentTemplateLimits.MaxBuildElements"/> elements.</exception>
	/// <exception cref="ArgumentException">A value can't be printed where it goes, such as a character no font has,
	/// or a barcode's data its symbology can't take.</exception>
	public Document Build(DocumentModel model)
	{
		ArgumentNullException.ThrowIfNull(model);

		return this.Build(model, null);
	}

	/// <summary>
	/// Builds a document, saying which of the template's elements each filled one came from, as the visual
	/// designer's filled view needs to choose an element by a click (ADR 0081, D10).
	/// </summary>
	/// <param name="model">The model.</param>
	/// <param name="filled">Told of each filled element and the template's element it came from, or
	/// <see langword="null"/>.</param>
	/// <returns>The document, its elements checked.</returns>
	internal Document Build(DocumentModel model, Action<DocumentElement, DocumentElement>? filled)
	{
		ArgumentNullException.ThrowIfNull(model);

		TemplateFiller filler = new TemplateFiller(this.Culture, this.Parts.MaxBuildElements) { Filled = filled };
		TemplateScope scope = new TemplateScope(model.Root, model.Root, null);
		TemplateParts parts = this.Parts;

		Document document = new Document(this.Page, filler.FillSingle(parts.Content, scope, "content"))
		{
			Header = parts.Header is null ? null : filler.FillSingle(parts.Header, scope, "header"),
			Footer = parts.Footer is null ? null : filler.FillSingle(parts.Footer, scope, "footer"),
			DefaultTextStyle = parts.DefaultTextStyle,
			Title = parts.Title,
			Author = parts.Author,
			Subject = parts.Subject,
		};

		document.Validate();

		return document;
	}

	/// <summary>
	/// Saves the template as an <c>.lpdt</c> file: the same bytes each time.
	/// </summary>
	/// <param name="output">Where it goes. It isn't disposed.</param>
	/// <exception cref="ArgumentNullException"><paramref name="output"/> is <see langword="null"/>.</exception>
	/// <exception cref="InvalidOperationException">Two different font families have the same name, which a template
	/// can't tell apart, as it names a family by its name.</exception>
	public void Save(Stream output)
	{
		ArgumentNullException.ThrowIfNull(output);

		TemplatePackage.Write(this, output);
	}

	/// <summary>
	/// Gives the template with another culture, of its own type.
	/// </summary>
	/// <param name="culture">The culture.</param>
	/// <returns>The template.</returns>
	private protected virtual DocumentTemplate WithCultureCore(CultureInfo culture)
	{
		return new DocumentTemplate(this.Page, this.Parts, this.ModelName, culture);
	}

	/// <summary>
	/// Makes a template's document with a builder, and checks it.
	/// </summary>
	private static TemplateParts Describe(PageSettings page, Action<DocumentBuilder> build)
	{
		DocumentBuilder builder = new DocumentBuilder();
		build(builder);
		Document document = builder.Build(page);
		TemplateParts parts = new TemplateParts(document.Content, document.Header, document.Footer, document.DefaultTextStyle, document.Title, document.Author, document.Subject);
		DocumentTemplate.Check(parts);

		return parts;
	}

	/// <summary>
	/// Checks a template's elements, as a document's are, placeholders allowed.
	/// </summary>
	/// <exception cref="ArgumentException">Something is missing or out of range.</exception>
	private static void Check(TemplateParts parts)
	{
		if (parts.DefaultTextStyle is null)
		{
			throw new ArgumentException(ExceptionMessages.FormatElementMissing("document's default text style"), nameof(parts));
		}

		DocumentValidator.ValidateTemplate(parts.Content, "document's content", parts.DefaultTextStyle);

		if (parts.Header is not null)
		{
			DocumentValidator.ValidateTemplate(parts.Header, "document's header", parts.DefaultTextStyle);
		}

		if (parts.Footer is not null)
		{
			DocumentValidator.ValidateTemplate(parts.Footer, "document's footer", parts.DefaultTextStyle);
		}
	}

	/// <summary>
	/// Lists the paths that don't fit a model, as loading the template with it would, for the visual designer to show
	/// (ADR 0081, D9).
	/// </summary>
	/// <param name="model">The model.</param>
	/// <returns>The problems; none when every path fits.</returns>
	internal IReadOnlyList<DocumentTemplateProblem> ProblemsWith(DocumentModelType model)
	{
		ArgumentNullException.ThrowIfNull(model);

		TemplateChecker checker = new TemplateChecker(model);
		DocumentTemplate.Walk(this.Parts, (element, location) => checker.Check(element, model, false, location));

		return checker.Problems;
	}

	/// <summary>
	/// Checks every path against a model type.
	/// </summary>
	/// <exception cref="DocumentTemplateException">Paths don't fit. Every problem is listed.</exception>
	private static void Bind(TemplateParts parts, DocumentModelType model)
	{
		TemplateChecker checker = new TemplateChecker(model);
		DocumentTemplate.Walk(parts, (element, location) => checker.Check(element, model, false, location));

		if (checker.Problems.Count > 0)
		{
			throw new DocumentTemplateException(checker.Problems, null);
		}
	}

	/// <summary>
	/// Reads a template's file, and checks its elements.
	/// </summary>
	private static (string? ModelName, CultureInfo Culture, PageSettings Page, TemplateParts Parts) Read(Stream stream, DocumentTemplateLimits limits)
	{
		ArgumentNullException.ThrowIfNull(stream);
		ArgumentNullException.ThrowIfNull(limits);

		using MemoryStream copy = TemplatePackage.Copy(stream, limits);
		string? modelName;
		CultureInfo culture;
		PageSettings page;
		TemplateParts parts;

		// The reader reports each problem where it is; a value whose own checks it doesn't yet turn into one is still
		// reported as a problem with the file, as Load promises, never as the value's own exception. The JSON reader's own
		// for text that isn't UTF-8 is an InvalidOperationException
		try
		{
			(modelName, culture, page, parts) = TemplatePackage.Read(copy, limits);
		}
		catch (Exception exception) when (exception is ArgumentException or FormatException or OverflowException or InvalidOperationException)
		{
			throw DocumentTemplateException.One("(file)", null, exception.Message, exception);
		}

		try
		{
			DocumentTemplate.Check(parts);
		}
		catch (ArgumentException exception)
		{
			throw DocumentTemplateException.One(TemplateJsonReader.File, null, exception.Message, exception);
		}

		// Kept with the document, so Build honours the limit the file was loaded with
		return (modelName, culture, page, parts with { MaxBuildElements = limits.MaxBuildElements });
	}

	/// <summary>
	/// Goes through the header, content and footer.
	/// </summary>
	private static void Walk(TemplateParts parts, Action<DocumentElement, string> visit)
	{
		if (parts.Header is not null)
		{
			visit(parts.Header, "header");
		}

		visit(parts.Content, "content");

		if (parts.Footer is not null)
		{
			visit(parts.Footer, "footer");
		}
	}
}
