using Latiprimere.Scanning.Resources;

namespace Latiprimere.Scanning;

/// <summary>
/// The exception thrown when a scanning operation fails. Base class of every exception Latiprimere throws for
/// scanning.
/// </summary>
/// <remarks>
/// It isn't a <see cref="PrintException"/>, so an application that prints and scans tells the two apart.
/// </remarks>
public class ScanException : Exception
{
	/// <summary>
	/// Initialises a new instance of the <see cref="ScanException"/> class with a default message.
	/// </summary>
	public ScanException()
		: base(ExceptionMessages.ScanFailed)
	{
	}

	/// <summary>
	/// Initialises a new instance of the <see cref="ScanException"/> class with the given message.
	/// </summary>
	/// <param name="message">The message that describes the error.</param>
	public ScanException(string message)
		: base(message)
	{
	}

	/// <summary>
	/// Initialises a new instance of the <see cref="ScanException"/> class with the given message and cause.
	/// </summary>
	/// <param name="message">The message that describes the error.</param>
	/// <param name="innerException">The exception that caused this exception.</param>
	public ScanException(string message, Exception innerException)
		: base(message, innerException)
	{
	}

	/// <summary>
	/// Gets why the scan failed, where it is something to act on, such as an empty feeder.
	/// </summary>
	public ScanFailureReason Reason { get; init; } = ScanFailureReason.Unknown;

	/// <summary>
	/// Gets the error code the scanner gave, such as an HTTP status code, or <see langword="null"/> if none applies.
	/// </summary>
	public int? NativeErrorCode { get; init; }
}
