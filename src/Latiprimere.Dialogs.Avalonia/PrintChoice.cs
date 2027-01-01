using Latiprimere.Dialogs.Avalonia.Resources;
using Latiprimere.Dialogs.Avalonia.Sources;

namespace Latiprimere.Dialogs.Avalonia;

/// <summary>
/// The printer and settings the user chose in a <see cref="PrintDialog"/>, and the document to print with them.
/// </summary>
/// <remarks>
/// <code>
/// PrintContent document = await choice.OpenDocumentAsync();
///
/// await using (document.Content)
/// {
///     await outbox.EnqueueAsync(choice.Printer.Info.Id, document, choice.Options);
/// }
/// </code>
/// </remarks>
public sealed class PrintChoice
{
	/// <summary>The document, or <see langword="null"/> for none.</summary>
	private readonly PrintSource? source;

	/// <summary>
	/// Initialises a new instance of the <see cref="PrintChoice"/> class.
	/// </summary>
	/// <param name="printer">The printer.</param>
	/// <param name="options">The job's options.</param>
	/// <param name="source">The document, or <see langword="null"/> for none.</param>
	/// <exception cref="ArgumentNullException"><paramref name="printer"/> or <paramref name="options"/> is
	/// <see langword="null"/>.</exception>
	public PrintChoice(IPrinter printer, PrintOptions options, PrintSource? source = null)
	{
		ArgumentNullException.ThrowIfNull(printer);
		ArgumentNullException.ThrowIfNull(options);

		this.Printer = printer;
		this.Options = options;
		this.source = source;
	}

	/// <summary>Gets the printer. Its <see cref="IPrinter.Info"/> has the ID to store or to queue the job with.</summary>
	public IPrinter Printer { get; }

	/// <summary>Gets the job's options, for <see cref="IPrinter.SubmitAsync(PrintContent, PrintOptions, CancellationToken)"/>.</summary>
	public PrintOptions Options { get; }

	/// <summary>Gets the paper the job goes on, where the options leave it to the printer and the printer says.</summary>
	internal MediaSize? Paper { get; init; }

	/// <summary>
	/// Opens the document the dialog was given, from its start, as the preview showed it: a function given to
	/// <see cref="PrintSource.Create"/> is called with the options chosen.
	/// </summary>
	/// <param name="cancellationToken">Cancels opening it.</param>
	/// <returns>The document. Dispose its <see cref="PrintContent.Content"/> once it has been read, as the document can't
	/// be opened again until then. That leaves a stream of the app's own open.</returns>
	/// <exception cref="InvalidOperationException">The dialog was given no document; or the function gave none, or one of
	/// another format.</exception>
	/// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled.</exception>
	/// <remarks>
	/// Print this, not the <see cref="PrintContent"/> the source was made from: the preview has already read that one to
	/// its end. What the app's own function or stream throws is passed on.
	/// </remarks>
	public async Task<PrintContent> OpenDocumentAsync(CancellationToken cancellationToken = default)
	{
		if (this.source is null)
		{
			throw new InvalidOperationException(DialogStrings.ChoiceHasNoDocument);
		}

		OpenedDocument opened = await this.source.OpenAsync(this.Options, this.Paper ?? this.Options.MediaSize, cancellationToken).ConfigureAwait(false);

		// Disposing its stream is all that closing it does
		return opened.Content;
	}
}
