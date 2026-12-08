using Latiprimere.AppSocket;

namespace Latiprimere.Demo.Settings;

/// <summary>
/// The demo's settings for printers on port 9100: every property of <see cref="AppSocketOptions"/>, with each
/// printer's address and name.
/// </summary>
/// <remarks>
/// The properties have setters for the JSON reader, as <see cref="PrintSystemSettings"/> explains.
/// </remarks>
internal sealed record AppSocketSettings
{
	/// <summary>Gets or sets the printers, by address.</summary>
	public IReadOnlyList<SocketPrinter> Printers { get; set; } = [];

	/// <summary>Gets or sets the address of the default printer, one of <see cref="Printers"/>, or null for none.</summary>
	public string? DefaultPrinterAddress { get; set; }

	/// <summary>Gets or sets a value indicating whether a printer ID may name any address.</summary>
	public bool AllowAnyPrinterAddress { get; set; }

	/// <summary>Gets or sets the longest wait for a connection to open.</summary>
	public TimeSpan ConnectTimeout { get; set; } = AppSocketOptions.DefaultConnectTimeout;

	/// <summary>Gets or sets how long to keep trying a printer that refuses the connection, as one busy with another computer's job does.</summary>
	public TimeSpan BusyRetryDuration { get; set; } = AppSocketOptions.DefaultBusyRetryDuration;

	/// <summary>Gets or sets the longest a printer may go without taking more of a job.</summary>
	public TimeSpan UploadStallTimeout { get; set; } = AppSocketOptions.DefaultUploadStallTimeout;

	/// <summary>Gets or sets the longest wait for the printer to close the connection once a job is sent.</summary>
	public TimeSpan CloseTimeout { get; set; } = AppSocketOptions.DefaultCloseTimeout;

	/// <summary>Gets or sets a value indicating whether a printer's status is read by opening a connection to it.</summary>
	public bool CheckConnectionForStatus { get; set; } = true;
}
