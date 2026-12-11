using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Latiprimere.Demo.Printing;
using Xunit;

namespace Latiprimere.Demo.Tests.Printing;

public sealed class CupsCertificateTrustTests
{
	[Fact]
	public void GivenACertificateTheSystemTrustsWhenCheckedThenItIsTrusted()
	{
		// Arrange
		using X509Certificate2 certificate = CupsCertificateTrustTests.SelfSigned();
		CupsCertificateTrust trust = new CupsCertificateTrust();

		// Act
		bool trusted = trust.CreateCallback([])(this, certificate, null, SslPolicyErrors.None);

		// Assert
		Assert.True(trusted);
		Assert.Null(trust.LastRefused);
	}

	[Fact]
	public void GivenASelfSignedCertificateNotTrustedWhenCheckedThenItIsRefusedAndRemembered()
	{
		// Arrange
		using X509Certificate2 certificate = CupsCertificateTrustTests.SelfSigned();
		CupsCertificateTrust trust = new CupsCertificateTrust();

		// Act
		bool trusted = trust.CreateCallback([])(this, certificate, null, SslPolicyErrors.RemoteCertificateChainErrors);

		// Assert
		Assert.False(trusted);
		Assert.Equal(CupsCertificateTrust.FingerprintOf(certificate), trust.LastRefused);
		Assert.Matches("^([0-9A-F]{2}:){31}[0-9A-F]{2}$", trust.LastRefused);
	}

	[Fact]
	public void GivenASelfSignedCertificateWhoseFingerprintIsTrustedWhenCheckedThenItIsTrustedHoweverWritten()
	{
		// Arrange
		using X509Certificate2 certificate = CupsCertificateTrustTests.SelfSigned();
		CupsCertificateTrust trust = new CupsCertificateTrust();
		string written = CupsCertificateTrust.FingerprintOf(certificate).Replace(":", string.Empty, StringComparison.Ordinal).ToLowerInvariant();

		// Act
		bool trusted = trust.CreateCallback([written])(this, certificate, null, SslPolicyErrors.RemoteCertificateChainErrors);

		// Assert
		Assert.True(trusted);
		Assert.Null(trust.LastRefused);
	}

	[Theory]
	[InlineData("AB:CD", false)]
	[InlineData("not hexadecimal at all, but sixty-four characters long, to be sure.", false)]
	[InlineData("abababababababababababababababababababababababababababababababab", true)]
	[InlineData("AB:AB:AB:AB:AB:AB:AB:AB:AB:AB:AB:AB:AB:AB:AB:AB:AB:AB:AB:AB:AB:AB:AB:AB:AB:AB:AB:AB:AB:AB:AB:AB", true)]
	public void GivenTextWhenCheckedThenSaysWhetherItIsAFingerprint(string text, bool expected)
	{
		// Act
		bool isFingerprint = CupsCertificateTrust.IsFingerprint(text);

		// Assert
		Assert.Equal(expected, isFingerprint);
	}

	/// <summary>
	/// Makes a certificate as CUPS makes its own: self-signed.
	/// </summary>
	/// <returns>The certificate.</returns>
	internal static X509Certificate2 SelfSigned()
	{
		using ECDsa key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
		CertificateRequest request = new CertificateRequest("CN=cups.test", key, HashAlgorithmName.SHA256);

		return request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
	}
}
