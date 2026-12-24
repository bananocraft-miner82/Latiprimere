using System.Net;
using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Latiprimere.Ipp.Connections;
using Xunit;

namespace Latiprimere.Ipp.Tests;

public sealed class IppNetworkPrintSystemFactoryTests
{
	[Fact]
	public void GivenNoOptionsWhenCreateThenPrintSystemIsSupportedAndDisposable()
	{
		// Arrange — nothing to arrange: the defaults use discovery only

		// Act
		IPrintSystem printSystem = IppNetworkPrintSystemFactory.Create();

		// Assert
		Assert.Equal("IPP", printSystem.Name);
		Assert.True(printSystem.IsSupported);
		Assert.IsAssignableFrom<IDisposable>(printSystem);
		((IDisposable)printSystem).Dispose();
	}

	[Fact]
	public async Task GivenConfiguredPrinterWithoutDiscoveryWhenGetPrintersThenListsItWithoutNetworkAccess()
	{
		// Arrange
		IppNetworkOptions options = new IppNetworkOptions { EnableDiscovery = false };
		options.PrinterUris.Add(new Uri("ipp://192.0.2.10/ipp/print"));
		IPrintSystem printSystem = IppNetworkPrintSystemFactory.Create(options);

		// Act
		IReadOnlyList<PrinterInfo> printers = await printSystem.GetPrintersAsync(TestContext.Current.CancellationToken);

		// Assert
		PrinterInfo printer = Assert.Single(printers);
		Assert.Equal("ipp:ipp://192.0.2.10/ipp/print", printer.Id);
		((IDisposable)printSystem).Dispose();
	}

	[Fact]
	public void GivenFingerprintThatIsntSha256WhenCreateThenThrowsArgumentException()
	{
		// Arrange
		IppNetworkOptions options = new IppNetworkOptions { EnableDiscovery = false };
		options.TrustedCertificateFingerprints.Add("3A:7F:00");

		// Act
		Action create = () => IppNetworkPrintSystemFactory.Create(options).Dispose();

		// Assert
		Assert.Throws<ArgumentException>(create);
	}

	[Theory]
	[InlineData("PrinterUris")]
	[InlineData("PrinterCredentials")]
	[InlineData("PrinterCertificateFingerprints")]
	public void GivenAPrinterUriWithAPasswordInItWhenCreateThenThrowsArgumentExceptionWithoutThePassword(string option)
	{
		// Arrange — a user name and password in a URI, which would never be sent, in each option keyed by URI
		// (provided by InlineData above)
		IppNetworkOptions options = new IppNetworkOptions { EnableDiscovery = false };
		Uri uri = new Uri("ipp://ann:S3cret@192.168.1.20/ipp/print");

		switch (option)
		{
			case "PrinterUris":
				options.PrinterUris.Add(uri);
				break;

			case "PrinterCredentials":
				options.PrinterCredentials[uri] = new NetworkCredential("ann", "S3cret");
				break;

			default:
				options.PrinterCertificateFingerprints[uri] = new string('A', 64);
				break;
		}

		// Act
		Action create = () => IppNetworkPrintSystemFactory.Create(options).Dispose();

		// Assert — named without the password, and the same check dependency injection makes
		ArgumentException exception = Assert.Throws<ArgumentException>(create);
		Assert.Contains("ipp://192.168.1.20/ipp/print", exception.Message, StringComparison.Ordinal);
		Assert.Contains("IppNetworkOptions." + option, exception.Message, StringComparison.Ordinal);
		Assert.DoesNotContain("S3cret", exception.Message, StringComparison.Ordinal);
		Assert.Throws<ArgumentException>(() => IppNetworkPrintSystemFactory.ValidateOptions(options));
	}

	[Fact]
	public void GivenEncryptionRequiredAndAPlainPrinterUriWhenCreateThenThrowsArgumentExceptionNamingIt()
	{
		// Arrange
		IppNetworkOptions options = new IppNetworkOptions { EnableDiscovery = false, RequireEncryption = true };
		options.PrinterUris.Add(new Uri("ipps://192.168.1.21/ipp/print"));
		options.PrinterUris.Add(new Uri("ipp://192.168.1.20/ipp/print"));

		// Act
		Action create = () => IppNetworkPrintSystemFactory.Create(options).Dispose();

		// Assert
		ArgumentException exception = Assert.Throws<ArgumentException>(create);
		Assert.Contains("ipp://192.168.1.20/ipp/print", exception.Message, StringComparison.Ordinal);
	}

	[Theory]
	[InlineData(false, false)]
	[InlineData(true, true)]
	public void GivenEncryptionRequiredOrNotWhenCreateThenPrintersIppsAddressesArePreferredOnlyWhenItIs(bool requireEncryption, bool expected)
	{
		// Arrange — nothing pinned, so only required encryption makes IPPS preferred (provided by InlineData above)
		IppNetworkOptions options = new IppNetworkOptions { EnableDiscovery = false, RequireEncryption = requireEncryption };

		// Act
		using IppNetworkPrintSystem printSystem = (IppNetworkPrintSystem)IppNetworkPrintSystemFactory.Create(options);

		// Assert
		Assert.Equal(expected, printSystem.PrefersIpps);
	}

	[Fact]
	public void GivenPrinterCertificateFingerprintWhenCertificateTrustCreatedThenItTrustsBeyondTheSystem()
	{
		// Arrange
		IppNetworkOptions options = new IppNetworkOptions();
		options.PrinterCertificateFingerprints[new Uri("ipps://192.168.1.20/ipp/print")] = new string('A', 64);

		// Act
		IppCertificateTrust trust = IppNetworkPrintSystemFactory.CreateCertificateTrust(options);

		// Assert
		Assert.True(trust.TrustsBeyondSystem);
	}

	[Theory]
	[InlineData("", "secret")]
	[InlineData("ann:smith", "secret")]
	public void GivenCredentialsBasicAuthenticationCantCarryWhenCreateThenThrowsArgumentException(string userName, string password)
	{
		// Arrange (provided by InlineData above)
		IppNetworkOptions options = new IppNetworkOptions { EnableDiscovery = false, Credentials = new System.Net.NetworkCredential(userName, password) };

		// Act
		Action create = () => IppNetworkPrintSystemFactory.Create(options).Dispose();

		// Assert
		Assert.Throws<ArgumentException>(create);
	}

	[Theory]
	[InlineData("http://192.168.1.20/ipp/print")]
	[InlineData("ipp://192.168.1.20/ipp/print")]
	public void GivenPrinterCredentialsWhenCreateThenOnlyIppAndIppsUrisAreAccepted(string uri)
	{
		// Arrange (provided by InlineData above)
		IppNetworkOptions options = new IppNetworkOptions { EnableDiscovery = false };
		options.PrinterCredentials[new Uri(uri)] = new System.Net.NetworkCredential("ann", "secret");

		// Act
		Exception? exception = Record.Exception(() => IppNetworkPrintSystemFactory.Create(options).Dispose());

		// Assert
		Assert.Equal(uri.StartsWith("ipp", StringComparison.Ordinal), exception is null);
	}

	[Fact]
	public void GivenAPrinterInPrinterKerberosWithItsOwnCredentialsWhenSecurityCreatedThenTheyGetItsTicketAndArentSentAsBasic()
	{
		// Arrange
		IppNetworkOptions options = new IppNetworkOptions { EnableDiscovery = false, Credentials = new NetworkCredential("ann", "secret") };
		Uri printer = new Uri("ipps://print.example.com/ipp/print");
		options.PrinterCredentials[printer] = new NetworkCredential("bob", "secret", "EXAMPLE.COM");
		options.PrinterKerberos[printer] = new KerberosOptions();

		// Act
		IppConnectionSecurity security = IppNetworkPrintSystemFactory.CreateConnectionSecurity(options, IppNetworkPrintSystemFactory.CreateCertificateTrust(options));

		// Assert — another printer still gets the shared password
		Assert.NotNull(security.FindKerberosToSend(printer));
		Assert.Null(security.FindCredentialsToSend(printer));
		Assert.Equal("ann", security.FindCredentialsToSend(new Uri("ipps://other.example.com/ipp/print"))?.UserName);
		Assert.Equal("IppNetworkOptions.Kerberos, or PrinterKerberos for this printer,", security.KerberosOptionName);
	}

	[Fact]
	public void GivenSharedKerberosWhenSecurityCreatedThenTheSharedPasswordIsNeverSentAsBasic()
	{
		// Arrange — the shared user name and password are for the tickets
		IppNetworkOptions options = new IppNetworkOptions
		{
			EnableDiscovery = false,
			Credentials     = new NetworkCredential("ann", "secret"),
			Kerberos        = new KerberosOptions()
		};

		// Act
		IppConnectionSecurity security = IppNetworkPrintSystemFactory.CreateConnectionSecurity(options, IppNetworkPrintSystemFactory.CreateCertificateTrust(options));

		// Assert — a printer that can't be named gets neither
		Assert.NotNull(security.FindKerberosToSend(new Uri("ipps://print.example.com/ipp/print")));
		Assert.Null(security.FindCredentialsToSend(new Uri("ipps://print.example.com/ipp/print")));
		Assert.Null(security.FindKerberosToSend(new Uri("ipps://192.168.1.20/ipp/print")));
		Assert.Null(security.FindCredentialsToSend(new Uri("ipps://192.168.1.20/ipp/print")));
	}

	[Fact]
	public void GivenSharedKerberosForOnePrincipalWhenSecurityCreatedThenItIsKeptToThePrintersNamed()
	{
		// Arrange — a token for one principal could be used once by any printer it went to
		IppNetworkOptions options = new IppNetworkOptions
		{
			EnableDiscovery = true,
			Kerberos        = new KerberosOptions { ServicePrincipalName = "HTTP/print.example.com" }
		};

		options.PrinterUris.Add(new Uri("ipps://print.example.com/printers/Office"));

		// Act
		IppConnectionSecurity security = IppNetworkPrintSystemFactory.CreateConnectionSecurity(options, IppNetworkPrintSystemFactory.CreateCertificateTrust(options));

		// Assert
		Assert.NotNull(security.FindKerberosToSend(new Uri("ipps://print.example.com/printers/Labels")));
		Assert.Null(security.FindKerberosToSend(new Uri("ipps://announced.example.com/ipp/print")));
	}

	[Theory]
	[InlineData("ipps://192.168.1.20/ipp/print", "IP address")]
	[InlineData("ipps://office-printer.local/ipp/print", ".local")]
	[InlineData("https://print.example.com/ipp/print", "isn't an absolute ipp or ipps URI")]
	public void GivenPrinterKerberosThatCantBeUsedWhenCreateThenThrowsArgumentExceptionSayingWhy(string uri, string expected)
	{
		// Arrange — uri is the printer, and expected what the message says (provided by InlineData above)
		IppNetworkOptions options = new IppNetworkOptions { EnableDiscovery = false };
		options.PrinterKerberos[new Uri(uri)] = new KerberosOptions();

		// Act
		Action create = () => IppNetworkPrintSystemFactory.Create(options).Dispose();

		// Assert
		ArgumentException exception = Assert.Throws<ArgumentException>(create);
		Assert.Contains(expected, exception.Message, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenPrinterKerberosForAnAddressWithAPrincipalWhenCreateThenItIsAccepted()
	{
		// Arrange
		IppNetworkOptions options = new IppNetworkOptions { EnableDiscovery = false };
		options.PrinterKerberos[new Uri("ipps://192.168.1.20/ipp/print")] = new KerberosOptions { ServicePrincipalName = "HTTP/print.example.com" };

		// Act
		Exception? exception = Record.Exception(() => IppNetworkPrintSystemFactory.Create(options).Dispose());

		// Assert
		Assert.Null(exception);
	}

	[Fact]
	public void GivenPrinterKerberosForAUriWithAPasswordInItWhenCreateThenThrowsArgumentExceptionWithoutThePassword()
	{
		// Arrange
		IppNetworkOptions options = new IppNetworkOptions { EnableDiscovery = false };
		options.PrinterKerberos[new Uri("ipps://ann:secret@print.example.com/ipp/print")] = new KerberosOptions();

		// Act
		Action create = () => IppNetworkPrintSystemFactory.Create(options).Dispose();

		// Assert
		ArgumentException exception = Assert.Throws<ArgumentException>(create);
		Assert.DoesNotContain("secret", exception.Message, StringComparison.Ordinal);
	}

	[Fact]
	public void GivenPrinterCredentialsForARelativeUriWhenCreateThenThrowsArgumentException()
	{
		// Arrange — with shared credentials too, so the configured hosts are gathered
		IppNetworkOptions options = new IppNetworkOptions { EnableDiscovery = false, Credentials = new System.Net.NetworkCredential("ann", "secret") };
		options.PrinterCredentials[new Uri("ipp/print", UriKind.Relative)] = new System.Net.NetworkCredential("bob", "secret");

		// Act
		Action create = () => IppNetworkPrintSystemFactory.Create(options).Dispose();

		// Assert
		Assert.Throws<ArgumentException>(create);
	}

	[Theory]
	[InlineData(true, "192.168.1.20", true)]
	[InlineData(true, "192.168.1.21", true)]
	[InlineData(true, "printer.example.com", false)]
	[InlineData(false, "printer.example.com", true)]
	public void GivenSharedCredentialsOrNoneWhenCertificateTrustCreatedThenTheSystemsTrustIsEnoughOnlyForConfiguredHostsWithThem
	(
		bool   hasSharedCredentials,
		string host,
		bool   expected
	)
	{
		// Arrange — one printer configured by URI, another with its own credentials
		IppNetworkOptions options = new IppNetworkOptions
		{
			Credentials = hasSharedCredentials ? new System.Net.NetworkCredential("ann", "secret") : null
		};

		options.PrinterUris.Add(new Uri("ipps://192.168.1.20/ipp/print"));
		options.PrinterCredentials[new Uri("ipps://192.168.1.21/ipp/print")] = new System.Net.NetworkCredential("bob", "secret");

		using ECDsa key = ECDsa.Create();
		using X509Certificate2 certificate = new CertificateRequest("CN=" + host, key, HashAlgorithmName.SHA256)
			.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));

		// Act
		IppCertificateTrust trust = IppNetworkPrintSystemFactory.CreateCertificateTrust(options);
		bool trusted = trust.Validate(new object(), host, certificate, null, SslPolicyErrors.None);

		// Assert
		Assert.Equal(expected, trusted);
	}

	[Fact]
	public void GivenRasterFormatsWithRepeatsAndAnUnknownValueWhenConvertedThenTheirOrderWithoutEither()
	{
		// Arrange
		IppRasterFormat[] formats = [IppRasterFormat.Pclm, (IppRasterFormat)99, IppRasterFormat.PwgRaster, IppRasterFormat.Pclm];

		// Act
		IReadOnlyList<Latiprimere.Ipp.Raster.RasterFormat> order = IppNetworkPrintSystemFactory.ToRasterFormats(formats);

		// Assert
		Assert.Equal([Latiprimere.Ipp.Raster.RasterFormat.Pclm, Latiprimere.Ipp.Raster.RasterFormat.PwgRaster], order);
	}

	[Fact]
	public void GivenNoRasterFormatsWhenConvertedThenNone()
	{
		// Arrange
		IppNetworkOptions options = new IppNetworkOptions();
		options.RasterFormats.Clear();

		// Act
		IReadOnlyList<Latiprimere.Ipp.Raster.RasterFormat> order = IppNetworkPrintSystemFactory.ToRasterFormats(options.RasterFormats);

		// Assert
		Assert.Empty(order);
	}

	[Theory]
	[InlineData("HTTP/print.example.com", "Requests over IPPS to the printers in PrinterUris carry a Kerberos token for HTTP/print.example.com.")]
	[InlineData(null, "Requests over IPPS to every printer with a host name rather than an IP address or a .local name carry a Kerberos token for HTTP/ and each printer's host name.")]
	public void GivenSharedKerberosWhenCreatedThenLogsWhichPrincipalItsTokensAreFor(string? principal, string expected)
	{
		// Arrange — principal is the shared one, and expected the Debug message (provided by InlineData above). CUPS
		// logs its server's principal the same way (ADR 0086)
		Latiprimere.Testing.Fakes.RecordingLoggerFactory loggerFactory = new Latiprimere.Testing.Fakes.RecordingLoggerFactory();
		IppNetworkOptions options = new IppNetworkOptions { Kerberos = new KerberosOptions { ServicePrincipalName = principal } };

		options.PrinterUris.Add(new Uri("ipps://print.example.com/ipp/print"));

		// Act
		using IPrintSystem printSystem = IppNetworkPrintSystemFactory.Create(pdfRasterizer: null, options, loggerFactory);

		// Assert
		Assert.Contains(loggerFactory.Logger.Entries, entry => entry.Level == Microsoft.Extensions.Logging.LogLevel.Debug && entry.Message == expected);
	}
}
