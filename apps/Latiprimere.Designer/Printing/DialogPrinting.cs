using Avalonia.Controls;
using Latiprimere.Dialogs.Avalonia;

namespace Latiprimere.Designer.Printing;

/// <summary>
/// Prints through Latiprimere's own print dialog (ADR 0096, D12), kept while the app runs, so it remembers the printer
/// used last.
/// </summary>
/// <param name="owner">The window the dialog belongs to.</param>
/// <param name="makeDialog">Makes the dialog, the first time the user prints.</param>
internal sealed class DialogPrinting(Window owner, Func<PrintDialog> makeDialog) : IDocumentPrinting
{
	/// <summary>The dialog, once the user has printed.</summary>
	private readonly Lazy<PrintDialog> dialog = new Lazy<PrintDialog>(makeDialog);

	/// <inheritdoc/>
	public async Task PrintAsync(byte[] pdf, MediaSize paper, string jobName)
	{
		ArgumentNullException.ThrowIfNull(pdf);
		ArgumentNullException.ThrowIfNull(paper);

		PrintDialog shown = this.dialog.Value;
		shown.JobName = jobName;

		// Setting the options forgets what was chosen last time, which is wanted only for another paper
		if (shown.Options.MediaSize != paper)
		{
			shown.Options = PrintOptions.Default with { MediaSize = paper };
		}

		using MemoryStream stream = new MemoryStream(pdf, writable: false);
		await shown.PrintAsync(owner, PrintSource.FromContent(PrintContent.FromPdf(stream)));
	}
}
