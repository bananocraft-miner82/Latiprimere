using Latiprimere.Dialogs.Avalonia.Resources;

namespace Latiprimere.Dialogs.Avalonia.Printing;

/// <summary>
/// Puts what a printer or print system failed with in plain words (ADR 0096, D8).
/// </summary>
internal static class PrintFailure
{
	/// <summary>
	/// Describes a printer or print system that failed.
	/// </summary>
	/// <param name="exception">What it failed with.</param>
	/// <returns>The message.</returns>
	public static DialogMessage Describe(Exception exception)
	{
		ArgumentNullException.ThrowIfNull(exception);

		string title = exception switch
		{
			PrintCertificateException => DialogStrings.FailureCertificate,
			PrintAuthenticationException => DialogStrings.FailureSignIn,
			PrinterNotFoundException => DialogStrings.FailureNotFound,
			PrinterUnreachableException => DialogStrings.FailureUnreachable,
			PrintSystemUnavailableException => DialogStrings.FailureNoPrintSystem,
			NotSupportedException or ArgumentException => DialogStrings.FailureRefused,
			_ => DialogStrings.FailurePrinting
		};

		return new DialogMessage(title, ErrorText.Describe(exception));
	}
}
