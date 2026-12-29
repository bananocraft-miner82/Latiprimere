namespace Latiprimere.CloudPrinting.Proxy;

/// <summary>
/// How a shared printer stands with the cloud end.
/// </summary>
/// <remarks>
/// More values may be added in a minor version, so treat one you don't know as a printer that isn't connected.
/// </remarks>
public enum SharedPrinterState
{
	/// <summary>It hasn't connected yet since the proxy was started.</summary>
	Connecting = 0,

	/// <summary>It is connected, and collects jobs as they come.</summary>
	Connected = 1,

	/// <summary>The cloud end can't be reached. It is tried again by itself.</summary>
	Unreachable = 2,

	/// <summary>The cloud end refused it, such as for a wrong secret. It is tried again by itself, less often.</summary>
	Refused = 3,

	/// <summary>The proxy has been stopped.</summary>
	Stopped = 4
}
