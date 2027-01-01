using System.Net;
using System.Net.Security;
using System.Security.Cryptography.X509Certificates;
using Latiprimere.Ipp.Connections;
using Xunit;

namespace Latiprimere.Cups.Tests;

public sealed class CupsPrintSystemFactoryTests
{
	private const string InvalidEnvironmentServer = "printserver:notaport"; // A CUPS_SERVER value that isn't a server

	private static readonly CupsEndpoint TcpEndpoint = new CupsEndpoint // A server reached over TCP
	{
		ServerUri  = new Uri("ipp://printserver:631/"),
		IsExplicit = true
	};

	[Fact]
	public void GivenExplicitServerWhenCreateThenPrintSystemIsSupportedOnAnyPlatform()
	{
		// Arrange
		CupsOptions options = new CupsOptions { Server = "printserver:631" };

		// Act
		IPrintSystem printSystem = CupsPrintSystemFactory.Create(options);

		// Assert
		Assert.True(printSystem.IsSupported);
		Assert.IsAssignableFrom<IDisposable>(printSystem);
		((IDisposable)printSystem).Dispose();
	}

	[Fact]
	public void GivenACombinerWhenCreateThenThePrintSystemCombinesWithIt()
	{
		// Arrange: as AddLatiprimereCups takes one, for applications without dependency injection (ADR 0087)
		CupsOptions options = new CupsOptions { Server = "printserver:631" };
		Fakes.CombiningRasterizer combiner = new Fakes.CombiningRasterizer();

		// Act
		using IPrintSystem printSystem = CupsPrintSystemFactory.Create(options, combiner, loggerFactory: null);

		// Assert
		Assert.Same(combiner, Assert.IsType<CupsPrintSystem>(printSystem).PdfCombiner);
	}

	[Fact]
	public void GivenNoCombinerWhenCreateThenJobsOfSeveralRenderedDocumentsHaveNone()
	{
		// Arrange
		CupsOptions options = new CupsOptions { Server = "printserver:631" };

		// Act
		using IPrintSystem printSystem = CupsPrintSystemFactory.Create(options, loggerFactory: null);

		// Assert
		Assert.Null(Assert.IsType<CupsPrintSystem>(printSystem).PdfCombiner);
	}

	[Theory]
	[InlineData(CupsEncryption.Automatic, false, false)]
	[InlineData(CupsEncryption.Automatic, true, true)]
	[InlineData(CupsEncryption.Always, false, true)]
	[InlineData(CupsEncryption.Always, true, true)]
	[InlineData(CupsEncryption.Never, false, false)]
	[InlineData(CupsEncryption.Never, true, false)]
	public void GivenTcpServerWhenConnectionSecurityCreatedThenUsesTlsAsEncryptionAndCredentialsSay
	(
		CupsEncryption encryption,
		bool hasCredentials,
		bool expectedTls
	)
	{
		// Arrange — the encryption setting, whether credentials are set, and whether TLS is expected (provided by
		// InlineData above)
		CupsOptions options = new CupsOptions
		{
			Encryption  = encryption,
			Credentials = hasCredentials ? new NetworkCredential("ann", "secret") : null
		};

		// Act
		IppConnectionSecurity security = CupsPrintSystemFactory.CreateConnectionSecurity(options, CupsPrintSystemFactoryTests.TcpEndpoint);

		// Assert
		Assert.Equal(expectedTls, security.UseTls);
		Assert.Same(options.Credentials, security.Credentials);
	}

	[Fact]
	public void GivenLocalSocketWhenConnectionSecurityCreatedThenNeverUsesTlsButKeepsCredentials()
	{
		// Arrange
		CupsOptions options = new CupsOptions
		{
			Encryption  = CupsEncryption.Always,
			Credentials = new NetworkCredential("ann", "secret")
		};

		CupsEndpoint endpoint = new CupsEndpoint
		{
			ServerUri  = new Uri("ipp://localhost:631/"),
			SocketPath = "/run/cups/cups.sock"
		};

		// Act
		IppConnectionSecurity security = CupsPrintSystemFactory.CreateConnectionSecurity(options, endpoint);

		// Assert
		Assert.False(security.UseTls);
		Assert.Same(options.Credentials, security.Credentials);
	}

	[Theory]
	[InlineData(false, "CupsOptions.Kerberos")]
	[InlineData(true, null)]
	public void GivenAServerOverTcpOrASocketWhenSecurityCreatedThenOnlyTcpTellsAKerberosChallengeApart(bool overSocket, string? expected)
	{
		// Arrange — overSocket is how the server is reached, and expected the option a 401 asking for Kerberos names
		// (provided by InlineData above). cupsd never asks for Kerberos over its socket
		CupsEndpoint endpoint = overSocket
			? new CupsEndpoint { ServerUri = new Uri("ipp://localhost:631/"), SocketPath = "/run/cups/cups.sock" }
			: CupsPrintSystemFactoryTests.TcpEndpoint;

		// Act
		IppConnectionSecurity security = CupsPrintSystemFactory.CreateConnectionSecurity(new CupsOptions(), endpoint);

		// Assert
		Assert.Equal(expected, security.KerberosOptionName);
	}

	[Theory]
	[InlineData(CupsEncryption.Automatic, true)]
	[InlineData(CupsEncryption.Always, true)]
	[InlineData(CupsEncryption.Never, false)]
	public void GivenKerberosOverTcpWhenConnectionSecurityCreatedThenSendsTokensAndNoBasic(CupsEncryption encryption, bool expectedTls)
	{
		// Arrange — the encryption setting, and whether TLS is expected (provided by InlineData above)
		CupsOptions options = new CupsOptions
		{
			Encryption  = encryption,
			Credentials = new NetworkCredential("ann", "secret", "EXAMPLE.COM"),
			Kerberos    = new Ipp.KerberosOptions()
		};

		// Act
		IppConnectionSecurity security = CupsPrintSystemFactory.CreateConnectionSecurity(options, CupsPrintSystemFactoryTests.TcpEndpoint);

		// Assert — the password gets the ticket, and isn't sent
		Assert.Equal(expectedTls, security.UseTls);
		Assert.NotNull(security.Kerberos);
		Assert.Null(security.Credentials);
		Assert.Equal("HTTP/printserver", security.Kerberos.GetServicePrincipalName(CupsPrintSystemFactoryTests.TcpEndpoint.ServerUri));
	}

	[Fact]
	public void GivenKerberosOverLocalSocketWhenConnectionSecurityCreatedThenSendsNoToken()
	{
		// Arrange — cupsd doesn't ask for authentication on its socket
		CupsOptions options = new CupsOptions { Kerberos = new Ipp.KerberosOptions() };

		CupsEndpoint endpoint = new CupsEndpoint
		{
			ServerUri  = new Uri("ipp://localhost:631/"),
			SocketPath = "/run/cups/cups.sock"
		};

		// Act
		IppConnectionSecurity security = CupsPrintSystemFactory.CreateConnectionSecurity(options, endpoint);

		// Assert
		Assert.Null(security.Kerberos);
		Assert.False(security.UseTls);
	}

	[Fact]
	public void GivenKerberosAndCredentialsOverLocalSocketWhenConnectionSecurityCreatedThenSendsTheCredentials()
	{
		// Arrange — no token goes through the socket, so the credentials go as Basic, as without Kerberos
		NetworkCredential credentials = new NetworkCredential("print-service", "secret");
		CupsOptions options = new CupsOptions { Kerberos = new Ipp.KerberosOptions(), Credentials = credentials };

		CupsEndpoint endpoint = new CupsEndpoint
		{
			ServerUri  = new Uri("ipp://localhost:631/"),
			SocketPath = "/run/cups/cups.sock"
		};

		// Act
		IppConnectionSecurity overSocket = CupsPrintSystemFactory.CreateConnectionSecurity(options, endpoint);
		IppConnectionSecurity overTcp = CupsPrintSystemFactory.CreateConnectionSecurity(options, CupsPrintSystemFactoryTests.TcpEndpoint);

		// Assert — over TCP they get the ticket instead, and are never sent
		Assert.Same(credentials, overSocket.Credentials);
		Assert.Null(overTcp.Credentials);
		Assert.NotNull(overTcp.Kerberos);
	}

	[Theory]
	[InlineData("192.168.1.20:631")]
	[InlineData("[fe80::1]:631")]
	[InlineData("printserver.local")]
	public void GivenKerberosWithoutPrincipalForServerWithoutNameWhenCreateThenThrowsArgumentException(string server)
	{
		// Arrange — server is CupsOptions.Server (provided by InlineData above)
		CupsOptions options = new CupsOptions { Server = server, Kerberos = new Ipp.KerberosOptions() };

		// Act
		Func<IPrintSystem> create = () => CupsPrintSystemFactory.Create(options);
		Action validate = () => CupsPrintSystemFactory.ValidateOptions(options);

		// Assert — checked both when registered and when created
		ArgumentException exception = Assert.Throws<ArgumentException>(create);
		Assert.Contains("ServicePrincipalName", exception.Message, StringComparison.Ordinal);
		Assert.Throws<ArgumentException>(validate);
	}

	[Fact]
	public void GivenKerberosWithPrincipalForServerAddressWhenCreateThenCreatesThePrintSystem()
	{
		// Arrange
		CupsOptions options = new CupsOptions
		{
			Server   = "127.0.0.1:631",
			Kerberos = new Ipp.KerberosOptions { ServicePrincipalName = "HTTP/cups.example.com" }
		};

		// Act
		using IPrintSystem printSystem = CupsPrintSystemFactory.Create(options);

		// Assert
		Assert.True(printSystem.IsSupported);
	}

	[Fact]
	public void GivenKerberosForSocketPathServerWhenOptionsValidatedThenAcceptsThem()
	{
		// Arrange — no principal is needed, as no token goes through the socket
		CupsOptions options = new CupsOptions { Server = "/run/cups/cups.sock", Kerberos = new Ipp.KerberosOptions() };

		// Act
		Exception? exception = Record.Exception(() => CupsPrintSystemFactory.ValidateOptions(options));

		// Assert
		Assert.Null(exception);
	}

	[Fact]
	public void GivenCertificateCheckWhenConnectionSecurityCreatedThenPassesItOn()
	{
		// Arrange
		CupsOptions options = new CupsOptions
		{
			Encryption                          = CupsEncryption.Always,
			ServerCertificateValidationCallback = CupsPrintSystemFactoryTests.RejectEveryCertificate
		};

		// Act
		IppConnectionSecurity security = CupsPrintSystemFactory.CreateConnectionSecurity(options, CupsPrintSystemFactoryTests.TcpEndpoint);

		// Assert
		Assert.Same(options.ServerCertificateValidationCallback, security.ServerCertificateValidationCallback);
	}

	[Theory]
	[InlineData("")]
	[InlineData("  ")]
	[InlineData("domain:ann")]
	public void GivenCredentialsWithUnusableUserNameWhenCreateThenThrowsArgumentException(string userName)
	{
		// Arrange — userName is blank, or holds the colon Basic authentication separates on (provided by InlineData
		// above)
		CupsOptions options = new CupsOptions
		{
			Server      = "printserver:631",
			Credentials = new NetworkCredential(userName, "secret")
		};

		// Act
		Func<IPrintSystem> create = () => CupsPrintSystemFactory.Create(options);

		// Assert
		Assert.Throws<ArgumentException>(create);
	}

	[Fact]
	public void GivenCredentialsWithoutUserNameOptionWhenRequestingUserNameResolvedThenUsesTheCredentialsUser()
	{
		// Arrange — CUPS uses the authenticated user once a request is authenticated, so the two should match
		CupsOptions options = new CupsOptions { Credentials = new NetworkCredential("ann", "secret") };

		// Act
		string userName = CupsPrintSystemFactory.GetRequestingUserName(options);

		// Assert
		Assert.Equal("ann", userName);
	}

	[Fact]
	public void GivenUserNameAndCredentialsWhenRequestingUserNameResolvedThenUserNameWins()
	{
		// Arrange
		CupsOptions options = new CupsOptions
		{
			UserName    = "labels",
			Credentials = new NetworkCredential("ann", "secret")
		};

		// Act
		string userName = CupsPrintSystemFactory.GetRequestingUserName(options);

		// Assert
		Assert.Equal("labels", userName);
	}

	[Fact]
	public void GivenInvalidServerWhenCreateThenThrowsArgumentException()
	{
		// Arrange
		CupsOptions options = new CupsOptions { Server = "printserver:notaport" };

		// Act
		Func<IPrintSystem> create = () => CupsPrintSystemFactory.Create(options);

		// Assert
		Assert.Throws<ArgumentException>(create);
	}

	[Fact]
	public void GivenAServerOrAnInvalidEnvironmentServerWhenCreateThenItsPrintersNameBannersAsCups()
	{
		// Arrange — CUPS takes a start and an end banner, by name (ADR 0084)
		CupsOptions options = new CupsOptions { Server = "printserver:631" };

		// Act
		using CupsPrintSystem created = Assert.IsType<CupsPrintSystem>(CupsPrintSystemFactory.Create(options));
		using CupsPrintSystem failing = Assert.IsType<CupsPrintSystem>(CupsPrintSystemFactory.CreateForEnvironment(new CupsOptions(), CupsPrintSystemFactoryTests.InvalidEnvironmentServer));

		// Assert
		Assert.True(created.NamesBannersAsCups);
		Assert.True(failing.NamesBannersAsCups);
	}

	[Theory]
	[InlineData("/private/var/run/cupsd", true)]
	[InlineData("localhost:631", false)]
	[InlineData("printserver:631", false)]
	public void GivenAServerWhenCreateThenOnlyAMacsOwnUsesMacOSFilters(string server, bool isThisMachine)
	{
		// Arrange — localhost may be a container's Linux CUPS
		CupsOptions options = new CupsOptions { Server = server };

		// Act
		using CupsPrintSystem printSystem = Assert.IsType<CupsPrintSystem>(CupsPrintSystemFactory.Create(options));

		// Assert
		Assert.Equal(isThisMachine && OperatingSystem.IsMacOS(), printSystem.UsesMacOSFilters);
	}

	[Fact]
	public void GivenInvalidEnvironmentServerWhenCreateThenReturnsSupportedPrintSystemInsteadOfThrowing()
	{
		// Arrange — CUPS_SERVER comes from the user's environment, so it mustn't stop the application starting
		CupsOptions options = new CupsOptions();

		// Act
		using IPrintSystem printSystem = CupsPrintSystemFactory.CreateForEnvironment(options, CupsPrintSystemFactoryTests.InvalidEnvironmentServer);

		// Assert — supported, so the catalog asks it and reports why it fails, rather than silently skipping it
		Assert.True(printSystem.IsSupported);
	}

	[Theory]
	[InlineData("192.168.1.20:631", "is an IP address")]
	[InlineData("printserver.local", ".local")]
	public async Task GivenKerberosWithoutPrincipalForEnvironmentServerWithoutNameWhenUsedThenEachRequestFailsSayingWhy(string server, string expected)
	{
		// Arrange — server is CUPS_SERVER, and expected part of the message (provided by InlineData above). It comes
		// from the user's environment, so it mustn't stop the application starting, as CupsOptions.Server does
		CupsOptions options = new CupsOptions { Kerberos = new Ipp.KerberosOptions() };

		// Act
		using IPrintSystem printSystem = CupsPrintSystemFactory.CreateForEnvironment(options, server);
		Func<Task> use = () => CupsPrintSystemFactoryTests.UseAsync(printSystem, "list");

		// Assert — a PrintException, so the catalog skips CUPS and still lists the other print systems (ADR 0008)
		Assert.True(printSystem.IsSupported);
		PrintException exception = await Assert.ThrowsAsync<PrintException>(use);
		Assert.Contains(expected, exception.Message, StringComparison.Ordinal);
		Assert.Contains("ServicePrincipalName", exception.Message, StringComparison.Ordinal);
	}

	[Theory]
	[InlineData("list")]
	[InlineData("find")]
	[InlineData("default")]
	public async Task GivenInvalidEnvironmentServerWhenPrintSystemUsedThenThrowsPrintExceptionNamingTheVariable(string operation)
	{
		// Arrange — operation is the print system call to make (provided by InlineData above)
		using IPrintSystem printSystem = CupsPrintSystemFactory.CreateForEnvironment
		(
			new CupsOptions(),
			CupsPrintSystemFactoryTests.InvalidEnvironmentServer
		);

		// Act
		Func<Task> use = () => CupsPrintSystemFactoryTests.UseAsync(printSystem, operation);

		// Assert — a PrintException, so the catalog skips CUPS and still lists the other print systems (ADR 0008)
		PrintException exception = await Assert.ThrowsAsync<PrintException>(use);
		Assert.Contains("CUPS_SERVER", exception.Message, StringComparison.Ordinal);
		Assert.Contains(CupsPrintSystemFactoryTests.InvalidEnvironmentServer, exception.Message, StringComparison.Ordinal);
	}

	/// <summary>
	/// Makes one call of a print system.
	/// </summary>
	/// <param name="printSystem">The print system.</param>
	/// <param name="operation"><c>list</c>, <c>find</c> or <c>default</c>.</param>
	/// <returns>A task that completes when the call has.</returns>
	private static async Task UseAsync(IPrintSystem printSystem, string operation)
	{
		CancellationToken cancellationToken = TestContext.Current.CancellationToken;

		switch (operation)
		{
			case "list":
				await printSystem.GetPrintersAsync(cancellationToken);
				break;

			case "find":
				await printSystem.FindPrinterAsync("cups:Office", cancellationToken);
				break;

			default:
				await printSystem.FindDefaultPrinterAsync(cancellationToken);
				break;
		}
	}

	/// <summary>
	/// A certificate check that trusts nothing, to see that it's passed on.
	/// </summary>
	/// <param name="sender">Not used.</param>
	/// <param name="certificate">Not used.</param>
	/// <param name="chain">Not used.</param>
	/// <param name="sslPolicyErrors">Not used.</param>
	/// <returns>Always <see langword="false"/>.</returns>
	private static bool RejectEveryCertificate
	(
		object sender,
		X509Certificate? certificate,
		X509Chain? chain,
		SslPolicyErrors sslPolicyErrors
	)
	{
		return false;
	}
}
