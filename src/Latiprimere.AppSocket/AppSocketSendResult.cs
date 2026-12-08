namespace Latiprimere.AppSocket;

/// <summary>
/// How a job's sending ended.
/// </summary>
/// <param name="BytesSent">How many bytes were sent.</param>
/// <param name="ClosedByPrinter">Whether the printer closed the connection, rather than the wait for it running out.</param>
internal readonly record struct AppSocketSendResult(long BytesSent, bool ClosedByPrinter);
