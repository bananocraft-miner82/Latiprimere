using Latiprimere.Scanning.Resources;

namespace Latiprimere.Scanning;

/// <summary>
/// The exception thrown when a scanner's certificate isn't trusted, so no encrypted connection to it was made.
/// </summary>
/// <remarks>
/// A scanner usually has a certificate it made itself, which no certificate authority vouches for. To trust it, compare
/// <see cref="CertificateFingerprint"/> with the fingerprint the scanner's own web page or control panel shows, and if they
/// match, add it to the adapter's trusted fingerprints.
/// </remarks>
public sealed class ScanCertificateException : ScanException
{
	/// <summary>
	/// Initialises a new instance of the <see cref="ScanCertificateException"/> class with a default message.
	/// </summary>
	public ScanCertificateException()
		: base(ExceptionMessages.CertificateNotTrusted)
	{
	}

	/// <summary>
	/// Initialises a new instance of the <see cref="ScanCertificateException"/> class with the given message.
	/// </summary>
	/// <param name="message">The message that describes the error.</param>
	public ScanCertificateException(string message)
		: base(message)
	{
	}

	/// <summary>
	/// Initialises a new instance of the <see cref="ScanCertificateException"/> class with the given message and cause.
	/// </summary>
	/// <param name="message">The message that describes the error.</param>
	/// <param name="innerException">The exception that caused this exception.</param>
	public ScanCertificateException(string message, Exception innerException)
		: base(message, innerException)
	{
	}

	/// <summary>
	/// Gets the SHA-256 fingerprint of the certificate that was refused, as colon-separated pairs of hexadecimal
	/// digits such as <c>3A:7F:...</c>, or <see langword="null"/> if it isn't known.
	/// </summary>
	public string? CertificateFingerprint { get; init; }

	/// <summary>
	/// Gets the address of the scanner whose certificate was refused, or <see langword="null"/> if it isn't known.
	/// </summary>
	public Uri? ScannerUri { get; init; }
}
