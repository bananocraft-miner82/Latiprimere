using System.Net;
using Xunit;

namespace Latiprimere.Scanning.Escl.Tests;

public sealed class EsclOptionsTests
{
	[Fact]
	public void GivenDurationsOutOfRangeWhenSetThenRefused()
	{
		// Arrange
		EsclOptions options = new EsclOptions();
		TimeSpan tooLong = TimeSpan.FromDays(30);

		// Act and assert
		Assert.Throws<ArgumentOutOfRangeException>(() => options.DiscoveryDuration = TimeSpan.FromSeconds(-1));
		Assert.Throws<ArgumentOutOfRangeException>(() => options.DiscoveryDuration = tooLong);
		Assert.Throws<ArgumentOutOfRangeException>(() => options.ConnectTimeout = TimeSpan.Zero);
		Assert.Throws<ArgumentOutOfRangeException>(() => options.PageTimeout = TimeSpan.Zero);
		Assert.Throws<ArgumentOutOfRangeException>(() => options.PageTimeout = tooLong);
	}

	/// <summary>Gives options that can't be used.</summary>
	/// <returns>What sets each.</returns>
	public static TheoryData<Action<EsclOptions>> Unusable()
	{
		Uri uri = new Uri("https://scanner.example/eSCL");

		return new TheoryData<Action<EsclOptions>>
		{
			options => options.ScannerUris.Add(new Uri("ipp://scanner.example/eSCL")),
			options => options.ScannerUris.Add(new Uri("/eSCL", UriKind.Relative)),
			options => options.ScannerUris.Add(new Uri("https://ann:secret@scanner.example/eSCL")),
			options => options.ScannerCertificateFingerprints.Add(uri, "3A:7F"),
			options => options.TrustedCertificateFingerprints.Add("nonsense"),
			options => options.Credentials = new NetworkCredential(string.Empty, "secret"),
			options => options.ScannerCredentials.Add(uri, new NetworkCredential("a:b", "secret")),
			options =>
			{
				options.RequireEncryption = true;
				options.ScannerUris.Add(new Uri("http://scanner.example/eSCL"));
			}
		};
	}

	[Theory]
	[MemberData(nameof(EsclOptionsTests.Unusable), DisableDiscoveryEnumeration = true)]
	public void GivenOptionsThatCantBeUsedWhenCreatedThenRefusedWithoutShowingAPassword(Action<EsclOptions> configure)
	{
		// Arrange
		EsclOptions options = new EsclOptions();
		configure(options);

		// Act
		ArgumentException exception = Assert.Throws<ArgumentException>(() => EsclScanSystemFactory.Create(options));

		// Assert
		Assert.DoesNotContain("secret", exception.Message, StringComparison.Ordinal);
	}
}
