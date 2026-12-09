namespace Latiprimere.Ipp;

/// <summary>
/// A hold asked for by the <c>ipp:job-hold-until</c> vendor option, which the printer would ignore, printing the job at
/// once, or couldn't release (ADR 0077). A <see cref="NotSupportedException"/> to callers; its own type so a Windows
/// queue's IPP route doesn't leave the job to the queue, which ignores <c>ipp:</c> keys and would print it at once.
/// </summary>
internal sealed class VendorHoldNotSupportedException : NotSupportedException
{
	/// <summary>
	/// Initialises a new instance of the <see cref="VendorHoldNotSupportedException"/> class.
	/// </summary>
	public VendorHoldNotSupportedException()
	{
	}

	/// <summary>
	/// Initialises a new instance of the <see cref="VendorHoldNotSupportedException"/> class with a message.
	/// </summary>
	/// <param name="message">The message, naming the printer and the vendor option.</param>
	public VendorHoldNotSupportedException(string message)
		: base(message)
	{
	}

	/// <summary>
	/// Initialises a new instance of the <see cref="VendorHoldNotSupportedException"/> class with a message and the
	/// exception that caused it.
	/// </summary>
	/// <param name="message">The message.</param>
	/// <param name="innerException">The cause.</param>
	public VendorHoldNotSupportedException(string message, Exception innerException)
		: base(message, innerException)
	{
	}
}
