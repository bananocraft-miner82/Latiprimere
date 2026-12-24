namespace Latiprimere.Ipp;

/// <summary>
/// A PIN, an account, banner pages or what the pages hold that the printer would ignore (ADR 0084). A
/// <see cref="NotSupportedException"/> to callers; its own type so a Windows queue's IPP route doesn't leave the job to
/// the queue, which can't apply them either, and would print it at once or charge it to no one (D1).
/// </summary>
internal sealed class OfficeSettingNotSupportedException : NotSupportedException
{
	/// <summary>
	/// Initialises a new instance of the <see cref="OfficeSettingNotSupportedException"/> class.
	/// </summary>
	public OfficeSettingNotSupportedException()
	{
	}

	/// <summary>
	/// Initialises a new instance of the <see cref="OfficeSettingNotSupportedException"/> class with a message.
	/// </summary>
	/// <param name="message">The message, naming the printer and the setting.</param>
	public OfficeSettingNotSupportedException(string message)
		: base(message)
	{
	}

	/// <summary>
	/// Initialises a new instance of the <see cref="OfficeSettingNotSupportedException"/> class with a message and the
	/// exception that caused it.
	/// </summary>
	/// <param name="message">The message.</param>
	/// <param name="innerException">The cause.</param>
	public OfficeSettingNotSupportedException(string message, Exception innerException)
		: base(message, innerException)
	{
	}
}
