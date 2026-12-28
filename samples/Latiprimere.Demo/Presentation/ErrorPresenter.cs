using Latiprimere.Demo.Resources;
using Latiprimere.Scanning;

namespace Latiprimere.Demo.Presentation;

/// <summary>
/// Says what each of Latiprimere's exceptions means, as ADR 0068's "Errors" table has it, so every page explains
/// failures the same way, and offers what can be done about them: trusting a certificate, or signing in.
/// </summary>
internal static class ErrorPresenter
{
	/// <summary>The CUPS print system's name, whose refused certificates come back without a fingerprint.</summary>
	internal const string CupsPrintSystemName = "CUPS";

	/// <summary>
	/// Describes an exception for the user.
	/// </summary>
	/// <param name="exception">The exception.</param>
	/// <param name="printSystemName">The print system of the printer that failed, such as "IPP", or null if not
	/// known: it chooses where a password or a trusted certificate goes.</param>
	/// <returns>Its title and message, and what can be done about it.</returns>
	public static ErrorInfo Describe(Exception exception, string? printSystemName = null)
	{
		ArgumentNullException.ThrowIfNull(exception);

		// The most specific first: each of these is a PrintException too
		return exception switch
		{
			PrintCertificateException certificate => new ErrorInfo(
				DemoStrings.ErrorCertificateTitle,
				certificate.CertificateFingerprint is string fingerprint && !certificate.Message.Contains(fingerprint, StringComparison.OrdinalIgnoreCase)
					? DemoStrings.FormatErrorCertificateMessage(certificate.Message, fingerprint)
					: certificate.Message,
				new ErrorFix(ErrorFixKind.TrustCertificate, printSystemName, certificate.CertificateFingerprint, certificate.PrinterUri)),
			PrintAuthenticationException => new ErrorInfo(
				DemoStrings.ErrorAuthenticationTitle,
				exception.Message,
				new ErrorFix(ErrorFixKind.SignIn, printSystemName)),
			PrinterNotFoundException => new ErrorInfo(DemoStrings.ErrorPrinterGoneTitle, exception.Message),
			PrinterUnreachableException => new ErrorInfo(DemoStrings.ErrorUnreachableTitle, exception.Message),
			PrintSystemUnavailableException => new ErrorInfo(DemoStrings.ErrorNoPrintSystemTitle, DemoStrings.ErrorNoPrintSystemMessage),
			NotSupportedException => new ErrorInfo(DemoStrings.ErrorNotSupportedTitle, exception.Message),
			PrintException when printSystemName == ErrorPresenter.CupsPrintSystemName && ErrorPresenter.IsSecureConnectionFailure(exception) => new ErrorInfo(
				DemoStrings.ErrorCertificateTitle,
				exception.Message,
				new ErrorFix(ErrorFixKind.TrustCupsCertificate, printSystemName)),
			PrintException { NativeErrorCode: int code } => new ErrorInfo(
				DemoStrings.ErrorPrintTitle,
				DemoStrings.FormatErrorWithNativeCode(exception.Message, code)),
			PrintException => new ErrorInfo(DemoStrings.ErrorPrintTitle, exception.Message),
			ScanCertificateException => new ErrorInfo(DemoStrings.ErrorCertificateTitle, exception.Message),
			ScanException => new ErrorInfo(DemoStrings.ErrorScanTitle, exception.Message),
			_ => new ErrorInfo(DemoStrings.ErrorUnexpectedTitle, exception.Message)
		};
	}

	/// <summary>
	/// Says whether an encrypted connection failed to open, as when the server's certificate was refused: CUPS gives
	/// that as a plain <see cref="PrintException"/>, so the demo looks for its cause.
	/// </summary>
	/// <param name="exception">The exception.</param>
	/// <returns>Whether it did.</returns>
	private static bool IsSecureConnectionFailure(Exception exception)
	{
		for (Exception? cause = exception; cause != null; cause = cause.InnerException)
		{
			if (cause is HttpRequestException { HttpRequestError: HttpRequestError.SecureConnectionError })
			{
				return true;
			}
		}

		return false;
	}
}
