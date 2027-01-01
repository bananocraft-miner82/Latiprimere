using Latiprimere.Scanning.Resources;

namespace Latiprimere.Scanning;

/// <summary>
/// The exception thrown when a requested scanner does not exist.
/// </summary>
public sealed class ScannerNotFoundException : ScanException
{
	/// <summary>
	/// Initialises a new instance of the <see cref="ScannerNotFoundException"/> class with a default message.
	/// </summary>
	public ScannerNotFoundException()
		: base(ExceptionMessages.ScannerNotFound)
	{
	}

	/// <summary>
	/// Initialises a new instance of the <see cref="ScannerNotFoundException"/> class with the given message.
	/// </summary>
	/// <param name="message">The message that describes the error.</param>
	public ScannerNotFoundException(string message)
		: base(message)
	{
	}

	/// <summary>
	/// Initialises a new instance of the <see cref="ScannerNotFoundException"/> class with the given message and cause.
	/// </summary>
	/// <param name="message">The message that describes the error.</param>
	/// <param name="innerException">The exception that caused this exception.</param>
	public ScannerNotFoundException(string message, Exception innerException)
		: base(message, innerException)
	{
	}

	/// <summary>
	/// Gets the identifier of the scanner that was not found, if known.
	/// </summary>
	public string? ScannerId { get; init; }

	/// <summary>
	/// Creates an exception for a scanner identifier that was not found, with a standard message.
	/// </summary>
	/// <param name="scannerId">The identifier of the scanner that was not found.</param>
	/// <returns>The exception, ready to throw.</returns>
	/// <exception cref="ArgumentNullException"><paramref name="scannerId"/> is <see langword="null"/>.</exception>
	/// <remarks>The message leaves out the user name and password of an address in the identifier, as messages are
	/// often logged; <see cref="ScannerId"/> keeps it as given.</remarks>
	public static ScannerNotFoundException FromScannerId(string scannerId)
	{
		ArgumentNullException.ThrowIfNull(scannerId);

		string message = ExceptionMessages.FormatScannerNotFoundWithId(PrinterIdRedaction.WithoutUserInfo(scannerId));

		return new ScannerNotFoundException(message)
		{
			ScannerId = scannerId
		};
	}
}
