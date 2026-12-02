using Latiprimere.Demo.Resources;

namespace Latiprimere.Demo.Presentation;

/// <summary>
/// Says what each of Latiprimere's exceptions means, as ADR 0068's "Errors" table has it, so every page explains
/// failures the same way.
/// </summary>
internal static class ErrorPresenter
{
	/// <summary>
	/// Describes an exception for the user.
	/// </summary>
	/// <param name="exception">The exception.</param>
	/// <returns>Its title and message.</returns>
	public static ErrorInfo Describe(Exception exception)
	{
		ArgumentNullException.ThrowIfNull(exception);

		// The most specific first: each of these is a PrintException too
		return exception switch
		{
			PrintCertificateException certificate => new ErrorInfo(
				DemoStrings.ErrorCertificateTitle,
				certificate.CertificateFingerprint is string fingerprint
					? DemoStrings.FormatErrorCertificateMessage(certificate.Message, fingerprint)
					: certificate.Message),
			PrintAuthenticationException => new ErrorInfo(DemoStrings.ErrorAuthenticationTitle, exception.Message),
			PrinterNotFoundException => new ErrorInfo(DemoStrings.ErrorPrinterGoneTitle, exception.Message),
			PrintSystemUnavailableException => new ErrorInfo(DemoStrings.ErrorNoPrintSystemTitle, DemoStrings.ErrorNoPrintSystemMessage),
			NotSupportedException => new ErrorInfo(DemoStrings.ErrorNotSupportedTitle, exception.Message),
			PrintException { NativeErrorCode: int code } => new ErrorInfo(
				DemoStrings.ErrorPrintTitle,
				DemoStrings.FormatErrorWithNativeCode(exception.Message, code)),
			PrintException => new ErrorInfo(DemoStrings.ErrorPrintTitle, exception.Message),
			_ => new ErrorInfo(DemoStrings.ErrorUnexpectedTitle, exception.Message),
		};
	}
}
