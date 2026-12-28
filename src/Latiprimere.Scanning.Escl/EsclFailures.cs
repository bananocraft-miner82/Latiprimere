using Latiprimere.Scanning.Escl.Protocol;
using Latiprimere.Scanning.Escl.Resources;

namespace Latiprimere.Scanning.Escl;

/// <summary>
/// Creates the failures of a scan that a scanner's status explains.
/// </summary>
internal static class EsclFailures
{
	/// <summary>
	/// Creates the failure of a scan: for paper stuck in the feeder, or a stopped scanner, if the scanner says so.
	/// </summary>
	/// <param name="scannerUri">The scanner's normalised address.</param>
	/// <param name="status">Its status.</param>
	/// <param name="isFromFeeder">Whether the scan is from the feeder.</param>
	/// <param name="message">The message, unless paper is stuck.</param>
	/// <param name="answered">The HTTP status it answered with, if that was how it failed.</param>
	/// <returns>What to throw.</returns>
	internal static ScanException FromStatus(Uri scannerUri, EsclStatus status, bool isFromFeeder, string message, int? answered)
	{
		return isFromFeeder && status.FeederState == ScanFeederState.Jammed
			? new ScanException(ExceptionMessages.FormatFeederJammed(scannerUri)) { Reason = ScanFailureReason.FeederJam, NativeErrorCode = answered }
			: new ScanException(message)
			{
				Reason          = status.State == ScannerState.Stopped ? ScanFailureReason.ScannerStopped : ScanFailureReason.Unknown,
				NativeErrorCode = answered
			};
	}

	/// <summary>
	/// Creates the failure of a scan the scanner is too busy for.
	/// </summary>
	/// <param name="scannerUri">The scanner's normalised address.</param>
	/// <param name="answered">The HTTP status it answered with.</param>
	/// <returns>What to throw.</returns>
	internal static ScanException Busy(Uri scannerUri, int answered)
	{
		return new ScanException(ExceptionMessages.FormatScannerBusy(scannerUri)) { Reason = ScanFailureReason.ScannerBusy, NativeErrorCode = answered };
	}
}
