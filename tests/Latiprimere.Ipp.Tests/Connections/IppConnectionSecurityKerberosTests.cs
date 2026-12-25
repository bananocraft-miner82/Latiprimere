using System.Net;
using Latiprimere.Ipp.Connections;
using Latiprimere.Ipp.Tests.Fakes;
using Xunit;

namespace Latiprimere.Ipp.Tests.Connections;

public sealed class IppConnectionSecurityKerberosTests
{
	[Fact]
	public void GivenAPrinterOfItsOwnInPrinterKerberosWhenFoundThenItsOwnIsUsedOverTheSharedOne()
	{
		// Arrange
		KerberosAuthentication shared = IppConnectionSecurityKerberosTests.CreateKerberos(servicePrincipalName: null);
		KerberosAuthentication printer = IppConnectionSecurityKerberosTests.CreateKerberos("HTTP/printer.example.com");

		IppConnectionSecurity security = new IppConnectionSecurity
		{
			Kerberos        = shared,
			PrinterKerberos = new Dictionary<string, KerberosAuthentication> { ["192.168.1.20:631"] = printer }
		};

		// Act
		KerberosAuthentication? forPrinter = security.FindKerberos(new Uri("ipps://192.168.1.20/ipp/print"));
		KerberosAuthentication? forOther = security.FindKerberos(new Uri("ipps://other.example.com/ipp/print"));

		// Assert
		Assert.Same(printer, forPrinter);
		Assert.Same(shared, forOther);
	}

	[Theory]
	[InlineData("ipps://192.168.1.20/ipp/print")]
	[InlineData("ipps://[fd00::20]/ipp/print")]
	[InlineData("ipps://office-printer.local/ipp/print")]
	[InlineData("ipps://office-printer.local./ipp/print")]
	public void GivenSharedKerberosWithoutAPrincipalWhenFoundForAnAddressOrALocalNameThenThereIsNone(string uri)
	{
		// Arrange — uri is a printer found on the network, which no realm has a principal for (provided by InlineData
		// above)
		IppConnectionSecurity security = new IppConnectionSecurity { Kerberos = IppConnectionSecurityKerberosTests.CreateKerberos(null) };

		// Act
		KerberosAuthentication? kerberos = security.FindKerberos(new Uri(uri));

		// Assert
		Assert.Null(kerberos);
	}

	[Fact]
	public void GivenAPrinterWithCredentialsOfItsOwnWhenKerberosFoundThenThereIsNoneForIt()
	{
		// Arrange — its own password says how it authenticates
		IppConnectionSecurity security = new IppConnectionSecurity
		{
			Kerberos           = IppConnectionSecurityKerberosTests.CreateKerberos(null),
			PrinterCredentials = new Dictionary<string, NetworkCredential> { ["printer.example.com:631"] = new NetworkCredential("ann", "secret") }
		};

		// Act
		KerberosAuthentication? kerberos = security.FindKerberos(new Uri("ipps://printer.example.com/ipp/print"));

		// Assert
		Assert.Null(kerberos);
	}

	[Theory]
	[InlineData("ipps://print.example.com/ipp/print", true)]
	[InlineData("ipps://PRINT.example.com./ipp/print", true)]
	[InlineData("ipps://print.example.com:8631/ipp/print", true)]
	[InlineData("ipps://other.example.com/ipp/print", false)]
	[InlineData("ipps://192.168.1.20/ipp/print", false)]
	public void GivenSharedKerberosKeptToHostsWhenFoundThenOnlyThoseHostsHaveIt(string uri, bool expected)
	{
		// Arrange — a fixed principal, kept to the printers the application named (provided by InlineData above)
		IppConnectionSecurity security = new IppConnectionSecurity
		{
			Kerberos      = IppConnectionSecurityKerberosTests.CreateKerberos("HTTP/print.example.com"),
			KerberosHosts = new HashSet<string>(["print.example.com"], StringComparer.Ordinal)
		};

		// Act
		KerberosAuthentication? kerberos = security.FindKerberos(new Uri(uri));

		// Assert
		Assert.Equal(expected, kerberos is not null);
	}

	[Theory]
	[InlineData("ipps://print.example.com/ipp/print", true)]
	[InlineData("ipp://print.example.com/ipp/print", false)]
	public void GivenKerberosKeptToTlsWhenFoundToSendThenOnlyAnEncryptedRequestHasIt(string uri, bool expected)
	{
		// Arrange — as direct IPP has it (provided by InlineData above)
		IppConnectionSecurity security = new IppConnectionSecurity
		{
			SendsCredentialsOnlyOverTls = true,
			PrinterKerberos             = new Dictionary<string, KerberosAuthentication>
			{
				["print.example.com:631"] = IppConnectionSecurityKerberosTests.CreateKerberos(null)
			}
		};

		// Act
		KerberosAuthentication? found = security.FindKerberos(new Uri(uri));
		KerberosAuthentication? toSend = security.FindKerberosToSend(new Uri(uri));

		// Assert — found either way, so a refusal can say the ipps:// address is needed
		Assert.NotNull(found);
		Assert.Equal(expected, toSend is not null);
	}

	[Fact]
	public void GivenOnlyTheKerberosOptionsNameWhenAskedThenRequestsNeedTheHandler()
	{
		// Arrange — to tell a server that asks for Kerberos apart, with nothing else to do
		IppConnectionSecurity security = new IppConnectionSecurity { KerberosOptionName = "CupsOptions.Kerberos" };

		// Act
		bool needsHandler = security.NeedsHandler;

		// Assert
		Assert.True(needsHandler);
	}

	/// <summary>
	/// Creates Kerberos authentication with a fake token maker.
	/// </summary>
	/// <param name="servicePrincipalName">The principal, or <see langword="null"/> to name it from the host.</param>
	/// <returns>The authentication.</returns>
	private static KerberosAuthentication CreateKerberos(string? servicePrincipalName)
	{
		return new KerberosAuthentication(servicePrincipalName, credentials: null, new FakeKerberosTokenMaker());
	}
}
