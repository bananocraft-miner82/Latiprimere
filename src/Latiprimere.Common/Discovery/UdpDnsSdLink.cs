using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace Latiprimere;

/// <summary>
/// Asks a network interface's devices over UDP, from a port the system picks.
/// </summary>
internal sealed class UdpDnsSdLink : IDnsSdLink
{
	/// <summary>
	/// How much later IPv6 asks than IPv4: a device with both often gives only IPv6 addresses in a reply over IPv6, so
	/// its IPv4 ones are best known by then.
	/// </summary>
	internal static readonly TimeSpan Ipv6Delay = TimeSpan.FromMilliseconds(200);

	/// <summary>The port of multicast DNS, which every reply must come from (RFC 6762, section 11).</summary>
	private const int MulticastDnsPort = 5353;

	private readonly Socket socket;                        // Bound to a port of its own, and sends on one interface
	private readonly IPEndPoint destination;               // Every multicast DNS responder
	private readonly IReadOnlyList<IPNetwork> networks;    // The interface's own
	private readonly EndPoint anyone;                      // Tells the socket which kind of address to give

	/// <summary>
	/// Initialises a new instance of the <see cref="UdpDnsSdLink"/> class.
	/// </summary>
	/// <param name="socket">The socket, which this then owns.</param>
	/// <param name="destination">Where to send questions; replies must come from the same port.</param>
	/// <param name="networks">The networks a reply may come from.</param>
	internal UdpDnsSdLink(Socket socket, IPEndPoint destination, IReadOnlyList<IPNetwork> networks)
	{
		this.socket      = socket;
		this.destination = destination;
		this.networks    = networks;
		this.anyone      = new IPEndPoint(UdpDnsSdLink.IsIpv4(socket) ? IPAddress.Any : IPAddress.IPv6Any, 0);
	}

	/// <inheritdoc/>
	public TimeSpan Delay
	{
		get
		{
			return UdpDnsSdLink.IsIpv4(this.socket) ? TimeSpan.Zero : UdpDnsSdLink.Ipv6Delay;
		}
	}

	/// <summary>
	/// Opens what can be opened on each network interface in use, over IPv4 and IPv6.
	/// </summary>
	/// <returns>The links, grouped by interface; none if there are none.</returns>
	internal static List<IReadOnlyList<IDnsSdLink>> OpenAll()
	{
		NetworkInterface[] interfaces;

		try
		{
			interfaces = NetworkInterface.GetAllNetworkInterfaces();
		}
		catch (NetworkInformationException)
		{
			return [];
		}

		return interfaces
			.Where(UdpDnsSdLink.IsInUse)
			.Select(networkInterface => (IReadOnlyList<IDnsSdLink>)new[]
				{
					UdpDnsSdLink.TryOpen(networkInterface, AddressFamily.InterNetwork),
					UdpDnsSdLink.TryOpen(networkInterface, AddressFamily.InterNetworkV6)
				}
				.OfType<IDnsSdLink>()
				.ToList())
			.Where(links => links.Count > 0)
			.ToList();
	}

	/// <inheritdoc/>
	public async Task SendAsync(ReadOnlyMemory<byte> message, CancellationToken cancellationToken)
	{
		await this.socket.SendToAsync(message, this.destination, cancellationToken).ConfigureAwait(false);
	}

	/// <inheritdoc/>
	public async Task<(int Length, IPEndPoint Sender)> ReceiveAsync(Memory<byte> buffer, CancellationToken cancellationToken)
	{
		SocketReceiveFromResult result = await this.socket.ReceiveFromAsync(buffer, this.anyone, cancellationToken).ConfigureAwait(false);

		return (result.ReceivedBytes, (IPEndPoint)result.RemoteEndPoint);
	}

	/// <inheritdoc/>
	public bool IsResponder(IPEndPoint sender)
	{
		ArgumentNullException.ThrowIfNull(sender);

		// The scope says which interface a link-local address is on, and isn't part of the address
		IPAddress address = sender.AddressFamily == AddressFamily.InterNetworkV6
			? new IPAddress(sender.Address.GetAddressBytes())
			: sender.Address;

		return sender.Port == this.destination.Port && this.networks.Any(network => network.Contains(address));
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		this.socket.Dispose();
	}

	/// <summary>
	/// Makes the network an interface's address is on.
	/// </summary>
	/// <param name="address">The address.</param>
	/// <param name="prefixLength">How many of its bits name the network.</param>
	/// <returns>The network.</returns>
	internal static IPNetwork ToNetwork(IPAddress address, int prefixLength)
	{
		ArgumentNullException.ThrowIfNull(address);

		byte[] bytes = address.GetAddressBytes();

		// IPNetwork refuses an address with any of the other bits set
		for (int bit = prefixLength; bit < bytes.Length * 8; bit++)
		{
			bytes[bit / 8] &= (byte)~(0x80 >> (bit % 8));
		}

		return new IPNetwork(new IPAddress(bytes), prefixLength);
	}

	/// <summary>
	/// Tells whether an interface may have devices on its network.
	/// </summary>
	/// <param name="networkInterface">The interface.</param>
	/// <returns>Whether it is up, takes multicast, and isn't this machine's own loopback.</returns>
	private static bool IsInUse(NetworkInterface networkInterface)
	{
		return networkInterface.OperationalStatus == OperationalStatus.Up
			   && networkInterface.NetworkInterfaceType != NetworkInterfaceType.Loopback
			   && networkInterface.SupportsMulticast;
	}

	/// <summary>
	/// Opens a link on one interface.
	/// </summary>
	/// <param name="networkInterface">The interface.</param>
	/// <param name="family">IPv4 or IPv6.</param>
	/// <returns>The link; or <see langword="null"/> if the interface has no such address, or it couldn't be
	/// opened.</returns>
	private static UdpDnsSdLink? TryOpen(NetworkInterface networkInterface, AddressFamily family)
	{
		Socket? socket = null;

		try
		{
			IPInterfaceProperties properties = networkInterface.GetIPProperties();

			List<IPNetwork> networks = properties.UnicastAddresses
				.Where(address => address.Address.AddressFamily == family)
				.Select(address => UdpDnsSdLink.ToNetwork(address.Address, address.PrefixLength))
				.ToList();

			if (networks.Count == 0)
			{
				return null;
			}

			socket = new Socket(family, SocketType.Dgram, ProtocolType.Udp);
			IPEndPoint destination;

			if (family == AddressFamily.InterNetwork)
			{
				int index = properties.GetIPv4Properties().Index;
				socket.Bind(new IPEndPoint(IPAddress.Any, 0));
				socket.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastInterface, IPAddress.HostToNetworkOrder(index));
				destination = new IPEndPoint(IPAddress.Parse("224.0.0.251"), UdpDnsSdLink.MulticastDnsPort);
			}
			else
			{
				int index = properties.GetIPv6Properties().Index;
				socket.Bind(new IPEndPoint(IPAddress.IPv6Any, 0));
				socket.SetSocketOption(SocketOptionLevel.IPv6, SocketOptionName.MulticastInterface, index);
				destination = new IPEndPoint(new IPAddress(IPAddress.Parse("ff02::fb").GetAddressBytes(), index), UdpDnsSdLink.MulticastDnsPort);
			}

			return new UdpDnsSdLink(socket, destination, networks);
		}
		catch (Exception exception) when (exception is SocketException or NetworkInformationException)
		{
			// The interface went away, or doesn't do this kind of address. The others are still asked
			socket?.Dispose();

			return null;
		}
	}

	/// <summary>
	/// Tells whether a socket is for IPv4.
	/// </summary>
	/// <param name="socket">The socket.</param>
	/// <returns>Whether it is, rather than for IPv6.</returns>
	private static bool IsIpv4(Socket socket)
	{
		return socket.AddressFamily == AddressFamily.InterNetwork;
	}
}
