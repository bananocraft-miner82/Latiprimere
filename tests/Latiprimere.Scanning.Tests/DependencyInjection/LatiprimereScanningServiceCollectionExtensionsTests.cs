using Latiprimere.Scanning.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Latiprimere.Scanning.Tests.DependencyInjection;

public sealed class LatiprimereScanningServiceCollectionExtensionsTests
{
	[Fact]
	public void GivenAScanSystemWhenAddedTwiceThenTheCatalogIsRegisteredOnceAndResolvesWithoutLogging()
	{
		// Arrange
		ServiceCollection services = new ServiceCollection();
		services.AddSingleton<IScanSystem>(new FakeScanSystem("Fake"));

		// Act
		services.AddLatiprimereScanning().AddLatiprimereScanning();
		using ServiceProvider provider = services.BuildServiceProvider();

		// Assert
		Assert.IsType<ScannerCatalog>(provider.GetRequiredService<IScannerCatalog>());
		Assert.Single(services, service => service.ServiceType == typeof(IScannerCatalog));
	}

	[Fact]
	public void GivenNullServicesWhenAddedThenThrowsArgumentNullException()
	{
		// Arrange
		IServiceCollection? services = null;

		// Act — deliberately null to test the guard
		Action add = () => services!.AddLatiprimereScanning();

		// Assert
		Assert.Throws<ArgumentNullException>(add);
	}
}
