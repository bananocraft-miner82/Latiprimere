using Latiprimere.Dialogs.Avalonia.Resources;

namespace Latiprimere.Dialogs.Avalonia.Printing;

/// <summary>
/// A document saved as a PDF, as a job that has finished, so an app that follows its jobs needs no change (ADR 0098, D5).
/// </summary>
internal sealed class PdfPrintJob : IPrintJob
{
	/// <summary>The printer it gives, which is in no catalog.</summary>
	internal const string PdfPrinterId = "pdf:file";

	/// <summary>The file.</summary>
	private readonly SavedPdf saved;

	/// <summary>
	/// Initialises a new instance of the <see cref="PdfPrintJob"/> class.
	/// </summary>
	/// <param name="saved">The file.</param>
	public PdfPrintJob(SavedPdf saved)
	{
		ArgumentNullException.ThrowIfNull(saved);

		this.saved = saved;
	}

	/// <inheritdoc/>
	/// <remarks>Its own for each file, as an app may keep its jobs by it, and without the file's name, as IDs are
	/// logged.</remarks>
	public string Id { get; } = Guid.NewGuid().ToString("N");

	/// <inheritdoc/>
	public string PrinterId { get; } = PdfPrintJob.PdfPrinterId;

	/// <inheritdoc/>
	public Task<PrintJobStatus> GetStatusAsync(CancellationToken cancellationToken = default)
	{
		return Task.FromResult(new PrintJobStatus
		{
			JobId = this.Id,
			State = PrintJobState.Completed,
			StateMessage = DialogStrings.FormatSavedAs(this.saved.FileName),
			Timestamp = DateTimeOffset.UtcNow
		});
	}

	/// <inheritdoc/>
	/// <remarks>The file is there already, and is the user's.</remarks>
	public Task<bool> CancelAsync(CancellationToken cancellationToken = default)
	{
		return Task.FromResult(false);
	}

	/// <inheritdoc/>
	public T? GetFeature<T>()
		where T : class
	{
		return this.saved as T ?? this as T;
	}
}
