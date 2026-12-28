using System.Net.Sockets;
using Xunit;

namespace Latiprimere.Common.Tests.Discovery;

public sealed class DnsSdBrowserTests
{
	[Fact]
	public void GivenMulticastDnsPortIsTakenWhenAnotherSearchRunsThenGoesOnWithoutIt()
	{
		// Act
		Exception? exception = Record.Exception(() => DnsSdBrowser.StartOrGoOnWithout(DnsSdBrowserTests.FailToStart, hasOtherSearch: true));

		// Assert
		Assert.Null(exception);
	}

	[Fact]
	public void GivenMulticastDnsPortIsTakenWhenThereIsNoOtherSearchThenThrows()
	{
		// Act and assert
		Assert.Throws<SocketException>(() => DnsSdBrowser.StartOrGoOnWithout(DnsSdBrowserTests.FailToStart, hasOtherSearch: false));
	}

	[Fact]
	public void GivenAnotherKindOfFailureWhenAnotherSearchRunsThenThrows()
	{
		// Act and assert — a fault in the code isn't hidden
		Assert.Throws<InvalidOperationException>(() => DnsSdBrowser.StartOrGoOnWithout(() => throw new InvalidOperationException(), hasOtherSearch: true));
	}

	/// <summary>
	/// Fails as starting does when another program has the port to itself.
	/// </summary>
	private static void FailToStart()
	{
		throw new SocketException((int)SocketError.AddressAlreadyInUse);
	}
}
