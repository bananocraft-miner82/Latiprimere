using Latiprimere.Demo.Scanning;
using Latiprimere.Demo.Settings;
using Latiprimere.Scanning;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Latiprimere.Demo.Tests.Scanning;

public sealed class ScanServicesTests
{
	[Fact]
	public void GivenTheSameSettingsWhenAskedAgainThenGivesTheSameCatalogUntilTheyChange()
	{
		// Arrange
		using ScanServices services = new ScanServices(NullLoggerFactory.Instance);
		ScanningSettings settings = new ScanningSettings { Scanners = ["http://192.0.2.20/eSCL"] };

		// Act
		IScannerCatalog first = services.GetCatalog(settings);
		IScannerCatalog again = services.GetCatalog(settings);
		IScannerCatalog changed = services.GetCatalog(settings with { Scanners = [] });

		// Assert
		Assert.Same(first, again);
		Assert.NotSame(first, changed);
	}

	[Theory]
	[InlineData("upstairs", null)]
	[InlineData("ftp://192.0.2.20/eSCL", null)]
	[InlineData("http://192.0.2.20/eSCL", "3A:7F")]
	public void GivenSettingsThatCannotBeUsedWhenAskedThenThrowsAndKeepsTheCatalogBefore(string address, string? fingerprint)
	{
		// Arrange
		using ScanServices services = new ScanServices(NullLoggerFactory.Instance);
		ScanningSettings good = new ScanningSettings();
		IScannerCatalog before = services.GetCatalog(good);

		// Act
		Exception? exception = Record.Exception(() => services.GetCatalog(new ScanningSettings
		{
			Scanners = [address],
			TrustedCertificateFingerprints = fingerprint == null ? [] : [fingerprint],
		}));

		// Assert
		Assert.IsType<ArgumentException>(exception, exactMatch: false);
		Assert.Same(before, services.GetCatalog(good));
	}
}
