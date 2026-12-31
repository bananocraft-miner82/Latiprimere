using Latiprimere.Cups;
using Latiprimere.Ipp;
using Latiprimere.Rendering.Pdfium;
using Latiprimere.Windows;

namespace Latiprimere.ApiReference;

/// <summary>
/// The packages the reference documents, in the order the index page lists them.
/// </summary>
internal static class ApiPackages
{
	/// <summary>
	/// Gets every package, from the abstractions every other one depends on to the optional renderer.
	/// </summary>
	public static IReadOnlyList<ApiPackage> All { get; } =
	[
		new ApiPackage
		{
			Name        = "Latiprimere.Abstractions",
			Assembly    = typeof(IPrinter).Assembly,
			Description = "The interfaces, records, enums and exceptions every package shares, in the `Latiprimere` namespace. It comes with the other packages, so you don't install it yourself."
		},
		new ApiPackage
		{
			Name        = "Latiprimere",
			Assembly    = typeof(PrinterCatalog).Assembly,
			Description = "The printer catalog, which brings the print systems together, and following a job's status."
		},
		new ApiPackage
		{
			Name        = "Latiprimere.Ipp",
			Assembly    = typeof(IppNetworkOptions).Assembly,
			Description = "Printing straight to network printers over IPP and IPPS, on every platform."
		},
		new ApiPackage
		{
			Name        = "Latiprimere.Cups",
			Assembly    = typeof(CupsOptions).Assembly,
			Description = "Printing through CUPS: the local scheduler on Linux and macOS, or a CUPS server."
		},
		new ApiPackage
		{
			Name        = "Latiprimere.Windows",
			Assembly    = typeof(WindowsOptions).Assembly,
			Description = "Printing through the Windows spooler and its drivers."
		},
		new ApiPackage
		{
			Name        = "Latiprimere.Rendering.Pdfium",
			Assembly    = typeof(PdfiumRasterizer).Assembly,
			Description = "Rendering PDFs with PDFium, for Windows drivers and for network printers that can't take PDF."
		},
		new ApiPackage
		{
			Name        = "Latiprimere.Preview",
			Assembly    = typeof(Latiprimere.Preview.PrintPreview).Assembly,
			Description = "Print preview without a UI framework: each page of a PDF, image or text as it would print, as pixels or PNG, for web apps, services and UI controls."
		},
		new ApiPackage
		{
			Name        = "Latiprimere.HealthChecks",
			Assembly    = typeof(Microsoft.Extensions.DependencyInjection.LatiprimereHealthChecksBuilderExtensions).Assembly,
			Description = "A health check that a printer is ready, for ASP.NET Core and worker services."
		},
		new ApiPackage
		{
			Name        = "Latiprimere.Outbox",
			Assembly    = typeof(Latiprimere.Outbox.PrintOutbox).Assembly,
			Description = "A durable outbox: jobs for a printer that is off wait on disk and are sent when it is back, for hours, in order, never printed twice."
		},
		new ApiPackage
		{
			Name        = "Latiprimere.Documents",
			Assembly    = typeof(Latiprimere.Documents.Document).Assembly,
			Description = "Laying out documents such as packing slips, invoices and labels in code, with text, tables, images and barcodes, as PDF; and document templates, saved as .lpdt files and filled from your types or JSON."
		},
		new ApiPackage
		{
			Name        = "Latiprimere.Documents.Commands",
			Assembly    = typeof(Latiprimere.Documents.Commands.ZplLabel).Assembly,
			Description = "Building labels in ZPL and receipts in ESC/POS, with text, barcodes, QR codes and images, to print as raw data."
		},
		new ApiPackage
		{
			Name        = "Latiprimere.Documents.Rendering",
			Assembly    = typeof(Latiprimere.Documents.Rendering.DocumentRenderingExtensions).Assembly,
			Description = "Printing documents and templates on label and receipt printers: each page rendered in the printer's own dots, its barcodes exact to the dot, as ZPL or ESC/POS."
		},
		new ApiPackage
		{
			Name        = "Latiprimere.Documents.Designer",
			Assembly    = typeof(Latiprimere.Documents.Designer.DocumentDesigner).Assembly,
			Description = "A visual designer for document templates, as an Avalonia control to host in your own app: the pages as they print, an outline and properties to edit, and a model's properties to place as placeholders."
		},
		new ApiPackage
		{
			Name        = "Latiprimere.Dialogs.Avalonia",
			Assembly    = typeof(Latiprimere.Dialogs.Avalonia.PrintDialog).Assembly,
			Description = "A print dialog for Avalonia apps, the same on Windows, Linux and macOS: every printer Latiprimere finds, the settings each one has, and a preview, which is also a control of its own."
		},
		new ApiPackage
		{
			Name        = "Latiprimere.Scanning.Dialogs.Avalonia",
			Assembly    = typeof(Latiprimere.Scanning.Dialogs.Avalonia.ScanDialog).Assembly,
			Description = "A scan dialog for Avalonia apps, the same on Windows, Linux and macOS: scan as often as needed, turn, crop, straighten, delete and reorder the pages, and get them as JPEGs or one PDF."
		},
		new ApiPackage
		{
			Name        = "Latiprimere.AppSocket",
			Assembly    = typeof(Latiprimere.AppSocket.AppSocketOptions).Assembly,
			Description = "Printing raw data, such as ZPL or ESC/POS, to label, receipt and other printers on port 9100, with no print queue set up."
		},
		new ApiPackage
		{
			Name        = "Latiprimere.Scanning",
			Assembly    = typeof(Latiprimere.Scanning.ScannerCatalog).Assembly,
			Description = "Scanning: the scanner catalog, and scans from the glass or the feeder, page by page or as one PDF."
		},
		new ApiPackage
		{
			Name        = "Latiprimere.Scanning.Escl",
			Assembly    = typeof(Latiprimere.Scanning.Escl.EsclOptions).Assembly,
			Description = "Scanning from network scanners with eSCL, without a driver, on every platform."
		},
		new ApiPackage
		{
			Name        = "Latiprimere.CloudPrinting.Server",
			Assembly    = typeof(Latiprimere.CloudPrinting.Server.CloudPrintServer).Assembly,
			Description = "The cloud end of printing to an office: an ASP.NET Core app holds print jobs, encrypted, until the office collects them."
		},
		new ApiPackage
		{
			Name        = "Latiprimere.CloudPrinting.Proxy",
			Assembly    = typeof(Latiprimere.CloudPrinting.Proxy.CloudPrintProxy).Assembly,
			Description = "The office end of printing to an office: a service collects print jobs from the cloud end over HTTPS, prints them and reports back."
		}
	];
}
