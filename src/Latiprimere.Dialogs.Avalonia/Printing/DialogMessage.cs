using Latiprimere.Dialogs.Avalonia.Resources;

namespace Latiprimere.Dialogs.Avalonia.Printing;

/// <summary>
/// What went wrong, in plain words, and in the detail its exception gives (ADR 0096, D8).
/// </summary>
/// <param name="Title">What went wrong.</param>
/// <param name="Detail">More about it, or <see langword="null"/>.</param>
internal sealed record DialogMessage(string Title, string? Detail = null)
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
