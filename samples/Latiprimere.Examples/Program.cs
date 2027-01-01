using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Latiprimere;
using Latiprimere.Preview;
using Latiprimere.Rendering.Pdfium;
using Microsoft.Extensions.DependencyInjection;

// The examples use this namespace rather than Latiprimere.Examples, so each file needs "using Latiprimere;"
// just as the code in the docs does.
namespace LatiprimereExamples;

/// <summary>
/// Runs one of the documentation's examples, named on the command line, such as
/// <c>dotnet run -- first-print-job invoice.pdf</c>. With no name, lists the examples.
/// </summary>
internal static class Program
{
	/// <summary>
	/// Runs the example named by the first argument.
	/// </summary>
	/// <param name="args">The example's name, then its arguments.</param>
	/// <returns>0 if the example ran; 1 if the name or arguments weren't recognised.</returns>
	private static async Task<int> Main(string[] args)
	{
		string name = args.Length > 0 ? args[0] : string.Empty;
		string[] arguments = args.Length > 0 ? args[1..] : [];

		// These examples set up Latiprimere themselves
		switch (name)
		{
			case "first-print-job" when arguments.Length == 1:
				await FirstPrintJob.RunAsync(arguments[0]);
				return 0;

			case "without-di":
				await Installation.ListWithoutDependencyInjectionAsync();
				return 0;

			case "outbox" when arguments.Length == 3:
				await JobsForPrintersThatAreOff.RunAsync(new Uri(arguments[0]), arguments[1], arguments[2]);
				return 0;

			case "scan" when arguments.Length == 3:
				await ScanningDocuments.RunAsync(new Uri(arguments[0]), new Uri(arguments[1]), arguments[2]);
				return 0;

			case "socket-label" when arguments.Length == 3:
				await PrintersOnPort9100.PrintLabelAsync(new Uri(arguments[0]), new Uri(arguments[1]), arguments[2]);
				return 0;

			case "logging":
				// Disposed before returning, so the console logger writes everything it was given
				using (ServiceProvider loggingProvider = Logging.BuildServiceProvider())
				{
					await FindingPrinters.ListAsync(loggingProvider.GetRequiredService<IPrinterCatalog>());
				}

				return 0;

			case "logging-without-di":
				await Logging.ListWithoutDependencyInjectionAsync();
				return 0;

			case "web":
				await WebService.RunAsync(arguments);
				return 0;

			case "preview-web":
				await PreviewingAPrint.RunWebAsync(arguments);
				return 0;

			case "preview-text" when arguments.Length == 1:
				using (ServiceProvider previewProvider = PreviewingAPrint.BuildServiceProvider())
				{
					await PreviewingAPrint.PreviewTextAsync(previewProvider.GetRequiredService<PrintPreview>(), arguments[0]);
				}

				return 0;

			case "preview" when arguments.Length == 3:
				using (ServiceProvider previewProvider = PreviewingAPrint.BuildServiceProvider())
				{
					IPrinter previewed = await previewProvider.GetRequiredService<IPrinterCatalog>().GetPrinterAsync(arguments[0]);
					await PreviewingAPrint.SavePagesAsync(previewProvider.GetRequiredService<PrintPreview>(), previewed, arguments[1], arguments[2]);
				}

				return 0;

			case "documents" when arguments.Length == 1:
				Directory.CreateDirectory(arguments[0]);
				File.WriteAllBytes(Path.Combine(arguments[0], "packing-slip.pdf"), MakingDocuments.PackingSlip(Latiprimere.Documents.PageSettings.For(MediaSize.A4), MakingDocuments.SampleOrder).ToPdf());
				MakingDocuments.SaveInvoice(MakingDocuments.SampleOrder, Path.Combine(arguments[0], "invoice.pdf"));
				File.WriteAllBytes(Path.Combine(arguments[0], "shipping-label.pdf"), MakingDocuments.ShippingLabel(MakingDocuments.SampleOrder, "1Z999AA10123456784").ToPdf());
				File.WriteAllBytes(Path.Combine(arguments[0], "receipt.pdf"), MakingDocuments.Receipt(MakingDocuments.SampleOrder).ToPdf());
				File.WriteAllBytes(Path.Combine(arguments[0], "thank-you-note.pdf"), MakingDocuments.ThankYouNote(MakingDocuments.NotoSans(Path.Combine(AppContext.BaseDirectory, "Fonts")), MakingDocuments.SampleOrder).ToPdf());
				return 0;

			case "save-template" when arguments.Length == 1:
				DocumentTemplates.SavePackingSlipTemplate(arguments[0]);
				return 0;

			case "invoice-sample" when arguments.Length == 1:
				PrintingInvoices.SaveSampleData(StarterTemplates.SampleInvoice, arguments[0]);
				return 0;

			case "invoice-pdf" when arguments.Length == 2:
				PrintingInvoices.SavePdf(arguments[0], StarterTemplates.SampleInvoice, arguments[1]);
				return 0;

			case "save-starters" when arguments.Length == 1:
				await StarterTemplates.SaveAllAsync(arguments[0]);
				return 0;

			case "fill-template" when arguments.Length == 2:
				DocumentTemplates.SaveFromTemplate(arguments[0], MakingDocuments.SampleOrder, arguments[1]);
				return 0;

			case "fill-template-json" when arguments.Length == 3:
				DocumentTemplates.SaveFromJson(arguments[0], arguments[1], arguments[2]);
				return 0;

			case "load-upload" when arguments.Length == 1:
				using (FileStream upload = File.OpenRead(arguments[0]))
				{
					return DocumentTemplates.LoadUpload(upload) is null ? 1 : 0;
				}
		}

		// The rest use the printer catalog with every print system registered
		using ServiceProvider provider = Installation.BuildServiceProvider();
		IPrinterCatalog catalog = provider.GetRequiredService<IPrinterCatalog>();

		switch (name)
		{
			case "list":
				await FindingPrinters.ListAsync(catalog);
				return 0;

			case "capabilities" when arguments.Length == 1:
				await ReadingCapabilities.ShowAsync(await catalog.GetPrinterAsync(arguments[0]));
				return 0;

			case "details" when arguments.Length == 1:
				await PrinterDetailsAndTestPages.ShowDetailsAsync(await catalog.GetPrinterAsync(arguments[0]));
				return 0;

			case "identify" when arguments.Length == 1:
				await PrinterDetailsAndTestPages.IdentifyAsync(await catalog.GetPrinterAsync(arguments[0]));
				return 0;

			case "test-page" when arguments.Length == 1:
				await PrinterDetailsAndTestPages.PrintTestPageAsync(await catalog.GetPrinterAsync(arguments[0]));
				return 0;

			case "vendor-options" when arguments.Length == 1:
				IPrinter printer = await catalog.GetPrinterAsync(arguments[0]);
				await VendorOptions.ShowVendorOptionsAsync(printer);
				PrintOptions perceptual = await VendorOptions.ChoosePerceptualColorAsync(printer);
				Console.WriteLine($"Perceptual colour: {string.Join(", ", perceptual.VendorOptions.Select(option => $"{option.Key}={option.Value}"))}");
				return 0;

			case "options" when arguments.Length == 2:
				await PrintOptionsAndJobs.PrintWithOptionsAsync(await catalog.GetPrinterAsync(arguments[0]), arguments[1]);
				return 0;

			case "held" when arguments.Length == 2:
				await PrintOptionsAndJobs.PrintHeldThenReleaseAsync(await catalog.GetPrinterAsync(arguments[0]), arguments[1]);
				return 0;

			case "pages" when arguments.Length == 2:
				await PrintOptionsAndJobs.PrintPagesAsync(await catalog.GetPrinterAsync(arguments[0]), arguments[1]);
				return 0;

			case "booklet" when arguments.Length == 2:
				await PrintOptionsAndJobs.PrintBookletAsync(await catalog.GetPrinterAsync(arguments[0]), arguments[1]);
				return 0;

			case "cover" when arguments.Length == 2:
				await PrintOptionsAndJobs.PrintWithCoverSheetAsync(await catalog.GetPrinterAsync(arguments[0]), arguments[1]);
				return 0;

			case "charged" when arguments.Length == 3:
				string? pin = Environment.GetEnvironmentVariable("LATIPRIMERE_RELEASE_PIN");
				await PrintOptionsAndJobs.PrintChargedAsync(await catalog.GetPrinterAsync(arguments[0]), arguments[1], arguments[2], string.IsNullOrEmpty(pin) ? null : pin);
				return 0;

			case "handout" when arguments.Length == 2:
				await PrintOptionsAndJobs.PrintHandoutAsync(await catalog.GetPrinterAsync(arguments[0]), arguments[1]);
				return 0;

			case "printer-status" when arguments.Length == 1:
				using (CancellationTokenSource following = new CancellationTokenSource(TimeSpan.FromSeconds(3)))
				{
					await PrintOptionsAndJobs.FollowPrinterAsync(await catalog.GetPrinterAsync(arguments[0]), following.Token);
				}

				return 0;

			case "supplies" when arguments.Length == 1:
				await PrintOptionsAndJobs.ReportSuppliesAsync(await catalog.GetPrinterAsync(arguments[0]), CancellationToken.None);
				return 0;

			case "queue" when arguments.Length == 1:
				await PrintOptionsAndJobs.ListQueueAsync(await catalog.GetPrinterAsync(arguments[0]), CancellationToken.None);
				return 0;

			case "pdf-label" when arguments.Length == 2:
				using (FileStream label = File.OpenRead(arguments[1]))
				{
					await LabelsAndReceipts.PrintPdfLabelAsync(await catalog.GetPrinterAsync(arguments[0]), label);
				}

				return 0;

			case "darker-label" when arguments.Length == 2:
				using (FileStream label = File.OpenRead(arguments[1]))
				{
					await LabelsAndReceipts.PrintDarkerLabelAsync(await catalog.GetPrinterAsync(arguments[0]), label);
				}

				return 0;

			case "packing-slip" when arguments.Length == 1:
				await MakingDocuments.PrintPackingSlipAsync(await catalog.GetPrinterAsync(arguments[0]), MakingDocuments.SampleOrder);
				return 0;

			case "shipping-label" when arguments.Length == 2:
				await MakingDocuments.PrintShippingLabelAsync(await catalog.GetPrinterAsync(arguments[0]), MakingDocuments.SampleOrder, arguments[1]);
				return 0;

			case "print-invoice" when arguments.Length == 2:
				await PrintingInvoices.PrintAsync(await catalog.GetPrinterAsync(arguments[0]), arguments[1], StarterTemplates.SampleInvoice);
				return 0;

			case "print-template" when arguments.Length == 2:
				await DocumentTemplates.PrintFromTemplateAsync(await catalog.GetPrinterAsync(arguments[0]), arguments[1], MakingDocuments.SampleOrder);
				return 0;

			case "label" when arguments.Length == 2:
				await LabelsAndReceipts.PrintLabelAsync(await catalog.GetPrinterAsync(arguments[0]), arguments[1]);
				return 0;

			case "receipt" when arguments.Length == 1:
				await LabelsAndReceipts.PrintReceiptAsync(await catalog.GetPrinterAsync(arguments[0]));
				return 0;

			case "document-label" when arguments.Length == 2:
				await LabelsAndReceipts.PrintDocumentLabelsAsync(await catalog.GetPrinterAsync(arguments[0]), new PdfiumRasterizer(), MakingDocuments.ShippingLabel(MakingDocuments.SampleOrder, arguments[1]));
				return 0;

			case "document-receipt" when arguments.Length == 1:
				await LabelsAndReceipts.PrintDocumentReceiptAsync(await catalog.GetPrinterAsync(arguments[0]), new PdfiumRasterizer(), MakingDocuments.Receipt(MakingDocuments.SampleOrder));
				return 0;

			case "logo-receipt" when arguments.Length == 2:
				using (FileStream logo = File.OpenRead(arguments[1]))
				{
					await LabelsAndReceipts.PrintReceiptWithLogoAsync(await catalog.GetPrinterAsync(arguments[0]), logo);
				}

				return 0;

			case "hand-label" when arguments.Length == 2:
				await LabelsAndReceipts.PrintHandWrittenLabelAsync(await catalog.GetPrinterAsync(arguments[0]), arguments[1]);
				return 0;

			case "hand-receipt" when arguments.Length == 1:
				await LabelsAndReceipts.PrintHandWrittenReceiptAsync(await catalog.GetPrinterAsync(arguments[0]));
				return 0;

			case "errors" when arguments.Length == 2:
				using (FileStream document = File.OpenRead(arguments[1]))
				{
					await HandlingErrors.TryPrintAsync(catalog, arguments[0], document);
				}

				return 0;

			case "print-to-pdf" when arguments.Length == 2:
				using (FileStream document = File.OpenRead(arguments[0]))
				{
					await CupsAndWindows.SaveWithPrintToPdfAsync(catalog, document, Path.GetFullPath(arguments[1]));
				}

				return 0;

			default:
				Program.WriteUsage();
				return 1;
		}
	}

	/// <summary>
	/// Lists the examples and their arguments.
	/// </summary>
	private static void WriteUsage()
	{
		Console.WriteLine("Usage: dotnet run -- <example> [arguments]");
		Console.WriteLine();
		Console.WriteLine("  first-print-job <pdf>              Your first print job");
		Console.WriteLine("  without-di                         Installation, without dependency injection");
		Console.WriteLine("  list                               Finding printers");
		Console.WriteLine("  options <printer-id> <pdf>         Print options and following jobs");
		Console.WriteLine("  capabilities <printer-id>          Reading printer capabilities");
		Console.WriteLine("  details <printer-id>               Printer details: web pages, icons and firmware");
		Console.WriteLine("  identify <printer-id>              Printer details: asking a printer to identify itself");
		Console.WriteLine("  test-page <printer-id>             Printer details: printing a test page");
		Console.WriteLine("  vendor-options <printer-id>        Vendor options and Windows Print Capabilities");
		Console.WriteLine("  pages <printer-id> <pdf>           Print options: pages 2 and 3, collated, at draft quality");
		Console.WriteLine("  handout <printer-id> <pdf>         Print options: four pages a sheet, at 600 dpi if offered");
		Console.WriteLine("  held <printer-id> <pdf>            Print options: a job printed held, then released");
		Console.WriteLine("  booklet <printer-id> <pdf>         Print options: a booklet");
		Console.WriteLine("  charged <printer-id> <pdf> <acct>  Print options: charged to an account, with what it used;");
		Console.WriteLine("                                     released with the PIN in LATIPRIMERE_RELEASE_PIN, if set");
		Console.WriteLine("  printer-status <printer-id>        Print options: following a printer for three seconds");
		Console.WriteLine("  supplies <printer-id>              Print options: a printer's supplies and alerts");
		Console.WriteLine("  queue <printer-id>                 Print options: a printer's queue of jobs");
		Console.WriteLine("  label <printer-id> <order>         Labels and receipts: a ZPL label");
		Console.WriteLine("  pdf-label <printer-id> <pdf>       Labels and receipts: a PDF on 102 x 152 mm labels");
		Console.WriteLine("  darker-label <printer-id> <pdf>    Labels and receipts: a PDF label darker, slower, found by gaps");
		Console.WriteLine("  receipt <printer-id>               Labels and receipts: an ESC/POS receipt");
		Console.WriteLine("  logo-receipt <printer-id> <png>    Labels and receipts: an ESC/POS receipt with a logo");
		Console.WriteLine("  document-label <printer-id> <tracking-number>");
		Console.WriteLine("                                     Labels and receipts: a document as a ZPL label");
		Console.WriteLine("  document-receipt <printer-id>      Labels and receipts: a document as an ESC/POS receipt");
		Console.WriteLine("  hand-label <printer-id> <order>    Labels and receipts: a ZPL label written by hand");
		Console.WriteLine("  hand-receipt <printer-id>          Labels and receipts: an ESC/POS receipt written by hand");
		Console.WriteLine("  socket-label <label-address> <receipt-address> <order>");
		Console.WriteLine("                                     Printers on port 9100: a ZPL label sent over AppSocket");
		Console.WriteLine("  outbox <printer-uri> <folder> <pdf>");
		Console.WriteLine("                                     Jobs for printers that are off: queued, then sent when back");
		Console.WriteLine("  packing-slip <printer-id>          Making documents: a packing slip on A4");
		Console.WriteLine("  shipping-label <printer-id> <tracking-number>");
		Console.WriteLine("                                     Making documents: a shipping label, 102 x 152 mm");
		Console.WriteLine("  documents <folder>                 Making documents: the slip, an invoice, the label, a receipt and a thank-you note as PDFs");
		Console.WriteLine("  save-template <lpdt>               Document templates: the packing slip saved as a template");
		Console.WriteLine("  invoice-sample <json>              Print an invoice: sample data for the designer");
		Console.WriteLine("  invoice-pdf <lpdt> <pdf>           Print an invoice: the template filled from an invoice");
		Console.WriteLine("  print-invoice <printer-id> <lpdt>  Print an invoice: the invoice printed through its template");
		Console.WriteLine("  save-starters <folder>             Designing documents: the templates the designer starts from");
		Console.WriteLine("  fill-template <lpdt> <pdf>         Document templates: the template filled from an order");
		Console.WriteLine("  fill-template-json <lpdt> <json> <pdf>");
		Console.WriteLine("                                     Document templates: the template filled from JSON");
		Console.WriteLine("  print-template <printer-id> <lpdt> Document templates: the template filled and printed");
		Console.WriteLine("  load-upload <lpdt>                 Document templates: a file from someone else, within limits");
		Console.WriteLine("  errors <printer-id> <pdf>          Errors and troubleshooting");
		Console.WriteLine("  logging                            Logging: listing printers, logging at Debug");
		Console.WriteLine("  logging-without-di                 Logging, without dependency injection");
		Console.WriteLine("  print-to-pdf <pdf> <output-file>   CUPS servers and the Windows spooler");
		Console.WriteLine("  web                                Printing from a web app or background service");
		Console.WriteLine("  preview <printer-id> <pdf> <folder>");
		Console.WriteLine("                                     Previewing a print: pages 1 and 2, landscape, as PNGs");
		Console.WriteLine("  preview-text <folder>              Previewing a print: text on A4, before a printer is chosen");
		Console.WriteLine("  preview-web                        Previewing a print: a web endpoint answering with PNGs");
	}
}
