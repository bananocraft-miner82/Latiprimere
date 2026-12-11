using Xunit;

namespace Latiprimere.AppSocket.Tests;

public sealed class AppSocketAddressTests
{
	[Theory]
	[InlineData("socket://192.168.1.30", "socket://192.168.1.30:9100", "192.168.1.30", 9100)]
	[InlineData("socket://192.168.1.30/", "socket://192.168.1.30:9100", "192.168.1.30", 9100)]
	[InlineData("socket://Labels.Example.COM:9101", "socket://labels.example.com:9101", "labels.example.com", 9101)]
	[InlineData("SOCKET://printer:9100", "socket://printer:9100", "printer", 9100)]
	[InlineData("socket://[fe80::1]", "socket://[fe80::1]:9100", "fe80::1", 9100)]
	[InlineData("socket://[2001:db8::5]:9102", "socket://[2001:db8::5]:9102", "2001:db8::5", 9102)]
	public void GivenASocketUriWhenParsedThenItsIdentifierHostAndPortAreRead(string uri, string expectedId, string expectedHost, int expectedPort)
	{
		// Arrange — uri is the address as given (provided by InlineData above)

		// Act
		bool isAddress = AppSocketAddress.TryParse(new Uri(uri), out AppSocketAddress? address);

		// Assert
		Assert.True(isAddress);
		Assert.Equal(expectedId, address!.Id);
		Assert.Equal(expectedHost, address.Host);
		Assert.Equal(expectedPort, address.Port);
		Assert.Equal(expectedId["socket://".Length..], address.DisplayName);
	}

	[Theory]
	[InlineData("ipp://192.168.1.30/ipp/print")]
	[InlineData("socket://192.168.1.30/raw")]
	[InlineData("socket://192.168.1.30?queue=1")]
	[InlineData("socket://192.168.1.30#top")]
	[InlineData("socket://user:secret@192.168.1.30")]
	[InlineData("socket://192.168.1.30:0")]
	public void GivenAUriThatIsNotJustAHostAndPortWhenParsedThenItIsNotAnAddress(string uri)
	{
		// Arrange — uri has another scheme, or something an address can't have (provided by InlineData above)

		// Act
		bool isAddress = AppSocketAddress.TryParse(new Uri(uri), out AppSocketAddress? address);

		// Assert
		Assert.False(isAddress);
		Assert.Null(address);
	}

	[Fact]
	public void GivenARelativeUriWhenParsedThenItIsNotAnAddress()
	{
		// Arrange
		Uri uri = new Uri("labels/9100", UriKind.Relative);

		// Act
		bool isAddress = AppSocketAddress.TryParse(uri, out _);

		// Assert
		Assert.False(isAddress);
	}

	[Theory]
	[InlineData("socket://10.0.0.5:9100", "socket://10.0.0.5:9100")]
	[InlineData("socket://10.0.0.5", "socket://10.0.0.5:9100")]
	[InlineData("Socket://LABELS:9100", "socket://labels:9100")]
	public void GivenAnIdentifierWhenParsedThenTheSameAddressIsRead(string printerId, string expectedId)
	{
		// Arrange — printerId as an application might give it (provided by InlineData above)

		// Act
		bool isAddress = AppSocketAddress.TryParse(printerId, out AppSocketAddress? address);

		// Assert
		Assert.True(isAddress);
		Assert.Equal(expectedId, address!.Id);
	}

	[Theory]
	[InlineData("ipp:ipp://10.0.0.5/ipp/print")]
	[InlineData("windows:Labels")]
	[InlineData("socket:")]
	[InlineData("")]
	public void GivenAnotherPrintSystemsIdentifierWhenParsedThenItIsNotAnAddress(string printerId)
	{
		// Arrange — printerId belongs elsewhere (provided by InlineData above)

		// Act
		bool isAddress = AppSocketAddress.TryParse(printerId, out _);

		// Assert
		Assert.False(isAddress);
	}
}
