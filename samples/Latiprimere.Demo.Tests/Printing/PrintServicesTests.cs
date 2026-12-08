using Latiprimere.Demo.Printing;
using Latiprimere.Demo.Settings;
using Latiprimere.Demo.Tests.Builders;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Latiprimere.Demo.Tests.Printing;

public sealed class PrintServicesTests
{
	// No print system at all, so a listing touches nothing on the machine running the tests
	private static readonly DemoSettings NoPrintSystems = new DemoSettings
	{
		PrintSystems = new PrintSystemSettings { UseCups = false, UseWindows = false, UseIpp = false, UseAppSocket = false, UsePdfium = false },
	};

	[Fact]
	public void GivenNothingAppliedWhenCatalogReadThenThrowsInvalidOperationException()
	{
		// Arrange
		using PrintServices services = PrintServicesTests.Create();

		// Act
		Exception? exception = Record.Exception(() => services.Catalog);

		// Assert
		Assert.IsType<InvalidOperationException>(exception);
	}

	[Fact]
	public async Task GivenEveryPrintSystemWhenAppliedThenGivesACatalog()
	{
		// Arrange
		using PrintServices services = PrintServicesTests.Create();

		// Act
		await services.ApplyAsync(new DemoSettings(), TestContext.Current.CancellationToken);

		// Assert
		Assert.NotNull(services.Catalog);
	}

	[Fact]
	public async Task GivenNoPrintSystemsWhenListedThenThrowsPrintSystemUnavailableException()
	{
		// Arrange — with every print system turned off, the catalog has none to list, which the Printers page shows
		using PrintServices services = PrintServicesTests.Create();

		await services.ApplyAsync(PrintServicesTests.NoPrintSystems, TestContext.Current.CancellationToken);

		// Act
		Exception? exception = await Record.ExceptionAsync(
			() => services.Catalog.GetPrinterListingAsync(TestContext.Current.CancellationToken));

		// Assert
		Assert.IsType<PrintSystemUnavailableException>(exception);
	}

	[Fact]
	public async Task GivenAppliedSettingsWhenAppliedAgainThenGivesANewCatalogAndRaisesChanged()
	{
		// Arrange
		using PrintServices services = PrintServicesTests.Create();

		await services.ApplyAsync(PrintServicesTests.NoPrintSystems, TestContext.Current.CancellationToken);

		IPrinterCatalog first = services.Catalog;
		int changes = 0;

		services.Changed += (_, _) => changes++;

		// Act
		await services.ApplyAsync(PrintServicesTests.NoPrintSystems, TestContext.Current.CancellationToken);

		// Assert
		Assert.NotSame(first, services.Catalog);
		Assert.Equal(1, changes);
	}

	[Fact]
	public async Task GivenACancelledTokenWhenAppliedThenKeepsTheCatalogItHad()
	{
		// Arrange
		using PrintServices services = PrintServicesTests.Create();

		await services.ApplyAsync(PrintServicesTests.NoPrintSystems, TestContext.Current.CancellationToken);

		IPrinterCatalog first = services.Catalog;

		// Act
		Exception? exception = await Record.ExceptionAsync(
			() => services.ApplyAsync(PrintServicesTests.NoPrintSystems, new CancellationToken(canceled: true)));

		// Assert
		Assert.IsAssignableFrom<OperationCanceledException>(exception);
		Assert.Same(first, services.Catalog);
	}

	[Fact]
	public async Task GivenAppliedSettingsWhenDisposedThenCatalogThrowsObjectDisposedException()
	{
		// Arrange
		PrintServices services = PrintServicesTests.Create();

		await services.ApplyAsync(PrintServicesTests.NoPrintSystems, TestContext.Current.CancellationToken);

		// Act
		await services.DisposeAsync();

		// Assert
		Assert.Throws<ObjectDisposedException>(() => services.Catalog);
	}

	private static PrintServices Create()
	{
		return new PrintServices(NullLoggerFactory.Instance, new SessionPasswords(), new CupsCertificateTrust(), TestPrinters.Paths);
	}
}
