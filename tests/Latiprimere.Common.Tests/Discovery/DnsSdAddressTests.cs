using System.Net;
using Xunit;

namespace Latiprimere.Common.Tests.Discovery;

/// <summary>
/// The addresses an announcement may give, for any scheme. Direct IPP's own tests cover them for printers.
/// </summary>
public sealed class DnsSdAddressTests
{
	[Theory]
	[InlineData("http", 80, "eSCL", "http://192.168.1.20/eSCL")]
	[InlineData("https", 443, "/eSCL", "https://192.168.1.20/eSCL")]
	[InlineData("https", 9096, "eSCL", "https://192.168.1.20:9096/eSCL")]
	public void GivenAnAnnouncedAddressWhenUriCreatedThenItHasTheSchemePortAndPath(string scheme, int port, string path, string expected)
	{
		// Arrange
		DnsSdService service = DnsSdAddressTests.CreateService(port, "192.168.1.20");

		// Act
		Uri? uri = DnsSdAddress.TryCreateUri(service, scheme, path);

		// Assert
		Assert.Equal(new Uri(expected), uri);
	}

	[Theory]
	[InlineData("127.0.0.1")]
	[InlineData("169.254.169.254")]
	[InlineData("::1")]
	[InlineData("224.0.0.1")]
	public void GivenAnAddressNoDeviceHasWhenUriCreatedThenNone(string address)
	{
		// Arrange
		DnsSdService service = DnsSdAddressTests.CreateService(80, address);

		// Act
		Uri? uri = DnsSdAddress.TryCreateUri(service, "http", "eSCL");

		// Assert — nor by its name, which could resolve to the same
		Assert.Null(uri);
	}

	[Theory]
	[InlineData("http://[2001:db8::20]/eSCL", "169.254.149.162", "2001:db8::20")]
	[InlineData("http://192.168.1.20/eSCL", "169.254.149.162", "192.168.1.20", "2001:db8::20")]
	[InlineData("http://169.254.149.162/eSCL", "fe80::1", "169.254.149.162")]
	[InlineData("http://192.168.1.20/eSCL", "2001:db8::20", "192.168.1.20")]
	public void GivenAnAddressTheDeviceMadeUpWhenUriCreatedThenItIsUsedOnlyWithoutAnother(string expected, params string[] addresses)
	{
		// Arrange
		DnsSdService service = DnsSdAddressTests.CreateService(80, addresses);

		// Act
		Uri? uri = DnsSdAddress.TryCreateUri(service, "http", "eSCL");

		// Assert
		Assert.Equal(new Uri(expected), uri);
	}

	[Theory]
	[InlineData(0)]
	[InlineData(-1)]
	[InlineData(65536)]
	public void GivenAPortThatIsntOneWhenUriCreatedThenNone(int port)
	{
		// Arrange
		DnsSdService service = DnsSdAddressTests.CreateService(port, "192.168.1.20");

		// Act
		Uri? uri = DnsSdAddress.TryCreateUri(service, "http", "eSCL");

		// Assert
		Assert.Null(uri);
	}

	[Theory]
	[InlineData("scanner.local", "http://scanner.local/eSCL")]
	[InlineData("scanner.example.com", null)]
	[InlineData("localhost", null)]
	[InlineData("a@b.local", null)]
	public void GivenOnlyAHostNameWhenUriCreatedThenOnlyALocalNameIsUsed(string hostname, string? expected)
	{
		// Arrange
		DnsSdService service = DnsSdAddressTests.CreateService(80) with { Hostname = hostname };

		// Act
		Uri? uri = DnsSdAddress.TryCreateUri(service, "http", "eSCL");

		// Assert
		Assert.Equal(expected is null ? null : new Uri(expected), uri);
	}

	/// <summary>
	/// Creates a scanner's announcement.
	/// </summary>
	/// <param name="port">Its port.</param>
	/// <param name="addresses">Its addresses.</param>
	/// <returns>The announcement.</returns>
	private static DnsSdService CreateService(int port, params string[] addresses)
	{
		return new DnsSdService
		{
			Instance    = "Office Scanner",
			ServiceType = "_uscan._tcp",
			Hostname    = "scanner.local",
			Port        = port,
			Addresses   = addresses.Select(IPAddress.Parse).ToList()
		};
	}
}
