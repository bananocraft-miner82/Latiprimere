using Latiprimere.Abstractions.Tests.Fakes;
using Xunit;

namespace Latiprimere.Abstractions.Tests;

/// <summary>
/// The default implementations of <see cref="IPrinterCatalog"/>'s members, for catalogs of an application's own.
/// </summary>
public sealed class PrinterCatalogDefaultsTests
{
	[Fact]
	public async Task GivenACatalogOfYourOwnWhenItsListingIsReadThenItHasItsPrintersAndNothingSkipped()
	{
		// Arrange
		PrinterInfo office = new PrinterInfo { Id = "own:office", Name = "Office" };
		IPrinterCatalog catalog = new MinimalCatalog { Printers = [office] };

		// Act
		PrinterListing listing = await catalog.GetPrinterListingAsync(TestContext.Current.CancellationToken);

		// Assert
		Assert.Same(office, Assert.Single(listing.Printers));
		Assert.Empty(listing.SkippedPrintSystems);
	}

	[Fact]
	public async Task GivenACatalogOfYourOwnThatFailsWhenItsListingIsReadThenItThrowsAsListingDoes()
	{
		// Arrange
		PrintException failure = new PrintException("The print server didn't answer.");
		IPrinterCatalog catalog = new MinimalCatalog { Failure = failure };

		// Act
		Func<Task> getListing = () => catalog.GetPrinterListingAsync(TestContext.Current.CancellationToken);

		// Assert
		PrintException exception = await Assert.ThrowsAsync<PrintException>(getListing);
		Assert.Same(failure, exception);
	}
}
