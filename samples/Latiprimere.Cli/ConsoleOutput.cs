using System.Globalization;
using Latiprimere.Cli.Resources;
using Latiprimere.Scanning;

namespace Latiprimere.Cli;

/// <summary>
/// Writes formatted messages to the console.
/// </summary>
internal static class ConsoleOutput
{
	/// <summary>
	/// Writes a formatted message to standard output.
	/// </summary>
	/// <param name="format">The composite format string.</param>
	/// <param name="arguments">The values to insert.</param>
	internal static void Write(string format, params object?[] arguments)
	{
		Console.WriteLine(string.Format(CultureInfo.CurrentCulture, format, arguments));
	}

	/// <summary>
	/// Writes a formatted message to standard error.
	/// </summary>
	/// <param name="format">The composite format string.</param>
	/// <param name="arguments">The values to insert.</param>
	internal static void WriteError(string format, params object?[] arguments)
	{
		Console.Error.WriteLine(string.Format(CultureInfo.CurrentCulture, format, arguments));
	}

	/// <summary>
	/// Writes a print failure, including the print system's error code if it gave one.
	/// </summary>
	/// <param name="exception">The failure.</param>
	internal static void WritePrintException(PrintException exception)
	{
		ConsoleOutput.WriteError(CliMessages.PrintFailed, exception.Message);

		if (exception.NativeErrorCode is not null)
		{
			ConsoleOutput.WriteError(CliMessages.NativeErrorCode, exception.NativeErrorCode);
		}

		// The library's message names IppNetworkOptions; here, the certificate is trusted through the environment
		if (exception is PrintCertificateException { CertificateFingerprint: { } fingerprint })
		{
			ConsoleOutput.WriteError(CliMessages.TrustCertificateHint, Program.IppFingerprintsVariable, fingerprint);
		}
		else
		{
			ConsoleOutput.WriteCupsCertificateHint(exception);
		}
	}

	/// <summary>
	/// Writes a scanning failure, and how to trust the scanner's certificate if that was why.
	/// </summary>
	/// <param name="exception">The failure.</param>
	internal static void WriteScanException(ScanException exception)
	{
		ConsoleOutput.WriteError(CliMessages.ScanFailed, exception.Message);

		if (exception is ScanCertificateException { CertificateFingerprint: { } fingerprint })
		{
			ConsoleOutput.WriteError(CliMessages.TrustScannerCertificateHint, Program.ScannerFingerprintsVariable, fingerprint);
		}
	}

	/// <summary>
	/// Writes how to trust the CUPS server's certificate, when a failure was its refusal. The library's message names
	/// a callback, which the CLI sets itself from the environment.
	/// </summary>
	/// <param name="exception">The failure.</param>
	internal static void WriteCupsCertificateHint(Exception exception)
	{
		if (Program.CupsTrust?.TakeRefusedThumbprint(exception) is { } thumbprint)
		{
			ConsoleOutput.WriteError(CliMessages.TrustCupsCertificateHint, Program.CupsFingerprintsVariable, thumbprint);
		}
	}

	/// <summary>
	/// Writes the usage text.
	/// </summary>
	/// <returns>The exit code for invalid arguments, so callers can return it directly.</returns>
	internal static int WriteUsage()
	{
		Console.Error.WriteLine(CliMessages.Usage);

		return ExitCodes.InvalidArguments;
	}
}
