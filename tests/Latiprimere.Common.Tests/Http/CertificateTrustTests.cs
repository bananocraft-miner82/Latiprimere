using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Xunit;

namespace Latiprimere.Common.Tests.Http;

/// <summary>
/// Certificates pinned at a host, named without a URI. Direct IPP's own tests cover the rest.
/// </summary>
public sealed class CertificateTrustTests
{
	[Theory]
	[InlineData("192.168.1.30", true)]
	[InlineData("fd00::30", true)]
	[InlineData("[fd00::30]", true)]
	[InlineData("SCANNER.local", true)]
	[InlineData("192.168.1.31", false)]
	[InlineData(null, false)]
	public void GivenACertificatePinnedAtHostsWhenValidatedThenTrustedOnlyThere(string? host, bool expected)
	{
		// Arrange
		using X509Certificate2 certificate = CertificateTrustTests.CreateCertificate();
		string fingerprint = CertificateTrust.GetFingerprint(certificate);

		CertificateTrust trust = new CertificateTrust
		(
			[],
			[
				new KeyValuePair<string, string>("192.168.1.30", fingerprint),
				new KeyValuePair<string, string>("[fd00::30]", fingerprint),
				new KeyValuePair<string, string>("scanner.local", fingerprint)
			],
			callback: null,
			systemTrustHosts: null
		);

		// Act
		bool trusted = trust.Validate(new object(), host, certificate, null, SslPolicyErrors.RemoteCertificateChainErrors);

		// Assert
		Assert.Equal(expected, trusted);
		Assert.True(trust.TrustsBeyondSystem);
	}

	[Fact]
	public void GivenAHostsFingerprintThatIsntOneWhenCreatedThenThrowsNamingIt()
	{
		// Arrange
		KeyValuePair<string, string>[] pins = [new KeyValuePair<string, string>("192.168.1.30", "3A:7F")];

		// Act
		Action create = () => _ = new CertificateTrust([], pins, callback: null, systemTrustHosts: null);

		// Assert
		ArgumentException exception = Assert.Throws<ArgumentException>(create);
		Assert.Contains("3A:7F", exception.Message, StringComparison.Ordinal);
	}

	/// <summary>
	/// Creates a self-signed certificate, as scanners have.
	/// </summary>
	/// <returns>The certificate.</returns>
	private static X509Certificate2 CreateCertificate()
	{
		using ECDsa key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
		CertificateRequest request = new CertificateRequest("CN=Office Scanner", key, HashAlgorithmName.SHA256);

		return request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(1));
	}
}
