using Latiprimere.HealthChecks.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace Latiprimere.HealthChecks.Tests.DependencyInjection;

public sealed class LatiprimereHealthChecksBuilderExtensionsTests
{
	[Fact]
	public void GivenAPrinterWhenAddedWithoutANameThenItsCheckIsNamedAfterIt()
	{
		// Arrange
		ServiceCollection services = new ServiceCollection();

		// Act
		services.AddHealthChecks().AddLatiprimerePrinter("ipp:dnssd:Office");

		// Assert
		HealthCheckRegistration registration = Assert.Single(LatiprimereHealthChecksBuilderExtensionsTests.GetRegistrations(services));
		Assert.Equal("latiprimere:ipp:dnssd:Office", registration.Name);
		Assert.Equal(HealthStatus.Unhealthy, registration.FailureStatus);
	}

	[Fact]
	public void GivenANameFailureStatusTagsAndTimeoutWhenAddedThenTheRegistrationHasThem()
	{
		// Arrange
		ServiceCollection services = new ServiceCollection();

		// Act
		services.AddHealthChecks().AddLatiprimerePrinter("windows:Office", "office-printer", HealthStatus.Degraded, ["ready"], TimeSpan.FromSeconds(5));

		// Assert
		HealthCheckRegistration registration = Assert.Single(LatiprimereHealthChecksBuilderExtensionsTests.GetRegistrations(services));
		Assert.Equal(("office-printer", HealthStatus.Degraded, TimeSpan.FromSeconds(5)), (registration.Name, registration.FailureStatus, registration.Timeout));
		Assert.Equal(["ready"], registration.Tags);
	}

	[Theory]
	[InlineData("")]
	[InlineData("   ")]
	public void GivenABlankPrinterIdWhenAddedThenThrowsArgumentException(string printerId)
	{
		// Arrange — printerId is empty or whitespace (provided by InlineData above)
		IHealthChecksBuilder builder = new ServiceCollection().AddHealthChecks();

		// Act
		Action add = () => builder.AddLatiprimerePrinter(printerId);

		// Assert
		Assert.Throws<ArgumentException>(add);
	}

	[Fact]
	public async Task GivenTheCatalogRegisteredWhenTheHealthCheckServiceRunsThenItReportsThePrinter()
	{
		// Arrange — the application's catalog, as AddLatiprimere() registers it
		ServiceCollection services = new ServiceCollection();
		services.AddSingleton<IPrinterCatalog>(new OnePrinterCatalog(new StatusPrinter("ipp:dnssd:Office")));
		services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
		services.AddHealthChecks().AddLatiprimerePrinter("ipp:dnssd:Office");
		using ServiceProvider provider = services.BuildServiceProvider();
		HealthCheckService healthChecks = provider.GetRequiredService<HealthCheckService>();

		// Act
		HealthReport report = await healthChecks.CheckHealthAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(HealthStatus.Healthy, report.Status);
		Assert.Equal(HealthStatus.Healthy, report.Entries["latiprimere:ipp:dnssd:Office"].Status);
	}

	/// <summary>
	/// Gets the health checks registered.
	/// </summary>
	/// <param name="services">The services.</param>
	/// <returns>The registrations.</returns>
	private static ICollection<HealthCheckRegistration> GetRegistrations(ServiceCollection services)
	{
		using ServiceProvider provider = services.BuildServiceProvider();

		return provider.GetRequiredService<IOptions<HealthCheckServiceOptions>>().Value.Registrations;
	}
}
