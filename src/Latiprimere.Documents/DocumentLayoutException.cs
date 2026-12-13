namespace Latiprimere.Documents;

/// <summary>
/// The exception thrown when a document can't be laid out: an element that can't be split is taller than a page, or
/// wider than its space, the header and footer leave no room, laying it out would take too much work, or the
/// document runs to more than <see cref="Document.MaxPages"/> pages (ADR 0078, D1 and D9). Its message names the
/// element and its size, so nothing is clipped without a word.
/// </summary>
public sealed class DocumentLayoutException : Exception
{
	/// <summary>
	/// Initialises a new instance of the <see cref="DocumentLayoutException"/> class.
	/// </summary>
	public DocumentLayoutException()
	{
	}

	/// <summary>
	/// Initialises a new instance of the <see cref="DocumentLayoutException"/> class with a message.
	/// </summary>
	/// <param name="message">What couldn't be laid out.</param>
	public DocumentLayoutException(string? message)
		: base(message)
	{
	}

	/// <summary>
	/// Initialises a new instance of the <see cref="DocumentLayoutException"/> class with a message and the
	/// exception that caused it.
	/// </summary>
	/// <param name="message">What couldn't be laid out.</param>
	/// <param name="innerException">The cause.</param>
	public DocumentLayoutException(string? message, Exception? innerException)
		: base(message, innerException)
	{
	}
}
