using System.Globalization;

namespace Latiprimere.Documents.Templates;

/// <summary>
/// A template for a model type, its paths checked against the type when it was made or loaded, so filling it never
/// fails for a reason that could have been found then (ADR 0079, T1 and T4).
/// </summary>
/// <typeparam name="TModel">The model's type.</typeparam>
public sealed class DocumentTemplate<TModel> : DocumentTemplate
{
	/// <summary>
	/// Initialises a new instance of the <see cref="DocumentTemplate{TModel}"/> class.
	/// </summary>
	/// <param name="page">The page settings.</param>
	/// <param name="parts">The document, its paths checked.</param>
	/// <param name="model">The model's type.</param>
	/// <param name="culture">The culture values are formatted in.</param>
	internal DocumentTemplate(PageSettings page, TemplateParts parts, DocumentModelType<TModel> model, CultureInfo culture)
		: base(page, parts, model.Name, culture)
	{
		this.Model = model;
	}

	/// <summary>
	/// Gets the model's type.
	/// </summary>
	public DocumentModelType<TModel> Model { get; }

	/// <summary>
	/// Gives the template with another culture for formatting values.
	/// </summary>
	/// <param name="culture">The culture.</param>
	/// <returns>The template.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="culture"/> is <see langword="null"/>.</exception>
	public new DocumentTemplate<TModel> WithCulture(CultureInfo culture)
	{
		return (DocumentTemplate<TModel>)base.WithCulture(culture);
	}

	/// <summary>
	/// Builds a document, filling the placeholders from a model, in the template's culture.
	/// </summary>
	/// <param name="model">The model.</param>
	/// <returns>The document, its elements checked.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="model"/> is <see langword="null"/>.</exception>
	/// <exception cref="DocumentTemplateException">A format doesn't fit its value, or filling it makes more than
	/// <see cref="DocumentTemplateLimits.MaxBuildElements"/> elements.</exception>
	/// <exception cref="ArgumentException">A value can't be printed where it goes, such as a character no font has,
	/// or a barcode's data its symbology can't take.</exception>
	public Document Build(TModel model)
	{
		return this.Build(DocumentModel.From(model, this.Model));
	}

	/// <inheritdoc/>
	private protected override DocumentTemplate WithCultureCore(CultureInfo culture)
	{
		return new DocumentTemplate<TModel>(this.Page, this.Parts, this.Model, culture);
	}
}
