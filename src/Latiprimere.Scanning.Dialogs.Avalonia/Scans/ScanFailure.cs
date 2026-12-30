using Latiprimere.Scanning.Dialogs.Avalonia.Resources;

namespace Latiprimere.Scanning.Dialogs.Avalonia.Scans;

/// <summary>
/// Puts what a scanner or scan system failed with in plain words, and says what to do about it (ADR 0099, D6).
/// </summary>
internal static class ScanFailure
{
	/// <summary>
	/// Describes a scanner or scan system that failed.
	/// </summary>
	/// <param name="exception">What it failed with.</param>
	/// <returns>The message.</returns>
	public static DialogMessage Describe(Exception exception)
	{
		ArgumentNullException.ThrowIfNull(exception);

		// These say all there is, so the exception's own text, always in English, is left out
		switch ((exception as ScanException)?.Reason)
		{
			case ScanFailureReason.ScannerBusy:
				return new DialogMessage(ScanDialogStrings.FailureBusy, ScanDialogStrings.FailureBusyDetail);

			case ScanFailureReason.FeederEmpty:
				return new DialogMessage(ScanDialogStrings.FailureFeederEmpty, ScanDialogStrings.FailureFeederEmptyDetail);

			case ScanFailureReason.FeederJam:
				return new DialogMessage(ScanDialogStrings.FailureJam, ScanDialogStrings.FailureJamDetail);

			case ScanFailureReason.ScannerStopped:
				return new DialogMessage(ScanDialogStrings.FailureStopped, ScanDialogStrings.FailureStoppedDetail);

			case ScanFailureReason.Canceled:
				return new DialogMessage(ScanDialogStrings.FailureCanceled);
		}

		string title = exception switch
		{
			ScanCertificateException => ScanDialogStrings.FailureCertificate,
			ScanAuthenticationException => ScanDialogStrings.FailureSignIn,
			ScannerNotFoundException => ScanDialogStrings.FailureNotFound,
			ScannerUnreachableException => ScanDialogStrings.FailureUnreachable,
			ScanSystemUnavailableException => ScanDialogStrings.FailureNoScanSystem,
			NotSupportedException or ArgumentException => ScanDialogStrings.FailureRefused,
			_ => ScanDialogStrings.FailureScanning
		};

		return new DialogMessage(title, ErrorText.Describe(exception));
	}
}
