using Latiprimere.Scanning.Resources;

namespace Latiprimere.Scanning;

/// <summary>
/// The exception thrown when a scanner couldn't be reached: its name didn't resolve, it refused the connection, or it
/// didn't answer in time, as one that is off doesn't. No connection opened, so no scan was started.
/// </summary>
/// <remarks>
/// It is not <see cref="ScannerNotFoundException"/>, which means no scanner has the identifier.
/// </remarks>
public sealed class ScannerUnreachableException : ScanException
{
	/// <summary>
	/// Initialises a new instance of the <see cref="ScannerUnreachableException"/> class with a default message.
	/// </summary>
	public ScannerUnreachableException()
		: base(ExceptionMessages.ScannerUnreachable)
	{
	}

	/// <summary>
	/// Initialises a new instance of the <see cref="ScannerUnreachableException"/> class with the given message.
	/// </summary>
	/// <param name="message">The message that describes the error.</param>
	public ScannerUnreachableException(string message)
		: base(message)
	{
	}

	/// <summary>
	/// Initialises a new instance of the <see cref="ScannerUnreachableException"/> class with the given message and cause.
	/// </summary>
	/// <param name="message">The message that describes the error.</param>
	/// <param name="innerException">The exception that caused this exception.</param>
	public ScannerUnreachableException(string message, Exception innerException)
		: base(message, innerException)
	{
	}
}
