namespace Latiprimere.Testing.Fakes;

/// <summary>
/// How a <see cref="FakeSocketPrinter"/> behaves.
/// </summary>
public sealed record FakeSocketPrinterOptions
{
	/// <summary>Gets how it ends a connection once the client has sent everything.</summary>
	public FakeSocketClose Close { get; init; } = FakeSocketClose.Close;

	/// <summary>Gets bytes it sends unasked when a connection opens, as some ESC/POS printers send status.</summary>
	public byte[]? Greeting { get; init; }

	/// <summary>Gets a value indicating whether reading starts held back.</summary>
	public bool PauseReading { get; init; }

	/// <summary>Gets the size of each connection's receive buffer, small so a stall shows soon.</summary>
	public int ReceiveBufferSize { get; init; } = 64 * 1024;
}
