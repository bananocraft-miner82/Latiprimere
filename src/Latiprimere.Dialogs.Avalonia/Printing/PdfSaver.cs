using Latiprimere.Dialogs.Avalonia.Resources;
using Latiprimere.Dialogs.Avalonia.Sources;
using Latiprimere.Preview;

namespace Latiprimere.Dialogs.Avalonia.Printing;

/// <summary>
/// Saves the dialog's document as a standard PDF, with none of the settings chosen but its paper, and that only where
/// the document has none of its own; or as the preview shows it, with the settings (ADR 0098, D2 and D4).
/// </summary>
internal sealed class PdfSaver
{
	/// <summary>A PDF's extension.</summary>
	private const string Extension = ".pdf";

	/// <summary>The document.</summary>
	private readonly PrintSource source;

	/// <summary>The job's name, or <see langword="null"/>.</summary>
	private readonly string? jobName;

	/// <summary>
	/// Initialises a new instance of the <see cref="PdfSaver"/> class.
	/// </summary>
	/// <param name="source">The document.</param>
	/// <param name="jobName">The job's name, or <see langword="null"/>.</param>
	public PdfSaver(PrintSource source, string? jobName)
	{
		ArgumentNullException.ThrowIfNull(source);

		this.source = source;
		this.jobName = jobName;
	}

	/// <summary>Gets the file name to suggest: the job's, as far as a file can have it.</summary>
	public string SuggestedName
	{
		get
		{
			string? name = this.jobName?.Trim();

			if (name?.EndsWith(PdfSaver.Extension, StringComparison.OrdinalIgnoreCase) == true)
			{
				name = name[..^PdfSaver.Extension.Length];
			}

			return SafeFileName.Make(name, DialogStrings.DocumentName) + PdfSaver.Extension;
		}
	}

	/// <summary>
	/// Makes the PDF, and then writes it: a document that can't be made leaves the file as it was.
	/// </summary>
	/// <param name="file">The file.</param>
	/// <param name="paper">The paper: with settings theirs, else for a document without its own.</param>
	/// <param name="settings">The print settings to make it with, or <see langword="null"/> for a standard PDF.</param>
	/// <param name="cancellationToken">Stops it until the file is opened. After that it is written to its end, as half a
	/// file is of no use.</param>
	/// <returns>The finished job, or what went wrong.</returns>
	/// <exception cref="OperationCanceledException">It was cancelled before the file was opened.</exception>
	public async Task<PdfSaveResult> SaveAsync(IPdfFile file, MediaSize paper, PdfPrintSettings? settings, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(file);
		ArgumentNullException.ThrowIfNull(paper);

		// Each step may run an app's code or a system's, which may fail with anything
		string failure = DialogStrings.FailureDocument;
		bool isOpened = false;

		try
		{
			PrintOptions options = settings?.Options ?? PrintOptions.Default with { JobName = this.jobName };
			OpenedDocument document = await this.source.OpenAsync(options, paper, cancellationToken).ConfigureAwait(false);
			MemoryStream pdf;
			failure = DialogStrings.FailureSaving;

			await using (document.ConfigureAwait(false))
			{
				// Known only now for a document the app makes, and the new file would be open to anyone
				if (settings is not null && document.Content.Password is not null)
				{
					return new PdfSaveResult(null, new DialogMessage(failure, DialogStrings.SettingsPdfPassword));
				}

				pdf = settings is null
					? await StandardPdf.MakeAsync(document.Content, paper, cancellationToken).ConfigureAwait(false)
					: await settings.Preview.MakePdfAsync(document.Content, settings.Options, settings.Capabilities, cancellationToken).ConfigureAwait(false);
			}

			await using (pdf.ConfigureAwait(false))
			{
				cancellationToken.ThrowIfCancellationRequested();
				Stream stream = await file.OpenWriteAsync().ConfigureAwait(false);
				failure = DialogStrings.FailureSavingPart;
				isOpened = true;

				await using (stream.ConfigureAwait(false))
				{
					await pdf.CopyToAsync(stream, CancellationToken.None).ConfigureAwait(false);
				}
			}
		}
		catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
		{
			return new PdfSaveResult(null, new DialogMessage(failure, ErrorText.Describe(exception)), isOpened);
		}

		return new PdfSaveResult(new PdfPrintJob(new SavedPdf { FileName = file.Name, LocalPath = file.LocalPath }), null);
	}
}
