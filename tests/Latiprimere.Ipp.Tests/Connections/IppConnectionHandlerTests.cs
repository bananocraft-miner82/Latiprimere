using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Latiprimere.Ipp.Connections;
using Latiprimere.Ipp.Tests.Fakes;
using Xunit;

namespace Latiprimere.Ipp.Tests.Connections;

public sealed class IppConnectionHandlerTests
{
	[Fact]
	public async Task GivenTlsWhenHttpRequestSentThenSendsItOverHttpsOnTheSamePort()
	{
		// Arrange
		StubHttpMessageHandler stub = IppConnectionHandlerTests.CreateStub();
		using HttpClient client = IppConnectionHandlerTests.CreateClient(new IppConnectionSecurity { UseTls = true }, stub);

		// Act
		await IppConnectionHandlerTests.PostAsync(client, "http://printserver:631/printers/Office");

		// Assert
		Assert.Equal(new Uri("https://printserver:631/printers/Office"), stub.LastRequestUri);
	}

	[Fact]
	public async Task GivenTlsWhenRequestOnImpliedHttpPortSentThenUsesImpliedHttpsPort()
	{
		// Arrange
		StubHttpMessageHandler stub = IppConnectionHandlerTests.CreateStub();
		using HttpClient client = IppConnectionHandlerTests.CreateClient(new IppConnectionSecurity { UseTls = true }, stub);

		// Act
		await IppConnectionHandlerTests.PostAsync(client, "http://printserver/printers/Office");

		// Assert
		Assert.Equal(new Uri("https://printserver/printers/Office"), stub.LastRequestUri);
	}

	[Fact]
	public async Task GivenNoTlsWhenHttpRequestSentThenLeavesItOnHttp()
	{
		// Arrange — credentials alone, as with CupsEncryption.Never
		StubHttpMessageHandler stub = IppConnectionHandlerTests.CreateStub();
		IppConnectionSecurity security = new IppConnectionSecurity { Credentials = new NetworkCredential("ann", "secret") };
		using HttpClient client = IppConnectionHandlerTests.CreateClient(security, stub);

		// Act
		await IppConnectionHandlerTests.PostAsync(client, "http://printserver:631/printers/Office");

		// Assert
		Assert.Equal(new Uri("http://printserver:631/printers/Office"), stub.LastRequestUri);
	}

	[Fact]
	public async Task GivenCredentialsWhenRequestSentThenSendsThemAsBasicAuthenticationInUtf8()
	{
		// Arrange
		StubHttpMessageHandler stub = IppConnectionHandlerTests.CreateStub();

		IppConnectionSecurity security = new IppConnectionSecurity
		{
			UseTls      = true,
			Credentials = new NetworkCredential("zoë", "pa:ss")
		};

		using HttpClient client = IppConnectionHandlerTests.CreateClient(security, stub);

		// Act
		await IppConnectionHandlerTests.PostAsync(client, "http://printserver:631/printers/Office");

		// Assert — a colon in the password is fine: the first colon separates the two
		AuthenticationHeaderValue? authorization = stub.LastAuthorization;
		Assert.Equal("Basic", authorization?.Scheme);
		Assert.Equal("zoë:pa:ss", Encoding.UTF8.GetString(Convert.FromBase64String(authorization?.Parameter ?? string.Empty)));
	}

	[Fact]
	public async Task GivenNoCredentialsWhenRequestSentThenSendsNoAuthorization()
	{
		// Arrange
		StubHttpMessageHandler stub = IppConnectionHandlerTests.CreateStub();
		using HttpClient client = IppConnectionHandlerTests.CreateClient(new IppConnectionSecurity { UseTls = true }, stub);

		// Act
		await IppConnectionHandlerTests.PostAsync(client, "http://printserver:631/printers/Office");

		// Assert
		Assert.Null(stub.LastAuthorization);
	}

	[Theory]
	[InlineData("https://192.168.1.20:631/ipp/print", "printer")]
	[InlineData("https://192.168.1.30:631/ipp/print", "everyone")]
	[InlineData("http://192.168.1.20:631/ipp/print", null)]
	[InlineData("http://192.168.1.30:631/ipp/print", null)]
	public async Task GivenCredentialsKeptToTlsWhenRequestSentThenThePrintersOwnOrTheSharedOnesGoOnlyOverHttps(string uri, string? expectedUser)
	{
		// Arrange — direct IPP: one printer's own credentials, one set for the rest (provided by InlineData above)
		StubHttpMessageHandler stub = IppConnectionHandlerTests.CreateStub();

		IppConnectionSecurity security = new IppConnectionSecurity
		{
			Credentials                 = new NetworkCredential("everyone", "shared"),
			PrinterCredentials          = new Dictionary<string, NetworkCredential>
			{
				[IppConnectionSecurity.ToHostPort(new Uri("ipps://192.168.1.20/ipp/print"))] = new NetworkCredential("printer", "own")
			},
			SendsCredentialsOnlyOverTls = true
		};

		using HttpClient client = IppConnectionHandlerTests.CreateClient(security, stub);

		// Act
		await IppConnectionHandlerTests.PostAsync(client, uri);

		// Assert
		string? user = stub.LastAuthorization is null
			? null
			: Encoding.UTF8.GetString(Convert.FromBase64String(stub.LastAuthorization.Parameter!)).Split(':')[0];

		Assert.Equal(expectedUser, user);
	}

	[Fact]
	public async Task GivenEncryptionRequiredWhenPlainRequestSentThenThrowsPrintExceptionWithoutSendingIt()
	{
		// Arrange
		StubHttpMessageHandler stub = IppConnectionHandlerTests.CreateStub();
		using HttpClient client = IppConnectionHandlerTests.CreateClient(new IppConnectionSecurity { RequiresTls = true }, stub);

		// Act
		Exception? exception = await Record.ExceptionAsync(() => IppConnectionHandlerTests.PostAsync(client, "http://192.168.1.20:631/ipp/print"));

		// Assert
		Assert.IsType<PrintException>(exception);
		Assert.Contains("RequireEncryption", exception.Message, StringComparison.Ordinal);
		Assert.Null(stub.LastRequestUri);
	}

	[Theory]
	[InlineData(false, "https://192.168.1.20:443/ipp/print")]
	[InlineData(true, "http://192.168.1.20:631/ipp/print")]
	public async Task GivenEncryptionRequiredWhenRequestGoesOverHttpsThenItIsSent(bool useTls, string uri)
	{
		// Arrange — an https request, or a plain one the handler turns into https (provided by InlineData above)
		StubHttpMessageHandler stub = IppConnectionHandlerTests.CreateStub();
		IppConnectionSecurity security = new IppConnectionSecurity { RequiresTls = true, UseTls = useTls };
		using HttpClient client = IppConnectionHandlerTests.CreateClient(security, stub);

		// Act
		await IppConnectionHandlerTests.PostAsync(client, uri);

		// Assert
		Assert.Equal(Uri.UriSchemeHttps, stub.LastRequestUri?.Scheme);
	}

	[Fact]
	public async Task GivenKerberosWhenRequestSentThenSendsATokenAsNegotiate()
	{
		// Arrange
		StubHttpMessageHandler stub = IppConnectionHandlerTests.CreateStub();
		IppConnectionSecurity security = IppConnectionHandlerTests.CreateKerberosSecurity(new FakeKerberosTokenMaker());
		using HttpClient client = IppConnectionHandlerTests.CreateClient(security, stub);

		// Act
		await IppConnectionHandlerTests.PostAsync(client, "http://printserver:631/printers/Office");

		// Assert — over TLS, as Kerberos turns it on for CUPS
		Assert.Equal("Negotiate", stub.LastAuthorization?.Scheme);
		Assert.Equal(FakeKerberosTokenMaker.GetExpectedToken(1), stub.LastAuthorization?.Parameter);
		Assert.Equal(Uri.UriSchemeHttps, stub.LastRequestUri?.Scheme);
	}

	[Fact]
	public async Task GivenKerberosWhenTwoRequestsSentThenEachHasATokenOfItsOwn()
	{
		// Arrange
		StubHttpMessageHandler stub = IppConnectionHandlerTests.CreateStub();
		FakeKerberosTokenMaker maker = new FakeKerberosTokenMaker();
		using HttpClient client = IppConnectionHandlerTests.CreateClient(IppConnectionHandlerTests.CreateKerberosSecurity(maker), stub);

		// Act
		await IppConnectionHandlerTests.PostAsync(client, "http://printserver:631/printers/Office");
		string? first = stub.LastAuthorization?.Parameter;
		await IppConnectionHandlerTests.PostAsync(client, "http://printserver:631/jobs/7");

		// Assert — a server's replay cache takes each token only once
		Assert.Equal(2, maker.Calls);
		Assert.Equal(FakeKerberosTokenMaker.GetExpectedToken(1), first);
		Assert.Equal(FakeKerberosTokenMaker.GetExpectedToken(2), stub.LastAuthorization?.Parameter);
	}

	[Fact]
	public async Task GivenKerberosAndCredentialsWhenRequestSentThenSendsNoBasic()
	{
		// Arrange — credentials beside Kerberos, which the factories never set, still aren't sent
		StubHttpMessageHandler stub = IppConnectionHandlerTests.CreateStub();

		IppConnectionSecurity security = IppConnectionHandlerTests.CreateKerberosSecurity(new FakeKerberosTokenMaker()) with
		{
			Credentials = new NetworkCredential("ann", "secret")
		};

		using HttpClient client = IppConnectionHandlerTests.CreateClient(security, stub);

		// Act
		await IppConnectionHandlerTests.PostAsync(client, "http://printserver:631/printers/Office");

		// Assert
		Assert.Equal("Negotiate", stub.LastAuthorization?.Scheme);
	}

	[Fact]
	public async Task GivenKerberosKeptToTlsWhenPlainRequestSentThenSendsNoTokenAndNoBasic()
	{
		// Arrange — as direct IPP keeps credentials to IPPS
		StubHttpMessageHandler stub = IppConnectionHandlerTests.CreateStub();
		FakeKerberosTokenMaker maker = new FakeKerberosTokenMaker();

		IppConnectionSecurity security = new IppConnectionSecurity
		{
			Kerberos                    = new KerberosAuthentication(servicePrincipalName: null, credentials: null, maker),
			Credentials                 = new NetworkCredential("ann", "secret"),
			SendsCredentialsOnlyOverTls = true
		};

		using HttpClient client = IppConnectionHandlerTests.CreateClient(security, stub);

		// Act
		await IppConnectionHandlerTests.PostAsync(client, "http://printer:631/ipp/print");

		// Assert
		Assert.Null(stub.LastAuthorization);
		Assert.Equal(0, maker.Calls);
	}

	[Fact]
	public async Task GivenTokenNotMadeWhenRequestSentThenThrowsWithoutSendingIt()
	{
		// Arrange
		StubHttpMessageHandler stub = IppConnectionHandlerTests.CreateStub();
		FakeKerberosTokenMaker maker = new FakeKerberosTokenMaker(System.Net.Security.NegotiateAuthenticationStatusCode.UnknownCredentials);
		using HttpClient client = IppConnectionHandlerTests.CreateClient(IppConnectionHandlerTests.CreateKerberosSecurity(maker), stub);

		// Act
		Func<Task> post = () => IppConnectionHandlerTests.PostAsync(client, "http://printserver:631/printers/Office");

		// Assert
		KerberosTokenException exception = await Assert.ThrowsAsync<KerberosTokenException>(post);
		Assert.Contains("There is no Kerberos ticket", exception.Message, StringComparison.Ordinal);
		Assert.Null(stub.LastRequestUri);
	}

	[Fact]
	public async Task GivenAPrinterInPrinterKerberosWhenRequestSentOverIppsThenSendsItsTokenAndNotTheSharedPassword()
	{
		// Arrange — as direct IPP has it: a shared password, and Kerberos for one printer
		StubHttpMessageHandler stub = IppConnectionHandlerTests.CreateStub();
		FakeKerberosTokenMaker maker = new FakeKerberosTokenMaker();

		IppConnectionSecurity security = new IppConnectionSecurity
		{
			Credentials                 = new NetworkCredential("ann", "secret"),
			SendsCredentialsOnlyOverTls = true,
			PrinterKerberos             = new Dictionary<string, KerberosAuthentication>
			{
				["print.example.com:631"] = new KerberosAuthentication(servicePrincipalName: null, credentials: null, maker)
			}
		};

		using HttpClient client = IppConnectionHandlerTests.CreateClient(security, stub);

		// Act
		await IppConnectionHandlerTests.PostAsync(client, "https://print.example.com:631/ipp/print");
		AuthenticationHeaderValue? toPrinter = stub.LastAuthorization;
		await IppConnectionHandlerTests.PostAsync(client, "https://other.example.com:631/ipp/print");

		// Assert — the other printer gets the shared password
		Assert.Equal("Negotiate", toPrinter?.Scheme);
		Assert.Equal("HTTP/print.example.com", maker.LastServicePrincipalName);
		Assert.Equal("Basic", stub.LastAuthorization?.Scheme);
		Assert.Equal(1, maker.Calls);
	}

	[Fact]
	public async Task GivenAPrinterInPrinterKerberosWhenPlainRequestSentThenSendsNoTokenAndNoPassword()
	{
		// Arrange — its token goes only over TLS, and the shared password never goes in its place
		StubHttpMessageHandler stub = IppConnectionHandlerTests.CreateStub();
		FakeKerberosTokenMaker maker = new FakeKerberosTokenMaker();

		IppConnectionSecurity security = new IppConnectionSecurity
		{
			Credentials                 = new NetworkCredential("ann", "secret"),
			SendsCredentialsOnlyOverTls = true,
			PrinterKerberos             = new Dictionary<string, KerberosAuthentication>
			{
				["print.example.com:631"] = new KerberosAuthentication(servicePrincipalName: null, credentials: null, maker)
			}
		};

		using HttpClient client = IppConnectionHandlerTests.CreateClient(security, stub);

		// Act
		await IppConnectionHandlerTests.PostAsync(client, "http://print.example.com:631/ipp/print");

		// Assert
		Assert.Null(stub.LastAuthorization);
		Assert.Equal(0, maker.Calls);
	}

	[Theory]
	[InlineData(new[] { "Negotiate" }, true)]
	[InlineData(new[] { "Negotiate", "Basic realm=\"CUPS\"" }, false)]
	[InlineData(new[] { "Basic realm=\"CUPS\"" }, false)]
	[InlineData(new string[0], false)]
	public async Task GivenAServerThatAsksForAuthenticationWhenNoTokenSentThenOnlyAKerberosChallengeIsToldApart(string[] challenges, bool expected)
	{
		// Arrange — challenges are the server's WWW-Authenticate, and expected whether it asks only for Kerberos
		// (provided by InlineData above)
		StubHttpMessageHandler stub = new StubHttpMessageHandler(HttpStatusCode.Unauthorized, "text/html", [])
		{
			Challenges = challenges
		};

		IppConnectionSecurity security = new IppConnectionSecurity { KerberosOptionName = "CupsOptions.Kerberos" };
		using HttpClient client = IppConnectionHandlerTests.CreateClient(security, stub);

		// Act
		Exception? exception = await Record.ExceptionAsync(() => IppConnectionHandlerTests.PostAsync(client, "http://printserver:631/printers/Office"));

		// Assert
		Assert.Equal(expected, exception is not null);

		if (exception is not null)
		{
			HttpRequestException request = Assert.IsType<HttpRequestException>(exception);
			Assert.Equal(HttpStatusCode.Unauthorized, request.StatusCode);
			Assert.IsType<KerberosChallengeException>(request.InnerException);
			Assert.Contains("Set CupsOptions.Kerberos", request.Message, StringComparison.Ordinal);
		}
	}

	[Fact]
	public async Task GivenATokenSentWhenTheServerAsksForKerberosAgainThenTheRefusalIsLeftToTheAdapter()
	{
		// Arrange — the ticket was refused, which isn't Kerberos being off
		StubHttpMessageHandler stub = new StubHttpMessageHandler(HttpStatusCode.Unauthorized, "text/html", [])
		{
			Challenges = ["Negotiate"]
		};

		IppConnectionSecurity security = IppConnectionHandlerTests.CreateKerberosSecurity(new FakeKerberosTokenMaker()) with
		{
			KerberosOptionName = "CupsOptions.Kerberos"
		};

		using HttpClient client = IppConnectionHandlerTests.CreateClient(security, stub);

		// Act
		Exception? exception = await Record.ExceptionAsync(() => IppConnectionHandlerTests.PostAsync(client, "http://printserver:631/printers/Office"));

		// Assert
		Assert.Null(exception);
	}

	[Fact]
	public async Task GivenNoKerberosOptionWhenTheServerAsksForKerberosThenTheResponseIsReturned()
	{
		// Arrange — the Windows route, which can't send Kerberos, and falls back to the driver instead
		StubHttpMessageHandler stub = new StubHttpMessageHandler(HttpStatusCode.Unauthorized, "text/html", [])
		{
			Challenges = ["Negotiate"]
		};

		IppConnectionSecurity security = new IppConnectionSecurity { UseTls = true };
		using HttpClient client = IppConnectionHandlerTests.CreateClient(security, stub);

		// Act
		Exception? exception = await Record.ExceptionAsync(() => IppConnectionHandlerTests.PostAsync(client, "http://printserver:631/printers/Office"));

		// Assert
		Assert.Null(exception);
	}

	/// <summary>
	/// Creates the security CUPS has with Kerberos: TLS, and a token with every request.
	/// </summary>
	/// <param name="maker">Makes the tokens.</param>
	/// <returns>The security.</returns>
	private static IppConnectionSecurity CreateKerberosSecurity(FakeKerberosTokenMaker maker)
	{
		return new IppConnectionSecurity
		{
			UseTls   = true,
			Kerberos = new KerberosAuthentication(servicePrincipalName: null, credentials: null, maker)
		};
	}

	/// <summary>
	/// Creates a handler that answers every request with an empty 200 response.
	/// </summary>
	/// <returns>The handler.</returns>
	private static StubHttpMessageHandler CreateStub()
	{
		return new StubHttpMessageHandler(HttpStatusCode.OK, "application/ipp", Array.Empty<byte>());
	}

	/// <summary>
	/// Creates an HTTP client that sends through the handler under test to the stub.
	/// </summary>
	/// <param name="security">How the handler under test protects requests.</param>
	/// <param name="stub">The stub that answers.</param>
	/// <returns>The client, which owns both handlers.</returns>
	private static HttpClient CreateClient(IppConnectionSecurity security, StubHttpMessageHandler stub)
	{
		return new HttpClient(new IppConnectionHandler(security, stub), disposeHandler: true);
	}

	/// <summary>
	/// Posts an empty IPP request.
	/// </summary>
	/// <param name="client">The client.</param>
	/// <param name="uri">Where to post it.</param>
	/// <returns>A task that completes with the response.</returns>
	private static async Task PostAsync(HttpClient client, string uri)
	{
		using ByteArrayContent content = new ByteArrayContent(Array.Empty<byte>());
		using HttpResponseMessage response = await client.PostAsync(new Uri(uri), content, TestContext.Current.CancellationToken);
	}
}
