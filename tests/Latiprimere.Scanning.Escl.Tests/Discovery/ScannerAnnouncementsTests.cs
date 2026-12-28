using System.Net;
using Latiprimere.Scanning.Escl.Discovery;
using Xunit;

namespace Latiprimere.Scanning.Escl.Tests.Discovery;

public sealed class ScannerAnnouncementsTests
{
	[Fact]
	public void GivenTheOwnersHpWhenReadThenItsUsableAddressAndItsHttpsOneBesideIt()
	{
		// Arrange — it announced an address it had made up beside one that worked
		DnsSdService plain = ScannerAnnouncementsTests.Create("_uscan._tcp", 8080, "169.254.149.162", "2001:db8::20");
		DnsSdService secure = ScannerAnnouncementsTests.Create("_uscans._tcp", 443, "169.254.149.162", "2001:db8::20");

		// Act
		DiscoveredScanner scanner = Assert.Single(ScannerAnnouncements.ToScanners([secure, plain]));

		// Assert
		Assert.Equal("http://[2001:db8::20]:8080/eSCL", scanner.ScannerUri.AbsoluteUri);
		Assert.Equal("https://[2001:db8::20]/eSCL", scanner.SecureUri?.AbsoluteUri);
		Assert.Equal(("ENVY 5540 series", null, "0000-01"), (scanner.MakeAndModel, scanner.Location, scanner.Uuid));
	}

	[Fact]
	public void GivenAnHttpsAnnouncementFromAnotherHostWhenReadThenItIsntTheScanners()
	{
		// Arrange
		DnsSdService plain = ScannerAnnouncementsTests.Create("_uscan._tcp", 80, "192.168.1.20");
		DnsSdService other = ScannerAnnouncementsTests.Create("_uscans._tcp", 443, "192.168.1.66");

		// Act
		DiscoveredScanner scanner = Assert.Single(ScannerAnnouncements.ToScanners([other, plain]));

		// Assert
		Assert.Equal("192.168.1.20", scanner.ScannerUri.Host);
		Assert.Null(scanner.SecureUri);
	}

	[Theory]
	[InlineData("rs=/scan/eSCL/", "http://192.168.1.20/scan/eSCL")]
	[InlineData("rs=", "http://192.168.1.20/eSCL")]
	[InlineData("vers=2.0", "http://192.168.1.20/eSCL")]
	public void GivenAPathOrNoneWhenReadThenTheAddressHasOne(string entry, string expected)
	{
		// Arrange
		DnsSdService service = ScannerAnnouncementsTests.Create("_uscan._tcp", 80, "192.168.1.20") with { Txt = [entry] };

		// Act
		DiscoveredScanner? scanner = ScannerAnnouncements.Find([service], "OFFICE");

		// Assert
		Assert.Equal(expected, scanner?.ScannerUri.AbsoluteUri);
	}

	[Theory]
	[InlineData("_uscan._tcp", "192.168.1.20", false, true)]
	[InlineData("_uscan._tcp", "192.168.1.20", true, false)]
	[InlineData("_uscans._tcp", "192.168.1.20", true, true)]
	[InlineData("_uscans._tcp", "192.168.1.20", false, false)]
	[InlineData("_uscan._tcp", "127.0.0.1", false, false)]
	public void GivenAnAnnouncementWhenSearchingByNameThenOnlyAUsableOneOfTheKindWantedEndsIt(string serviceType, string address, bool needsHttps, bool expected)
	{
		// Arrange
		DnsSdService service = ScannerAnnouncementsTests.Create(serviceType, 80, address);

		// Act
		bool ends = ScannerAnnouncements.EndsSearch(service, "office", needsHttps);

		// Assert
		Assert.Equal(expected, ends);
		Assert.False(ScannerAnnouncements.EndsSearch(service, "Hall", needsHttps));
	}

	/// <summary>
	/// Creates an announcement, with the keys the owner's HP has.
	/// </summary>
	/// <param name="serviceType">Its type.</param>
	/// <param name="port">Its port.</param>
	/// <param name="addresses">Its addresses.</param>
	/// <returns>The announcement, named "Office".</returns>
	private static DnsSdService Create(string serviceType, int port, params string[] addresses)
	{
		return new DnsSdService
		{
			Instance    = "Office",
			ServiceType = serviceType,
			Port        = port,
			Addresses   = addresses.Select(IPAddress.Parse).ToList(),
			Txt         = ["txtvers=1", "vers=2.5", "ty=ENVY 5540 series", "note=", "UUID=0000-01", "rs=eSCL"]
		};
	}
}
