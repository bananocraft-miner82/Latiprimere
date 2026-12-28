using Latiprimere.AppSocket;
using Latiprimere.Cli.Commands;
using Latiprimere.Cli.Resources;
using Latiprimere.Ipp;
using Latiprimere.Preview;
using Latiprimere.Scanning;
using Latiprimere.Scanning.Escl;
using Microsoft.Extensions.DependencyInjection;

namespace Latiprimere.Cli;

/// <summary>
/// A command-line harness for trying Latiprimere: lists printers, shows what they can do, previews and prints
/// files, and scans.
/// </summary>
internal static class Program
{
	/// <summary>The environment variable listing extra IPP printer URIs.</summary>
	private const string IppPrintersVariable = "LATIPRIMERE_IPP_PRINTERS";

	/// <summary>The environment variable listing the addresses of printers reached on port 9100 (AppSocket).</summary>
	private const string SocketPrintersVariable = "LATIPRIMERE_SOCKET_PRINTERS";

	/// <summary>The environment variable listing the SHA-256 fingerprints of printer certificates to trust over IPPS.</summary>
	internal const string IppFingerprintsVariable = "LATIPRIMERE_IPP_FINGERPRINTS";

	/// <summary>The environment variable that turns Kerberos on: 1, or the server's principal (ADR 0086).</summary>
	private const string KerberosVariable = "LATIPRIMERE_KERBEROS";

	/// <summary>The environment variable listing the SHA-256 thumbprints of CUPS server certificates to trust.</summary>
	internal const string CupsFingerprintsVariable = "LATIPRIMERE_CUPS_FINGERPRINTS";

	/// <summary>The environment variable listing extra scanner URIs.</summary>
	private const string ScannersVariable = "LATIPRIMERE_SCANNERS";

	/// <summary>The environment variable listing the SHA-256 fingerprints of scanner certificates to trust over HTTPS.</summary>
	internal const string ScannerFingerprintsVariable = "LATIPRIMERE_SCANNER_FINGERPRINTS";

	/// <summary>
	/// Gets the check of the CUPS server's certificate, once the settings are read, so a failure can give the
	/// thumbprint of one it refused.
	/// </summary>
	internal static CupsServerTrust? CupsTrust { get; private set; }

	/// <summary>
	/// Runs the command named on the command line.
	/// </summary>
	/// <param name="args">The command and its arguments.</param>
	/// <returns>The process exit code.</returns>
	private static async Task<int> Main(string[] args)
	{
		// Register Latiprimere with every platform adapter built so far
		ServiceCollection services = new ServiceCollection();

		services.AddLatiprimere();
		services.AddLatiprimereWindows();
		services.AddLatiprimerePdfium();
		services.AddLatiprimerePreview();
		services.AddLatiprimereScanning();

		// The settings are checked as they are registered, so a bad printer address in the environment fails here
		try
		{
			KerberosOptions? kerberos = Program.ReadKerberos();
			CupsServerTrust cupsTrust = new CupsServerTrust(Program.CupsFingerprintsVariable, Environment.GetEnvironmentVariable(Program.CupsFingerprintsVariable));

			Program.CupsTrust = cupsTrust;

			// A server's own certificate, which CUPS makes unless given another, is trusted once its thumbprint is listed
			services.AddLatiprimereCups(options =>
			{
				options.Kerberos                            = kerberos;
				options.ServerCertificateValidationCallback = cupsTrust.Validate;
			});
			services.AddLatiprimereIpp(options => Program.ConfigureIpp(options, kerberos));
			services.AddLatiprimereAppSocket(Program.ConfigureAppSocket);
			services.AddLatiprimereEscl(Program.ConfigureEscl);
		}
		catch (ArgumentException exception)
		{
			ConsoleOutput.WriteError(CliMessages.InvalidArguments, exception.Message);

			return ExitCodes.InvalidArguments;
		}

		using ServiceProvider serviceProvider = services.BuildServiceProvider();
		IPrinterCatalog catalog = serviceProvider.GetRequiredService<IPrinterCatalog>();
		PrintPreview preview = serviceProvider.GetRequiredService<PrintPreview>();
		IScannerCatalog scanners = serviceProvider.GetRequiredService<IScannerCatalog>();

		// Run the command, reporting print failures as messages rather than stack traces
		try
		{
			return await Program.RunCommandAsync(catalog, preview, scanners, args);
		}
		catch (PrintSystemUnavailableException exception)
		{
			ConsoleOutput.WriteError(CliMessages.PrintingUnavailable, exception.Message);

			return ExitCodes.PrintingUnavailable;
		}
		catch (PrintException exception)
		{
			ConsoleOutput.WritePrintException(exception);

			return ExitCodes.PrintFailed;
		}
		catch (ScanException exception)
		{
			ConsoleOutput.WriteScanException(exception);

			return exception is ScanSystemUnavailableException ? ExitCodes.PrintingUnavailable : ExitCodes.PrintFailed;
		}
		catch (NotSupportedException exception) when (args is [ScanCommand.Name, ..])
		{
			// The scanner can't do what was asked, such as a resolution it hasn't got: the message says what it can
			ConsoleOutput.WriteError(CliMessages.ScanFailed, exception.Message);

			return ExitCodes.PrintFailed;
		}
		catch (NotSupportedException exception)
		{
			// The printer can't take this document, the print system can't print to a file, or a preview can't show it
			ConsoleOutput.WriteError(CliMessages.PrintFailed, exception.Message);

			return ExitCodes.PrintFailed;
		}
		catch (ArgumentException exception)
		{
			// A vendor option the printer doesn't offer, or a Print Ticket that isn't one: the message says what's wrong
			ConsoleOutput.WriteError(CliMessages.InvalidArguments, exception.Message);

			return ExitCodes.InvalidArguments;
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			// A --ticket file, or the file to print, that can't be read
			ConsoleOutput.WriteError(CliMessages.InvalidArguments, CliMessages.FormatFileUnreadable(exception.Message));

			return ExitCodes.InvalidArguments;
		}
	}

	/// <summary>
	/// Configures direct IPP printing: discovery, plus any printer URIs listed (comma-separated) in the
	/// <c>LATIPRIMERE_IPP_PRINTERS</c> environment variable, and the certificates of printers reached over IPPS listed
	/// by SHA-256 fingerprint in <c>LATIPRIMERE_IPP_FINGERPRINTS</c>.
	/// </summary>
	/// <param name="options">The options to configure.</param>
	/// <param name="kerberos">Kerberos for every printer, from <c>LATIPRIMERE_KERBEROS</c>, or <see langword="null"/>.</param>
	/// <exception cref="ArgumentException">A value in the first variable isn't an absolute <c>ipp</c> or <c>ipps</c>
	/// URI. A fingerprint that isn't one is refused as the options are registered.</exception>
	private static void ConfigureIpp(IppNetworkOptions options, KerberosOptions? kerberos)
	{
		// With a principal named, its tokens go only to the printers listed below
		options.Kerberos = kerberos;

		// Printers present certificates they made themselves, so one is trusted only once its fingerprint is listed,
		// checked against the printer's own web page
		string fingerprints = Environment.GetEnvironmentVariable(Program.IppFingerprintsVariable) ?? string.Empty;

		foreach (string fingerprint in fingerprints.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
		{
			options.TrustedCertificateFingerprints.Add(fingerprint);
		}

		string configuredPrinters = Environment.GetEnvironmentVariable(Program.IppPrintersVariable) ?? string.Empty;
		IEnumerable<string> uris = configuredPrinters.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

		foreach (string text in uris)
		{
			if (!Uri.TryCreate(text, UriKind.Absolute, out Uri? uri) || uri.Scheme is not ("ipp" or "ipps"))
			{
				throw new ArgumentException(CliMessages.FormatIppPrinterUriInvalid(Program.IppPrintersVariable, text));
			}

			options.PrinterUris.Add(uri);
		}
	}

	/// <summary>
	/// Reads <c>LATIPRIMERE_KERBEROS</c>: unset, empty or 0 for no Kerberos; 1 to send the process's ticket, for a
	/// principal named from each server's host; or the principal itself, such as <c>HTTP/print.example.com</c>, for a
	/// server reached by IP address. It goes to the CUPS server and to network printers, over IPPS only for those.
	/// </summary>
	/// <returns>The Kerberos options, or <see langword="null"/> for none.</returns>
	/// <exception cref="ArgumentException">The value is neither 0, 1 nor a principal.</exception>
	private static KerberosOptions? ReadKerberos()
	{
		string value = Environment.GetEnvironmentVariable(Program.KerberosVariable)?.Trim() ?? string.Empty;

		if (value is "" or "0")
		{
			return null;
		}

		if (value == "1")
		{
			return new KerberosOptions();
		}

		try
		{
			return new KerberosOptions { ServicePrincipalName = value };
		}
		catch (ArgumentException exception)
		{
			throw new ArgumentException(CliMessages.FormatKerberosValueInvalid(Program.KerberosVariable, value), exception);
		}
	}

	/// <summary>
	/// Configures printing to printers on port 9100: the addresses listed (comma-separated) in the
	/// <c>LATIPRIMERE_SOCKET_PRINTERS</c> environment variable, such as <c>socket://192.168.1.30</c>.
	/// </summary>
	/// <param name="options">The options to configure.</param>
	/// <exception cref="ArgumentException">A value in the variable isn't an absolute <c>socket</c> URI. One with a path
	/// or user name is refused as the options are registered.</exception>
	private static void ConfigureAppSocket(AppSocketOptions options)
	{
		string configuredPrinters = Environment.GetEnvironmentVariable(Program.SocketPrintersVariable) ?? string.Empty;

		foreach (string text in configuredPrinters.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
		{
			if (!Uri.TryCreate(text, UriKind.Absolute, out Uri? uri) || uri.Scheme != "socket")
			{
				throw new ArgumentException(CliMessages.FormatSocketPrinterAddressInvalid(Program.SocketPrintersVariable, text));
			}

			options.Printers.Add(new AppSocketPrinterSettings { Address = uri });
		}
	}

	/// <summary>
	/// Configures scanning over eSCL: discovery, plus the scanners listed (comma-separated) in
	/// <c>LATIPRIMERE_SCANNERS</c>, such as <c>http://192.168.1.20/eSCL</c>, and the certificates of scanners reached
	/// over HTTPS listed by SHA-256 fingerprint in <c>LATIPRIMERE_SCANNER_FINGERPRINTS</c>.
	/// </summary>
	/// <param name="options">The options to configure.</param>
	/// <exception cref="ArgumentException">A value in the first variable isn't an absolute URI. Another scheme, or a
	/// fingerprint that isn't one, is refused as the options are registered.</exception>
	private static void ConfigureEscl(EsclOptions options)
	{
		string fingerprints = Environment.GetEnvironmentVariable(Program.ScannerFingerprintsVariable) ?? string.Empty;

		foreach (string fingerprint in fingerprints.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
		{
			options.TrustedCertificateFingerprints.Add(fingerprint);
		}

		string configuredScanners = Environment.GetEnvironmentVariable(Program.ScannersVariable) ?? string.Empty;

		foreach (string text in configuredScanners.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
		{
			if (!Uri.TryCreate(text, UriKind.Absolute, out Uri? uri) || uri.Scheme is not ("http" or "https"))
			{
				throw new ArgumentException(CliMessages.FormatScannerUriInvalid(Program.ScannersVariable, text));
			}

			options.ScannerUris.Add(uri);
		}
	}

	/// <summary>
	/// Dispatches to the command named by the first argument.
	/// </summary>
	/// <param name="catalog">The printer catalog.</param>
	/// <param name="preview">Opens print previews.</param>
	/// <param name="scanners">The scanner catalog.</param>
	/// <param name="args">The command and its arguments.</param>
	/// <returns>The process exit code.</returns>
	private static Task<int> RunCommandAsync(IPrinterCatalog catalog, PrintPreview preview, IScannerCatalog scanners, string[] args)
	{
		string command = args.Length > 0 ? args[0] : ListCommand.Name;
		string[] commandArguments = args.Skip(1).ToArray();

		return command switch
		{
			ListCommand.Name              => ListCommand.RunAsync(catalog),
			PrintCommand.Name             => PrintCommand.RunAsync(catalog, commandArguments),
			PreviewCommand.Name           => PreviewCommand.RunAsync(catalog, preview, commandArguments),
			PrintTemplateCommand.Name     => PrintTemplateCommand.RunAsync(catalog, commandArguments),
			CapabilitiesCommand.Name      => CapabilitiesCommand.RunAsync(catalog, commandArguments),
			StatusCommand.Name            => StatusCommand.RunAsync(catalog, commandArguments),
			JobsCommand.Name              => JobsCommand.RunAsync(catalog, commandArguments),
			JobCommand.HoldName or JobCommand.ReleaseName or JobCommand.RestartName
										  => JobCommand.RunAsync(catalog, command, commandArguments),
			JobCommand.PriorityName       => JobCommand.RunPriorityAsync(catalog, commandArguments),
			PrintCapabilitiesCommand.Name => PrintCapabilitiesCommand.RunAsync(catalog, commandArguments),
			OutboxCommand.Name            => OutboxCommand.RunAsync(catalog, commandArguments),
			ScannersCommand.Name          => ScannersCommand.RunAsync(scanners),
			ScanCapabilitiesCommand.Name  => ScanCapabilitiesCommand.RunAsync(scanners, commandArguments),
			ScanCommand.Name              => ScanCommand.RunAsync(scanners, commandArguments),
			_                             => Task.FromResult(ConsoleOutput.WriteUsage())
		};
	}
}
