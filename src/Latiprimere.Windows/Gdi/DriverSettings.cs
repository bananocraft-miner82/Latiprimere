namespace Latiprimere.Windows.Gdi;

/// <summary>
/// The DEVMODEs before and after the user changed them in the driver's settings window.
/// </summary>
/// <param name="Start">What a job with none of the typed options would have: the saved DEVMODE or the driver's defaults, with
/// any Print Ticket merged.</param>
/// <param name="Before">What the window started from, with the driver's private data.</param>
/// <param name="After">What the user accepted.</param>
internal sealed record DriverSettings(byte[] Start, byte[] Before, byte[] After);
