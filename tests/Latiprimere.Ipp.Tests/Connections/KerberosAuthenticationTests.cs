using System.Net;
using System.Net.Security;
using Latiprimere.Ipp.Connections;
using Latiprimere.Ipp.Tests.Fakes;
using Xunit;

namespace Latiprimere.Ipp.Tests.Connections;

public sealed class KerberosAuthenticationTests
{
	private static readonly Uri RequestUri = new Uri("https://Print.Example.com:631/printers/Office");

	[Theory]
	[InlineData("HTTP/print.example.com")]
	[InlineData("HTTP/print.example.com@EXAMPLE.COM")]
	[InlineData("ipp/printer-7")]
	public void GivenServiceAndHostWhenPrincipalSetThenKeepsIt(string principal)
	{
		// Arrange — principal is the value given (provided by InlineData above)
		KerberosOptions options = new KerberosOptions();

		// Act
		options.ServicePrincipalName = principal;

		// Assert
		Assert.Equal(principal, options.ServicePrincipalName);
	}

	[Theory]
	[InlineData("")]
	[InlineData(" ")]
	[InlineData("HTTP")]
	[InlineData("/print.example.com")]
	[InlineData("HTTP/")]
	[InlineData(" HTTP/print.example.com")]
	public void GivenNoServiceOrHostWhenPrincipalSetThenThrowsArgumentException(string principal)
	{
		// Arrange — principal is the value given (provided by InlineData above)
		KerberosOptions options = new KerberosOptions();

		// Act
		Action set = () => options.ServicePrincipalName = principal;

		// Assert
		ArgumentException exception = Assert.Throws<ArgumentException>(set);
		Assert.Contains("isn't a service principal", exception.Message, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenNullWhenPrincipalSetThenNamesItFromTheAddress()
	{
		// Arrange
		KerberosOptions options = new KerberosOptions { ServicePrincipalName = "HTTP/print.example.com" };

		// Act
		options.ServicePrincipalName = null;

		// Assert
		Assert.Null(options.ServicePrincipalName);
	}

	[Theory]
	[InlineData("ipp://192.168.1.20:631/ipp/print", "is an IP address")]
	[InlineData("ipp://[fe80::1]:631/ipp/print", "is an IP address")]
	[InlineData("ipp://printer.local:631/ipp/print", "has a .local name")]
	[InlineData("ipp://printer.local.:631/ipp/print", "has a .local name")]
	public void GivenAddressWithoutNameWhenTargetCheckedWithoutPrincipalThenThrowsArgumentException(string uri, string expected)
	{
		// Arrange — uri is the server's address, and expected what the message says (provided by InlineData above)
		Uri serverUri = new Uri(uri);

		// Act
		Action check = () => KerberosAuthentication.ValidateTarget(servicePrincipalName: null, serverUri, "options");

		// Assert
		ArgumentException exception = Assert.Throws<ArgumentException>(check);
		Assert.Contains(expected, exception.Message, StringComparison.Ordinal);
		Assert.Contains("ServicePrincipalName", exception.Message, StringComparison.Ordinal);
		Assert.Equal("options", exception.ParamName);
	}

	[Theory]
	[InlineData("ipp://192.168.1.20:631/ipp/print", "HTTP/print.example.com")]
	[InlineData("ipp://print.example.com:631/ipp/print", null)]
	[InlineData("ipp://localhost:631/ipp/print", null)]
	public void GivenNameOrPrincipalWhenTargetCheckedThenAcceptsIt(string uri, string? principal)
	{
		// Arrange — uri is the server's address, and principal the one given (provided by InlineData above)
		Uri serverUri = new Uri(uri);

		// Act
		Exception? exception = Record.Exception(() => KerberosAuthentication.ValidateTarget(principal, serverUri, "options"));

		// Assert
		Assert.Null(exception);
	}

	[Fact]
	public void GivenNoPrincipalWhenTokenMadeThenAsksForHttpAndTheHostInLowerCase()
	{
		// Arrange
		FakeKerberosTokenMaker maker = new FakeKerberosTokenMaker();
		KerberosAuthentication kerberos = new KerberosAuthentication(servicePrincipalName: null, credentials: null, maker);

		// Act
		_ = kerberos.CreateToken(KerberosAuthenticationTests.RequestUri);

		// Assert
		Assert.Equal("HTTP/print.example.com", maker.LastServicePrincipalName);
	}

	[Fact]
	public void GivenPrincipalWhenTokenMadeThenAsksForIt()
	{
		// Arrange
		FakeKerberosTokenMaker maker = new FakeKerberosTokenMaker();
		KerberosAuthentication kerberos = new KerberosAuthentication("HTTP/cups.example.com", credentials: null, maker);

		// Act
		_ = kerberos.CreateToken(new Uri("https://10.0.0.5:631/printers/Office"));

		// Assert
		Assert.Equal("HTTP/cups.example.com", maker.LastServicePrincipalName);
	}

	[Fact]
	public void GivenCredentialsWhenTokenMadeThenGetsTheTicketWithThem()
	{
		// Arrange
		NetworkCredential credentials = new NetworkCredential("ann", "secret", "EXAMPLE.COM");
		FakeKerberosTokenMaker maker = new FakeKerberosTokenMaker();
		KerberosAuthentication kerberos = new KerberosAuthentication(servicePrincipalName: null, credentials, maker);

		// Act
		_ = kerberos.CreateToken(KerberosAuthenticationTests.RequestUri);

		// Assert
		Assert.Same(credentials, maker.LastCredentials);
	}

	[Theory]
	[InlineData(NegotiateAuthenticationStatusCode.Completed)]
	[InlineData(NegotiateAuthenticationStatusCode.ContinueNeeded)]
	public void GivenTokenMadeWhenTokensMadeTwiceThenEachIsNewAndBase64(NegotiateAuthenticationStatusCode status)
	{
		// Arrange — status is what the system's Kerberos answers (provided by InlineData above)
		KerberosAuthentication kerberos = new KerberosAuthentication(servicePrincipalName: null, credentials: null, new FakeKerberosTokenMaker(status));

		// Act
		string first = kerberos.CreateToken(KerberosAuthenticationTests.RequestUri);
		string second = kerberos.CreateToken(KerberosAuthenticationTests.RequestUri);

		// Assert — a server's replay cache takes each token only once
		Assert.Equal(FakeKerberosTokenMaker.GetExpectedToken(1), first);
		Assert.Equal(FakeKerberosTokenMaker.GetExpectedToken(2), second);
	}

	[Theory]
	[InlineData(NegotiateAuthenticationStatusCode.UnknownCredentials, false, "There is no Kerberos ticket")]
	[InlineData(NegotiateAuthenticationStatusCode.InvalidCredentials, false, "run kinit")]
	[InlineData(NegotiateAuthenticationStatusCode.UnknownCredentials, true, "No Kerberos ticket could be got for 'ann'")]
	[InlineData(NegotiateAuthenticationStatusCode.TargetUnknown, false, "no service principal 'HTTP/print.example.com'")]
	[InlineData(NegotiateAuthenticationStatusCode.CredentialsExpired, false, "has expired")]
	[InlineData(NegotiateAuthenticationStatusCode.GenericFailure, false, "(GenericFailure)")]
	[InlineData(NegotiateAuthenticationStatusCode.GenericFailure, true, "clock")]
	[InlineData(NegotiateAuthenticationStatusCode.GenericFailure, false, "the realm has that principal")]
	public void GivenFailureWhenTokenMadeThenThrowsKerberosTokenExceptionSayingWhy
	(
		NegotiateAuthenticationStatusCode status,
		bool withCredentials,
		string expected
	)
	{
		// Arrange — status is what the system's Kerberos answers, withCredentials whether a password was given, and
		// expected what the message says (provided by InlineData above)
		NetworkCredential? credentials = withCredentials ? new NetworkCredential("ann", "secret") : null;
		KerberosAuthentication kerberos = new KerberosAuthentication(servicePrincipalName: null, credentials, new FakeKerberosTokenMaker(status));

		// Act
		Action create = () => kerberos.CreateToken(KerberosAuthenticationTests.RequestUri);

		// Assert
		KerberosTokenException exception = Assert.Throws<KerberosTokenException>(create);
		Assert.Contains(expected, exception.Message, StringComparison.Ordinal);
		Assert.Contains(KerberosAuthenticationTests.RequestUri.ToString(), exception.Message, StringComparison.Ordinal);
		Assert.DoesNotContain("secret", exception.Message, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenLibraryMissingWhenTokenMadeThenThrowsKerberosTokenExceptionNamingThePackages()
	{
		// Arrange — as .NET reports it on Linux without libgssapi_krb5 (KB-1)
		TypeInitializationException missing = new TypeInitializationException
		(
			"NetSecurityNative",
			new DllNotFoundException("Unable to load shared library 'libgssapi_krb5.so.2'")
		);

		KerberosAuthentication kerberos = new KerberosAuthentication(servicePrincipalName: null, credentials: null, new FakeKerberosTokenMaker(exception: missing));

		// Act
		Action create = () => kerberos.CreateToken(KerberosAuthenticationTests.RequestUri);

		// Assert
		KerberosTokenException exception = Assert.Throws<KerberosTokenException>(create);
		Assert.Contains("libgssapi-krb5-2", exception.Message, StringComparison.Ordinal);
		Assert.Contains("krb5-libs", exception.Message, StringComparison.Ordinal);
		Assert.Same(missing, exception.InnerException);
	}

	[Fact]
	public void GivenOtherExceptionWhenTokenMadeThenLetsItThrough()
	{
		// Arrange
		InvalidOperationException other = new InvalidOperationException("Something else");
		KerberosAuthentication kerberos = new KerberosAuthentication(servicePrincipalName: null, credentials: null, new FakeKerberosTokenMaker(exception: other));

		// Act
		Action create = () => kerberos.CreateToken(KerberosAuthenticationTests.RequestUri);

		// Assert
		InvalidOperationException exception = Assert.Throws<InvalidOperationException>(create);
		Assert.Same(other, exception);
	}
}
