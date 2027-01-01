using System.Net;
using System.Net.Sockets;
using System.Reflection;
using Tmds.MDns;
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

	[Fact]
	public void GivenAFoundPrinterWhenTheBrowserSaysItHasGoneThenItIsKept()
	{
		// Arrange — what the browser does to a printer that answers its first query but not its second
		AnnouncementCollector collector = new AnnouncementCollector();
		ServiceBrowser browser = DnsSdBrowser.CreateBrowser(collector);
		ServiceAnnouncement announcement = DnsSdBrowserTests.CreateAnnouncement("Office", "_ipp._tcp", 631);
		DnsSdBrowserTests.Raise(browser, nameof(ServiceBrowser.ServiceAdded), announcement);

		// Act
		DnsSdBrowserTests.Raise(browser, nameof(ServiceBrowser.ServiceRemoved), announcement);

		// Assert
		Assert.Equal("Office", Assert.Single(collector.GetServices()).Instance);
	}

	[Fact]
	public void GivenAFoundPrinterWhenTheBrowserSaysItChangedThenTheChangeIsKept()
	{
		// Arrange
		AnnouncementCollector collector = new AnnouncementCollector();
		ServiceBrowser browser = DnsSdBrowser.CreateBrowser(collector);
		DnsSdBrowserTests.Raise(browser, nameof(ServiceBrowser.ServiceAdded), DnsSdBrowserTests.CreateAnnouncement("Office", "_ipp._tcp", 631));

		// Act
		DnsSdBrowserTests.Raise(browser, nameof(ServiceBrowser.ServiceChanged), DnsSdBrowserTests.CreateAnnouncement("Office", "_ipp._tcp", 8631));

		// Assert
		Assert.Equal(8631, Assert.Single(collector.GetServices()).Port);
	}

	/// <summary>
	/// Raises one of a browser's events, as it does on its own threads. Only the browser can, so its field is read.
	/// </summary>
	/// <param name="browser">The browser.</param>
	/// <param name="eventName">The event.</param>
	/// <param name="announcement">The announcement it is about.</param>
	private static void Raise(ServiceBrowser browser, string eventName, ServiceAnnouncement announcement)
	{
		FieldInfo? field = typeof(ServiceBrowser).GetField(eventName, BindingFlags.Instance | BindingFlags.NonPublic);
		Assert.NotNull(field); // A version of Tmds.MDns that keeps its events otherwise needs another way here

		((EventHandler<ServiceAnnouncementEventArgs>?)field.GetValue(browser))?.Invoke(browser, new ServiceAnnouncementEventArgs(announcement));
	}

	/// <summary>
	/// Creates an announcement, whose values only the browser can set.
	/// </summary>
	/// <param name="instance">The instance name.</param>
	/// <param name="serviceType">The service type.</param>
	/// <param name="port">The port.</param>
	/// <returns>The announcement.</returns>
	private static ServiceAnnouncement CreateAnnouncement(string instance, string serviceType, ushort port)
	{
		ServiceAnnouncement announcement = new ServiceAnnouncement();

		void set(string name, object value)
		{
			typeof(ServiceAnnouncement).GetProperty(name)!.SetValue(announcement, value);
		}

		set(nameof(ServiceAnnouncement.Instance), instance);
		set(nameof(ServiceAnnouncement.Type), serviceType);
		set(nameof(ServiceAnnouncement.Hostname), "printer");
		set(nameof(ServiceAnnouncement.Domain), "local");
		set(nameof(ServiceAnnouncement.Port), port);
		set(nameof(ServiceAnnouncement.Addresses), new List<IPAddress> { IPAddress.Parse("192.168.1.20") });
		set(nameof(ServiceAnnouncement.Txt), new List<string> { "txtvers=1" });

		return announcement;
	}

	/// <summary>
	/// Fails as starting does when another program has the port to itself.
	/// </summary>
	private static void FailToStart()
	{
		throw new SocketException((int)SocketError.AddressAlreadyInUse);
	}
}
