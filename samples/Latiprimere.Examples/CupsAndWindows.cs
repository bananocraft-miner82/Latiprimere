using System;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Latiprimere;
using Latiprimere.Ipp;
using Latiprimere.Windows;
using Microsoft.Extensions.DependencyInjection;

namespace LatiprimereExamples;

/// <summary>
/// The examples from "CUPS servers and the Windows spooler".
/// </summary>
internal static class CupsAndWindows
{
	/// <summary>
	/// Registers CUPS on a print server that asks for a password and uses its own self-signed certificate.
	/// </summary>
	/// <param name="password">The print service account's password, from a secret store.</param>
	/// <param name="serverThumbprint">The SHA-256 thumbprint of the server's certificate, in hexadecimal.</param>
	/// <returns>The service provider, which the caller disposes.</returns>
	public static ServiceProvider BuildServiceProviderForPrintServer(string password, string serverThumbprint)
	{
		ServiceCollection services = new ServiceCollection();

		services.AddLatiprimere();
		services.AddLatiprimereCups(options =>
		{
			options.Server = "printserver.example.com:631";
			options.Credentials = new NetworkCredential("print-service", password);

			// Trust this server's own certificate, and no other
			options.ServerCertificateValidationCallback = (_, certificate, _, _) =>
				certificate is not null
				&& string.Equals(certificate.GetCertHashString(HashAlgorithmName.SHA256), serverThumbprint, StringComparison.OrdinalIgnoreCase);
		});

		return services.BuildServiceProvider();
	}

	/// <summary>
	/// Registers CUPS on a print server that asks for Kerberos, with the process's own ticket.
	/// </summary>
	/// <param name="serverThumbprint">The SHA-256 thumbprint of the server's certificate, in hexadecimal.</param>
	/// <returns>The service provider, which the caller disposes.</returns>
	public static ServiceProvider BuildServiceProviderForKerberosServer(string serverThumbprint)
	{
		ServiceCollection services = new ServiceCollection();

		services.AddLatiprimere();
		services.AddLatiprimereCups(options =>
		{
			options.Server = "printserver.example.com:631";

			// The process's own ticket, from a domain logon or kinit, with every request, over TLS
			options.Kerberos = new KerberosOptions();

			// Trust this server's own certificate, and no other
			options.ServerCertificateValidationCallback = (_, certificate, _, _) =>
				certificate is not null
				&& string.Equals(certificate.GetCertHashString(HashAlgorithmName.SHA256), serverThumbprint, StringComparison.OrdinalIgnoreCase);
		});

		return services.BuildServiceProvider();
	}

	/// <summary>
	/// Registers the Windows spooler so it can also print to printers on print servers the user hasn't connected
	/// to. Only for applications whose printer IDs never come from outside.
	/// </summary>
	/// <returns>The service provider, which the caller disposes.</returns>
	public static ServiceProvider BuildServiceProviderForAnyWindowsPrinter()
	{
		ServiceCollection services = new ServiceCollection();

		services.AddLatiprimere();
		services.AddLatiprimereWindows(options => options.AllowAnyPrinterName = true);
		services.AddLatiprimerePdfium();

		return services.BuildServiceProvider();
	}

	/// <summary>
	/// Registers the Windows spooler so that PDFs, images and text are drawn through drivers as text, shapes and
	/// images rather than as pictures of the pages.
	/// </summary>
	/// <returns>The service provider, which the caller disposes.</returns>
	public static ServiceProvider BuildServiceProviderWithVectorDrawing()
	{
		ServiceCollection services = new ServiceCollection();

		services.AddLatiprimere();
		services.AddLatiprimerePdfium(); // Its documents can draw onto a printer's device context
		services.AddLatiprimereWindows(options => options.PdfRendering = WindowsPdfRendering.Vector);

		return services.BuildServiceProvider();
	}

	/// <summary>
	/// Registers the Windows spooler so that PDF jobs go straight to a queue's printer over IPP when it can be found,
	/// and through the queue's driver otherwise.
	/// </summary>
	/// <returns>The service provider, which the caller disposes.</returns>
	public static ServiceProvider BuildServiceProviderWithPdfOverIpp()
	{
		ServiceCollection services = new ServiceCollection();

		services.AddLatiprimere();
		services.AddLatiprimerePdfium(); // Draws PDFs through drivers, and renders them for printers that can't take PDF
		services.AddLatiprimereWindows(options =>
		{
			options.PrintPdfOverIpp = true;

			// A queue on a Standard TCP/IP port doesn't say where its printer's IPP is
			options.IppPrinterUris["Warehouse Laser"] = new Uri("ipp://192.168.20.15/ipp/print");
		});

		return services.BuildServiceProvider();
	}

	/// <summary>
	/// Registers the Windows spooler so that a queue's PDF jobs go to its printer over IPPS, with the printer's own
	/// certificate pinned and its own password.
	/// </summary>
	/// <param name="fingerprint">The SHA-256 fingerprint of the printer's certificate, from the warning logged while
	/// it isn't trusted, checked against the one its web page shows.</param>
	/// <param name="password">The printer's password, from a secret store.</param>
	/// <returns>The service provider, which the caller disposes.</returns>
	public static ServiceProvider BuildServiceProviderWithPdfOverIpps(string fingerprint, string password)
	{
		ServiceCollection services = new ServiceCollection();

		services.AddLatiprimere();
		services.AddLatiprimerePdfium();
		services.AddLatiprimereWindows(options =>
		{
			options.PrintPdfOverIpp = true;
			options.IppPrinterUris["Finance"] = new Uri("ipps://192.168.20.30:443/ipp/print");

			// The fingerprint the printer's web page shows
			options.IppTrustedCertificateFingerprints.Add(fingerprint);

			// Sent to this printer only, and only over IPPS, never in clear text
			options.IppPrinterCredentials[new Uri("ipps://192.168.20.30:443/ipp/print")] = new NetworkCredential("finance", password);
		});

		return services.BuildServiceProvider();
	}

	/// <summary>
	/// Prints a document to a file with Microsoft Print to PDF, which works in a service with no user interface.
	/// </summary>
	/// <param name="catalog">The printer catalog.</param>
	/// <param name="document">The PDF to print.</param>
	/// <param name="outputPath">The file to write.</param>
	/// <returns>A task that completes when the file has been written.</returns>
	public static async Task SaveWithPrintToPdfAsync(IPrinterCatalog catalog, Stream document, string outputPath)
	{
		IPrinter printer = await catalog.GetPrinterAsync("windows:Microsoft Print to PDF");
		PrintOptions options = new PrintOptions { OutputFile = outputPath };

		IPrintJob job = await printer.SubmitAsync(PrintContent.FromPdf(document), options);

		await foreach (PrintJobStatus status in job.WatchStatusAsync())
		{
			Console.WriteLine(status.State);
		}
	}
}
