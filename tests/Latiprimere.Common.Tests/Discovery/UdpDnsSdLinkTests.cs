using System.Net;
using System.Net.Sockets;
using Xunit;

namespace Latiprimere.Common.Tests.Discovery;

public sealed class UdpDnsSdLinkTests
{
	[Fact]
	public async Task GivenADeviceOnThisMachineWhenSearchedOverUdpThenFound()
	{
		// Arrange — real sockets, on loopback only
		using Socket device = UdpDnsSdLinkTests.OpenOnLoopback();
		Socket asking = UdpDnsSdLinkTests.OpenOnLoopback();
		UdpDnsSdLink link = new UdpDnsSdLink(asking, (IPEndPoint)device.LocalEndPoint!, [IPNetwork.Parse("127.0.0.0/8")]);
		AnnouncementCollector collector = new AnnouncementCollector(_ => true);
		Task answered = UdpDnsSdLinkTests.AnswerOnceAsync(device, TestContext.Current.CancellationToken);

		// Act
		await using DirectSearch search = new DirectSearch(["_ipp._tcp"], collector, [link], TimeSpan.FromHours(1));
		await collector.WantedServiceFound.WaitAsync(TimeSpan.FromSeconds(20), TestContext.Current.CancellationToken);
		await answered;

		// Assert
		Assert.Equal("Office", Assert.Single(collector.GetServices()).Instance);
	}

	[Theory]
	[InlineData("192.168.1.77", 24, "192.168.1.0/24")]
	[InlineData("10.20.30.40", 12, "10.16.0.0/12")]
	[InlineData("10.20.30.40", 32, "10.20.30.40/32")]
	[InlineData("10.20.30.40", 0, "0.0.0.0/0")]
	[InlineData("fe80::1234%7", 64, "fe80::/64")]
	[InlineData("2001:db8::ffff", 121, "2001:db8::ff80/121")]
	public void GivenAnInterfacesAddressWhenItsNetworkIsMadeThenOnlyThePrefixIsKept(string address, int prefixLength, string expected)
	{
		// Act
		IPNetwork network = UdpDnsSdLink.ToNetwork(IPAddress.Parse(address), prefixLength);

		// Assert
		Assert.Equal(IPNetwork.Parse(expected), network);
	}

	[Theory]
	[InlineData("192.168.1.20", 5353, true)]
	[InlineData("192.168.1.20", 5354, false)]
	[InlineData("192.168.2.20", 5353, false)]
	[InlineData("203.0.113.9", 5353, false)]
	public void GivenAnIpv4SenderWhenCheckedThenOnlyAResponderOnThisNetworkCounts(string address, int port, bool expected)
	{
		// Arrange
		using UdpDnsSdLink link = new UdpDnsSdLink
		(
			new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp),
			new IPEndPoint(IPAddress.Parse("224.0.0.251"), 5353),
			[IPNetwork.Parse("192.168.1.0/24")]
		);

		// Act
		bool isResponder = link.IsResponder(new IPEndPoint(IPAddress.Parse(address), port));

		// Assert
		Assert.Equal(expected, isResponder);
		Assert.Equal(TimeSpan.Zero, link.Delay);
	}

	[Theory]
	[InlineData("fe80::20%9", true)]
	[InlineData("2001:db8::20", false)]
	public void GivenAnIpv6SenderWhenCheckedThenItsScopeIsNoPartOfItsNetwork(string address, bool expected)
	{
		Assert.SkipUnless(Socket.OSSupportsIPv6, "This machine has no IPv6.");

		// Arrange
		using UdpDnsSdLink link = new UdpDnsSdLink
		(
			new Socket(AddressFamily.InterNetworkV6, SocketType.Dgram, ProtocolType.Udp),
			new IPEndPoint(IPAddress.Parse("ff02::fb"), 5353),
			[IPNetwork.Parse("fe80::/64")]
		);

		// Act
		bool isResponder = link.IsResponder(new IPEndPoint(IPAddress.Parse(address), 5353));

		// Assert — and IPv6 waits, so a device's IPv4 addresses are known by then
		Assert.Equal(expected, isResponder);
		Assert.Equal(UdpDnsSdLink.Ipv6Delay, link.Delay);
	}

	/// <summary>
	/// Opens a socket only this machine can reach.
	/// </summary>
	/// <returns>The socket.</returns>
	private static Socket OpenOnLoopback()
	{
		Socket socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
		socket.Bind(new IPEndPoint(IPAddress.Loopback, 0));

		return socket;
	}

	/// <summary>
	/// Answers one question as a printer would.
	/// </summary>
	/// <param name="device">The printer's socket.</param>
	/// <param name="cancellationToken">A token to stop.</param>
	/// <returns>A task that completes when it has.</returns>
	private static async Task AnswerOnceAsync(Socket device, CancellationToken cancellationToken)
	{
		byte[] question = new byte[1500];
		SocketReceiveFromResult received = await device.ReceiveFromAsync(question, new IPEndPoint(IPAddress.Any, 0), cancellationToken);
		byte[] reply = new ReplyBuilder(ScriptedLink.IdOf(question)).Service("Office", "_ipp._tcp", "printer", 631, "192.168.1.20").Build();
		await device.SendToAsync(reply, received.RemoteEndPoint, cancellationToken);
	}
}
