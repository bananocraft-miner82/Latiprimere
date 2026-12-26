using Latiprimere.Documents.Templates;

namespace Latiprimere.Documents;

/// <summary>
/// Prints a document, or a template filled from a model, in one call (ADR 0078's amendment of 2026-12-21).
/// </summary>
/// <remarks>
/// Overloads are used rather than optional parameters, so that more can be added later without breaking compiled
/// callers (RS0026 and RS0027 of the public API analyzer).
/// </remarks>
public static class DocumentPrinting
{
	/// <summary>
	/// Prints a document on its page's paper, with the printer's defaults for the rest.
	/// </summary>
	/// <param name="printer">The printer.</param>
	/// <param name="document">The document.</param>
	/// <returns>The job.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="printer"/> or <paramref name="document"/> is
	/// <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException">An element is out of range, or text can't be printed.</exception>
	/// <exception cref="DocumentLayoutException">Something can't be placed on any page, or there would be more than
	/// <see cref="Document.MaxPages"/> pages.</exception>
	public static Task<IPrintJob> PrintAsync(this IPrinter printer, Document document)
	{
		return printer.PrintAsync(document, PrintOptions.Default, CancellationToken.None);
	}

	/// <summary>
	/// Prints a document, on its page's paper unless the options give another.
	/// </summary>
	/// <param name="printer">The printer.</param>
	/// <param name="document">The document.</param>
	/// <param name="options">How to print it, such as <see cref="PrintOptions.Default"/>.</param>
	/// <param name="cancellationToken">Stops waiting for the printer to take the job.</param>
	/// <returns>The job.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="printer"/>, <paramref name="document"/> or
	/// <paramref name="options"/> is <see langword="null"/>.</exception>
	/// <exception cref="ArgumentException">An element is out of range, or text can't be printed.</exception>
	/// <exception cref="DocumentLayoutException">Something can't be placed on any page, or there would be more than
	/// <see cref="Document.MaxPages"/> pages.</exception>
	public static Task<IPrintJob> PrintAsync(this IPrinter printer, Document document, PrintOptions options, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(printer);
		ArgumentNullException.ThrowIfNull(document);
		ArgumentNullException.ThrowIfNull(options);

		PrintOptions printing = options.MediaSize is null ? options with { MediaSize = document.GetPaper() } : options;

		return printer.SubmitAsync(document.ToPrintContent(), printing, cancellationToken);
	}

	/// <summary>
	/// Fills a template from a model and prints it on the template's page's paper, with the printer's defaults for the
	/// rest.
	/// </summary>
	/// <typeparam name="TModel">The model's type.</typeparam>
	/// <param name="printer">The printer.</param>
	/// <param name="template">The template.</param>
	/// <param name="model">The model, such as an invoice.</param>
	/// <returns>The job.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="printer"/>, <paramref name="template"/> or
	/// <paramref name="model"/> is <see langword="null"/>.</exception>
	/// <exception cref="DocumentLayoutException">Something filled in can't be placed on any page, or there would be
	/// more than <see cref="Document.MaxPages"/> pages.</exception>
	public static Task<IPrintJob> PrintAsync<TModel>(this IPrinter printer, DocumentTemplate<TModel> template, TModel model)
	{
		return printer.PrintAsync(template, model, PrintOptions.Default, CancellationToken.None);
	}

	/// <summary>
	/// Fills a template from a model and prints it, on the template's page's paper unless the options give another.
	/// </summary>
	/// <typeparam name="TModel">The model's type.</typeparam>
	/// <param name="printer">The printer.</param>
	/// <param name="template">The template.</param>
	/// <param name="model">The model, such as an invoice.</param>
	/// <param name="options">How to print it, such as <see cref="PrintOptions.Default"/>.</param>
	/// <param name="cancellationToken">Stops waiting for the printer to take the job.</param>
	/// <returns>The job.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="printer"/>, <paramref name="template"/>,
	/// <paramref name="model"/> or <paramref name="options"/> is <see langword="null"/>.</exception>
	/// <exception cref="DocumentLayoutException">Something filled in can't be placed on any page, or there would be
	/// more than <see cref="Document.MaxPages"/> pages.</exception>
	public static Task<IPrintJob> PrintAsync<TModel>(this IPrinter printer, DocumentTemplate<TModel> template, TModel model, PrintOptions options, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(printer);
		ArgumentNullException.ThrowIfNull(template);
		ArgumentNullException.ThrowIfNull(model);

		return printer.PrintAsync(template.Build(model), options, cancellationToken);
	}
}
