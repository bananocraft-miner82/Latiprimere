using Latiprimere.Scanning.Resources;

namespace Latiprimere.Scanning;

/// <summary>
/// The exception thrown when a scanner needs a user name and password, or doesn't accept the ones it was given.
/// </summary>
/// <remarks>
/// <see cref="ScanException.NativeErrorCode"/> holds the HTTP status the scanner answered with, such as 401.
/// </remarks>
public sealed class ScanAuthenticationException : ScanException
{
	/// <summary>
	/// Initialises a new instance of the <see cref="ScanAuthenticationException"/> class with a default message.
	/// </summary>
	public ScanAuthenticationException()
		: base(ExceptionMessages.AuthenticationRequired)
	{
	}

	/// <summary>
	/// Initialises a new instance of the <see cref="ScanAuthenticationException"/> class with the given message.
	/// </summary>
	/// <param name="message">The message that describes the error.</param>
	public ScanAuthenticationException(string message)
		: base(message)
	{
	}

	/// <summary>
	/// Initialises a new instance of the <see cref="ScanAuthenticationException"/> class with the given message and cause.
	/// </summary>
	/// <param name="message">The message that describes the error.</param>
	/// <param name="innerException">The exception that caused this exception.</param>
	public ScanAuthenticationException(string message, Exception innerException)
		: base(message, innerException)
	{
	}
}
