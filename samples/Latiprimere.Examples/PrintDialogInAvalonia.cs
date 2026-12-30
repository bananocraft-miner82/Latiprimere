using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Latiprimere;
using Latiprimere.Dialogs.Avalonia;
using Latiprimere.Documents;
using Latiprimere.Outbox;
using Microsoft.Extensions.DependencyInjection;

namespace LatiprimereExamples;

/// <summary>
/// The examples from "A print dialog in Avalonia", which an Avalonia app calls from its own window, such as when a Print
/// button is pressed. They need that window, so this program can't run them; the demo app shows them at work.
/// </summary>
internal static class PrintDialogInAvalonia
{
	/// <summary>
	/// Registers Latiprimere, every print system, the preview and the dialog, which the app keeps one of.
	/// </summary>
	/// <returns>The service provider, which the caller disposes when the app closes.</returns>
	public static ServiceProvider BuildServiceProvider()
	{
		ServiceCollection services = new ServiceCollection();

		services.AddLatiprimere();
		services.AddLatiprimereCups();
		services.AddLatiprimereWindows();
		services.AddLatiprimereIpp();
		services.AddLatiprimerePdfium();        // Draws the preview, and PDFs on Windows
		services.AddLatiprimerePreview();       // Without it, the dialog has no preview
		services.AddSingleton<PrintDialog>();   // One for the whole app, as it remembers the last printer

		return services.BuildServiceProvider();
	}

	/// <summary>
	/// Shows the dialog for a PDF, and prints it.
	/// </summary>
	/// <param name="dialog">The app's print dialog.</param>
	/// <param name="owner">The window the dialog belongs to.</param>
	/// <param name="path">The PDF.</param>
	/// <returns>Whether it was printed, or saved as a PDF.</returns>
	public static async Task<bool> PrintFileAsync(PrintDialog dialog, Window owner, string path)
	{
		// Open until the dialog closes: it is read for the preview, and again to print
		await using FileStream pdf = File.OpenRead(path);

		dialog.JobName = Path.GetFileName(path);
		IPrintJob? job = await dialog.PrintAsync(owner, PrintSource.FromContent(PrintContent.FromPdf(pdf)));

		return job is not null; // Null when the user cancelled
	}

	/// <summary>
	/// Shows the dialog for a document, and says what became of it.
	/// </summary>
	/// <param name="dialog">The app's print dialog.</param>
	/// <param name="owner">The window the dialog belongs to.</param>
	/// <param name="source">The document.</param>
	/// <returns>What to show in the app's status bar.</returns>
	public static async Task<string> PrintOrSaveAsync(PrintDialog dialog, Window owner, PrintSource source)
	{
		IPrintJob? job = await dialog.PrintAsync(owner, source);

		// Saved as a PDF instead: a job too, which has finished
		if (job?.GetFeature<SavedPdf>() is SavedPdf saved)
		{
			return $"Saved as {saved.FileName}"; // saved.LocalPath is where, if the system says
		}

		return job is null ? "Nothing was printed" : $"Sent to the printer as job {job.Id}";
	}

	/// <summary>
	/// Shows the dialog for a packing slip, laid out again for whichever paper the user picks.
	/// </summary>
	/// <param name="dialog">The app's print dialog.</param>
	/// <param name="owner">The window the dialog belongs to.</param>
	/// <param name="order">The order.</param>
	/// <returns>The job, or <see langword="null"/> when the user cancelled.</returns>
	public static async Task<IPrintJob?> PrintPackingSlipAsync(PrintDialog dialog, Window owner, Order order)
	{
		PrintSource source = PrintSource.Create((options, cancellationToken) =>
		{
			// On a background thread, so leave the app's controls alone here
			PageSettings page = PageSettings.For(options.MediaSize ?? MediaSize.A4);
			byte[] pdf = MakingDocuments.PackingSlip(page, order).ToPdf();

			return Task.FromResult(PrintContent.FromPdf(new MemoryStream(pdf)));
		});

		dialog.JobName = $"Packing slip {order.Number}";

		return await dialog.PrintAsync(owner, source);
	}

	/// <summary>
	/// Sets the dialog up for payslips: always two-sided, with a PIN the user can type, and never saved as a file.
	/// </summary>
	/// <param name="dialog">The app's print dialog.</param>
	public static void SetUpForPayslips(PrintDialog dialog)
	{
		// Set and not offered: always used, and a printer that can't do it refuses the job
		dialog.Options = new PrintOptions { Duplex = DuplexMode.LongEdge };
		dialog.OfferedOptions &= ~PrintOptionKinds.Duplex;

		// Offered where the printer has it, on top of the usual settings
		dialog.OfferedOptions |= PrintOptionKinds.ReleasePin;

		// The driver's own window could change anything, so leave its button out
		dialog.OffersPrinterSettings = false;

		// Payslips shouldn't be left behind as files, which would have none of these settings either
		dialog.OffersSaveAsPdf = false;
	}

	/// <summary>
	/// Lets the user choose a printer and settings, and leaves the job with the outbox, which sends it once the printer
	/// is on.
	/// </summary>
	/// <param name="dialog">The app's print dialog.</param>
	/// <param name="outbox">The outbox.</param>
	/// <param name="owner">The window the dialog belongs to.</param>
	/// <param name="path">The PDF.</param>
	/// <param name="cancellationToken">Closes the dialog.</param>
	/// <returns>The job in the outbox, or <see langword="null"/> when the user cancelled.</returns>
	public static async Task<OutboxJob?> ChooseAndQueueAsync(PrintDialog dialog, PrintOutbox outbox, Window owner, string path, CancellationToken cancellationToken)
	{
		await using FileStream pdf = File.OpenRead(path);
		PrintSource source = PrintSource.FromContent(PrintContent.FromPdf(pdf));

		if (await dialog.ChooseAsync(owner, source, cancellationToken) is not PrintChoice choice)
		{
			return null;
		}

		// The preview has read the file to its end, so take the document from the choice
		PrintContent document = await choice.OpenDocumentAsync(cancellationToken);

		await using (document.Content)
		{
			return await outbox.EnqueueAsync(choice.Printer.Info.Id, document, choice.Options, cancellationToken);
		}
	}
}
