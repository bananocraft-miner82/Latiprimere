using Latiprimere.Resources;

namespace Latiprimere;

/// <summary>
/// The exception thrown when a printer, or the print server in front of it, couldn't be reached: its name didn't
/// resolve, it refused the connection, or it didn't answer within the connect timeout. No connection opened, so
/// nothing of the job reached it.
/// </summary>
/// <remarks>
/// <para>
/// A printer that is switched off or has dropped off the network fails this way, when it is looked up or when a job is
/// submitted to it. Because nothing reached it, the job can be submitted again later without printing twice. A
/// failure once a connection opened, such as one lost part way through an upload, is a <see cref="PrintException"/>
/// instead, as some of the job may have reached the printer.
/// </para>
/// <para>
/// It is not <see cref="PrinterNotFoundException"/>, which means the printer, server or queue answered and has no
/// printer with that ID, or the ID isn't configured. Because it derives from <see cref="PrintException"/>, a
/// <c>catch</c> for <see cref="PrintException"/> catches it too.
/// </para>
/// </remarks>
public sealed class PrinterUnreachableException : PrintException
{
	/// <summary>
	/// Initialises a new instance of the <see cref="PrinterUnreachableException"/> class with a default message.
	/// </summary>
	public PrinterUnreachableException()
		: base(ExceptionMessages.PrinterUnreachable)
	{
	}

	/// <summary>
	/// Initialises a new instance of the <see cref="PrinterUnreachableException"/> class with the given message.
	/// </summary>
	/// <param name="message">The message that describes the error.</param>
	public PrinterUnreachableException(string message)
		: base(message)
	{
	}

	/// <summary>
	/// Initialises a new instance of the <see cref="PrinterUnreachableException"/> class with the given message and
	/// cause.
	/// </summary>
	/// <param name="message">The message that describes the error.</param>
	/// <param name="innerException">The exception that caused this exception.</param>
	public PrinterUnreachableException(string message, Exception innerException)
		: base(message, innerException)
	{
	}
}
