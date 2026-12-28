using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Latiprimere.Scanning.Escl.Tests.DependencyInjection;

public sealed class LatiprimereEsclServiceCollectionExtensionsTests
{
	[Fact]
	public void GivenItAddedTwiceWhenResolvedThenOneScanSystemInTheCatalog()
	{
		// Arrange
		ServiceCollection services = new ServiceCollection();
		services.AddLogging();
		services.AddLatiprimereScanning().AddLatiprimereEscl().AddLatiprimereEscl();
		using ServiceProvider provider = services.BuildServiceProvider();

		// Act
		IScanSystem scanSystem = Assert.Single(provider.GetServices<IScanSystem>());

		// Assert
		Assert.Equal(("eSCL", true), (scanSystem.Name, scanSystem.IsSupported));
		Assert.NotNull(provider.GetRequiredService<IScannerCatalog>());
	}

	[Fact]
	public void GivenOptionsThatCantBeUsedWhenAddedThenRefusedThere()
	{
		// Arrange
		ServiceCollection services = new ServiceCollection();

		// Act
		Action add = () => services.AddLatiprimereEscl(options => options.TrustedCertificateFingerprints.Add("nonsense"));

		// Assert
		Assert.Throws<ArgumentException>(add);
	}
}
