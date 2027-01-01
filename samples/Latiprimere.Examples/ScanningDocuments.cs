using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Latiprimere;
using Latiprimere.Scanning;
using Microsoft.Extensions.DependencyInjection;

namespace LatiprimereExamples;

/// <summary>
/// The examples from "Scanning documents": finding scanners, saving one scan or several as one PDF, or a file for each
/// page, and a copier, with Latiprimere.Scanning and Latiprimere.Scanning.Escl.
/// </summary>
internal static class ScanningDocuments
{
	/// <summary>
	/// Registers scanning, with a scanner by its address, and printing with a network printer by its own.
	/// </summary>
	/// <param name="scannerUri">The scanner's address, such as <c>http://192.168.1.20/eSCL</c>.</param>
	/// <param name="printerUri">The printer's address, such as <c>ipp://192.168.1.20/ipp/print</c>.</param>
	/// <returns>The services, which the caller disposes.</returns>
	public static ServiceProvider BuildServiceProvider(Uri scannerUri, Uri printerUri)
	{
		ServiceCollection services = new ServiceCollection();

		services.AddLatiprimereScanning();                                              // The scanner catalog
		services.AddLatiprimereEscl(options => options.ScannerUris.Add(scannerUri));    // Scanners on the network

		services.AddLatiprimere();
		services.AddLatiprimereIpp(options => options.PrinterUris.Add(printerUri));

		return services.BuildServiceProvider();
	}

	/// <summary>
	/// Lists the scanners, and what each can do from its feeder.
	/// </summary>
	/// <param name="catalog">The scanner catalog.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>A task that completes when they are listed.</returns>
	public static async Task ListAsync(IScannerCatalog catalog, CancellationToken cancellationToken)
	{
		foreach (ScannerInfo info in await catalog.GetScannersAsync(cancellationToken))
		{
			IScanner scanner = await catalog.GetScannerAsync(info.Id, cancellationToken);
			ScannerCapabilities capabilities = await scanner.GetCapabilitiesAsync(cancellationToken);

			Console.WriteLine($"{info.Id}  {info.Name}");
			Console.WriteLine(capabilities.Feeder is ScanSourceCapabilities feeder
				? $"  Feeder: {string.Join(", ", feeder.Resolutions)} dpi, both sides: {capabilities.SupportsDuplex}"
				: "  No feeder");
		}
	}

	/// <summary>
	/// Scans what is in the feeder, or on the glass if the feeder is empty, to one PDF.
	/// </summary>
	/// <param name="scanner">The scanner.</param>
	/// <param name="path">The PDF.</param>
	/// <param name="cancellationToken">A token to stop, which stops the scanner too.</param>
	/// <returns>Whether everything was scanned: if not, the PDF has the pages before it failed.</returns>
	public static async Task<bool> SavePdfAsync(IScanner scanner, string path, CancellationToken cancellationToken)
	{
		ScanOptions options = new ScanOptions
		{
			ColorMode  = ScanColorMode.Grayscale,
			Resolution = 300,
			MediaSize  = MediaSize.A4    // Without it, some scanners make every page as long as the longest sheet they take
		};

		await using IScanJob job = await scanner.StartScanAsync(options, cancellationToken);
		await using FileStream output = File.Create(path);

		try
		{
			await job.SaveAsPdfAsync(output, cancellationToken);

			return true;
		}
		catch (ScanException exception) when (exception.Reason == ScanFailureReason.FeederJam && output.Length > 0)
		{
			Console.WriteLine($"Paper jam: {path} has the pages before it. {exception.Message}");

			return false;
		}
	}

	/// <summary>
	/// Scans sheets on the glass one by one, to one PDF.
	/// </summary>
	/// <param name="scanner">The scanner.</param>
	/// <param name="path">The PDF.</param>
	/// <param name="hasAnother">Asks the user for the next sheet, and says whether there is one.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>How many pages the PDF has.</returns>
	public static async Task<int> SaveSheetsAsync(IScanner scanner, string path, Func<bool> hasAnother, CancellationToken cancellationToken)
	{
		ScanOptions options = new ScanOptions { Source = ScanSource.Flatbed, MediaSize = MediaSize.A4 };

		await using FileStream output = File.Create(path);
		await using ScanPdfWriter pdf = new ScanPdfWriter(output);

		do
		{
			await using IScanJob job = await scanner.StartScanAsync(options, cancellationToken);
			await pdf.AddAsync(job, cancellationToken);
		}
		while (hasAnother());

		await pdf.CompleteAsync(cancellationToken);    // Without this, it isn't a whole PDF

		return pdf.PageCount;
	}

	/// <summary>
	/// Saves each page as a JPEG of its own, as it arrives.
	/// </summary>
	/// <param name="scanner">The scanner.</param>
	/// <param name="folder">Where the pages go.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>The files.</returns>
	public static async Task<IReadOnlyList<string>> SavePagesAsync(IScanner scanner, string folder, CancellationToken cancellationToken)
	{
		List<string> files = [];

		await using IScanJob job = await scanner.StartScanAsync(ScanOptions.Default, cancellationToken);

		await foreach (ScannedDocument page in job.GetDocumentsAsync(cancellationToken))
		{
			string path = Path.Combine(folder, $"page-{page.Number}.jpg");

			await using FileStream output = File.Create(path);
			await page.Content.CopyToAsync(output, cancellationToken);    // Before asking for the next page
			files.Add(path);
		}

		return files;
	}

	/// <summary>
	/// Copies the page on the glass: scans it, and prints it.
	/// </summary>
	/// <param name="scanner">The scanner.</param>
	/// <param name="printer">The printer.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>The print job.</returns>
	/// <exception cref="InvalidOperationException">The scanner gave no page.</exception>
	public static async Task<IPrintJob> CopyAsync(IScanner scanner, IPrinter printer, CancellationToken cancellationToken)
	{
		ScanOptions options = new ScanOptions { Source = ScanSource.Flatbed, MediaSize = MediaSize.A4 };

		await using IScanJob job = await scanner.StartScanAsync(options, cancellationToken);

		await foreach (ScannedDocument page in job.GetDocumentsAsync(cancellationToken))
		{
			// Whole before it is printed, so a scan that breaks off prints nothing
			using MemoryStream image = new MemoryStream();
			await page.Content.CopyToAsync(image, cancellationToken);
			image.Position = 0;

			return await printer.SubmitAsync(PrintContent.FromJpeg(image), new PrintOptions { JobName = "Copy", MediaSize = MediaSize.A4 }, cancellationToken);
		}

		throw new InvalidOperationException("The scanner gave no page.");
	}

	/// <summary>
	/// Lists the scanners, scans to a PDF, sheet by sheet to another, and to a file for each page, then copies the page
	/// on the glass.
	/// </summary>
	/// <param name="scannerUri">The scanner's address.</param>
	/// <param name="printerUri">The printer's address.</param>
	/// <param name="folder">Where the scans go.</param>
	/// <returns>A task that completes when the copy is sent.</returns>
	public static async Task RunAsync(Uri scannerUri, Uri printerUri, string folder)
	{
		Directory.CreateDirectory(folder);

		await using ServiceProvider services = ScanningDocuments.BuildServiceProvider(scannerUri, printerUri);
		IScannerCatalog scanners = services.GetRequiredService<IScannerCatalog>();
		await ScanningDocuments.ListAsync(scanners, CancellationToken.None);

		IScanner scanner = await scanners.GetScannerAsync("escl:" + scannerUri.AbsoluteUri);
		bool isWhole = await ScanningDocuments.SavePdfAsync(scanner, Path.Combine(folder, "scanned.pdf"), CancellationToken.None);
		Console.WriteLine(isWhole ? "Scanned everything to scanned.pdf." : "Scanned part of it to scanned.pdf.");

		int sheets = await ScanningDocuments.SaveSheetsAsync(scanner, Path.Combine(folder, "sheets.pdf"), ScanningDocuments.HasAnotherSheet, CancellationToken.None);
		Console.WriteLine($"Scanned {sheets} sheet(s) to sheets.pdf.");

		IReadOnlyList<string> pages = await ScanningDocuments.SavePagesAsync(scanner, folder, CancellationToken.None);
		Console.WriteLine($"Saved {pages.Count} page(s).");

		IPrinter printer = await services.GetRequiredService<IPrinterCatalog>().GetPrinterAsync("ipp:" + printerUri.AbsoluteUri);
		IPrintJob copy = await ScanningDocuments.CopyAsync(scanner, printer, CancellationToken.None);
		Console.WriteLine($"Copied as job {copy.Id}.");
	}

	/// <summary>
	/// Asks for the next sheet at the console.
	/// </summary>
	/// <returns>Whether there is one.</returns>
	private static bool HasAnotherSheet()
	{
		Console.Write("For another page, put it on the glass and type y, then Enter. Enter alone ends: ");

		return string.Equals(Console.ReadLine()?.Trim(), "y", StringComparison.OrdinalIgnoreCase);
	}
}
