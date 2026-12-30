using Latiprimere.Dialogs.Avalonia.Resources;
using Latiprimere.Dialogs.Avalonia.Sources;

namespace Latiprimere.Dialogs.Avalonia;

/// <summary>
/// The document a preview shows and a print dialog prints, which is read again for each (ADR 0096, D4).
/// </summary>
/// <remarks>
/// A <see cref="PrintContent"/> holds a stream that is read once, but a preview reads the document again whenever the
/// paper or another setting changes, and printing reads it once more. Thread-safe.
/// </remarks>
public sealed class PrintSource
{
	/// <summary>Opens the document with a job's options.</summary>
	private readonly Func<PrintOptions, CancellationToken, Task<OpenedDocument>> open;

	/// <summary>
	/// Initialises a new instance of the <see cref="PrintSource"/> class.
	/// </summary>
	/// <param name="format">The document's format.</param>
	/// <param name="needsPaper">Whether its pages depend on the paper it is given.</param>
	/// <param name="open">Opens the document with a job's options.</param>
	private PrintSource(DocumentFormat format, bool needsPaper, Func<PrintOptions, CancellationToken, Task<OpenedDocument>> open)
	{
		this.Format = format;
		this.NeedsPaper = needsPaper;
		this.open = open;
	}

	/// <summary>Gets the document's format, known before it is opened, as it decides which settings are offered.</summary>
	internal DocumentFormat Format { get; }

	/// <summary>Gets a value indicating whether its pages depend on the paper it is given: all but a PDF the app has
	/// already made.</summary>
	internal bool NeedsPaper { get; }

	/// <summary>Gets a value indicating whether the document is known to have a password. One an app makes may turn out
	/// to have one.</summary>
	internal bool HasPassword { get; private init; }

	/// <summary>
	/// Uses one document, the same whatever the options.
	/// </summary>
	/// <param name="content">The document, read from its stream's position now to its end. A stream that can seek is read
	/// from there each time; any other is copied into memory the first time.</param>
	/// <returns>The source.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="content"/> is <see langword="null"/>.</exception>
	/// <remarks>
	/// The app still owns the stream: keep it open, and don't use it for anything else, while the source is in use, and
	/// dispose it after.
	/// </remarks>
	public static PrintSource FromContent(PrintContent content)
	{
		ArgumentNullException.ThrowIfNull(content);

		SharedDocument document = new SharedDocument(content);

		return new PrintSource(content.Format, content.Format != DocumentFormat.Pdf, (_, cancellationToken) => document.OpenAsync(cancellationToken))
		{
			HasPassword = content.Password is not null
		};
	}

	/// <summary>
	/// Uses a document that is made again each time it is needed, with the options as they are then, such as one laid out
	/// for the paper the user picks.
	/// </summary>
	/// <param name="create">Makes the document. It is called on a background thread, so it mustn't use the app's controls,
	/// and gives a new stream each time, which is disposed once it has been read. The options'
	/// <see cref="PrintOptions.MediaSize"/> is the printer's default paper where none is chosen, or
	/// <see langword="null"/> when the printer doesn't say what that is.</param>
	/// <param name="format">The format of the documents it makes, as a print dialog offers other settings for an image or
	/// for raw data. A document of another format is refused, as if it couldn't be made.</param>
	/// <returns>The source.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="create"/> is <see langword="null"/>.</exception>
	public static PrintSource Create(Func<PrintOptions, CancellationToken, Task<PrintContent>> create, DocumentFormat format = DocumentFormat.Pdf)
	{
		ArgumentNullException.ThrowIfNull(create);

		return new PrintSource
		(
			format,
			true,
			async (options, cancellationToken) =>
			{
				// Making it may take a while, and the caller is the UI thread
				PrintContent? content = await Task.Run(() => create(options, cancellationToken), cancellationToken).ConfigureAwait(false);

				if (content is null)
				{
					throw new InvalidOperationException(DialogStrings.SourceGaveNothing);
				}

				if (content.Format != format)
				{
					await content.Content.DisposeAsync().ConfigureAwait(false);

					throw new InvalidOperationException(DialogStrings.FormatSourceGaveAnotherFormat(content.Format, format));
				}

				return new OpenedDocument(content, content.Content.DisposeAsync);
			}
		);
	}

	/// <summary>
	/// Opens the document, to be read once.
	/// </summary>
	/// <param name="options">The job's options.</param>
	/// <param name="paper">The paper the job goes on, or <see langword="null"/> when that isn't known.</param>
	/// <param name="cancellationToken">Cancels waiting for it, and making it.</param>
	/// <returns>The document. Dispose it as soon as it has been read, as another reader may be waiting for it.</returns>
	internal Task<OpenedDocument> OpenAsync(PrintOptions options, MediaSize? paper, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(options);

		return this.open(options with { MediaSize = paper }, cancellationToken);
	}
}
