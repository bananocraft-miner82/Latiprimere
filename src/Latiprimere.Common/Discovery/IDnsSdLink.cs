using System.Net;
using System.Net.Sockets;

namespace Latiprimere;

/// <summary>
/// Asks one network interface's devices questions over IPv4 or IPv6, from a port of its own, and gets their replies.
/// </summary>
internal interface IDnsSdLink : IDisposable
{
	/// <summary>Gets how long to wait before the first question.</summary>
	TimeSpan Delay { get; }

	/// <summary>
	/// Sends a message to every device on the interface's network.
	/// </summary>
	/// <param name="message">The message.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>A task that completes when it has been sent.</returns>
	/// <exception cref="SocketException">It couldn't be sent.</exception>
	Task SendAsync(ReadOnlyMemory<byte> message, CancellationToken cancellationToken);

	/// <summary>
	/// Waits for a message.
	/// </summary>
	/// <param name="buffer">Where to put it.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>Its length and who sent it.</returns>
	/// <exception cref="SocketException">Nothing more can be received, or one message couldn't be.</exception>
	Task<(int Length, IPEndPoint Sender)> ReceiveAsync(Memory<byte> buffer, CancellationToken cancellationToken);

	/// <summary>
	/// Tells whether a reply's sender is one to listen to: a multicast DNS responder on the interface's own network.
	/// </summary>
	/// <param name="sender">The sender.</param>
	/// <returns>Whether it is.</returns>
	bool IsResponder(IPEndPoint sender);
}
