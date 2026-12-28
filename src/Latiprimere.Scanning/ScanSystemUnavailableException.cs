using Latiprimere.Scanning.Resources;

namespace Latiprimere.Scanning;

/// <summary>
/// The exception thrown when a scan system can't be used: no supported scan system is available on the current platform,
/// usually because no Latiprimere scanning adapter has been registered, or a scan system's own service isn't running.
/// </summary>
public sealed class ScanSystemUnavailableException : ScanException
{
	/// <summary>
	/// Initialises a new instance of the <see cref="ScanSystemUnavailableException"/> class with a default message.
	/// </summary>
	public ScanSystemUnavailableException()
		: base(ExceptionMessages.ScanSystemUnavailable)
	{
	}

	/// <summary>
	/// Initialises a new instance of the <see cref="ScanSystemUnavailableException"/> class with the given message.
	/// </summary>
	/// <param name="message">The message that describes the error.</param>
	public ScanSystemUnavailableException(string message)
		: base(message)
	{
	}

	/// <summary>
	/// Initialises a new instance of the <see cref="ScanSystemUnavailableException"/> class with the given message and cause.
	/// </summary>
	/// <param name="message">The message that describes the error.</param>
	/// <param name="innerException">The exception that caused this exception.</param>
	public ScanSystemUnavailableException(string message, Exception innerException)
		: base(message, innerException)
	{
	}
}
