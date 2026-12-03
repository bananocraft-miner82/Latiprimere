using Latiprimere.Demo.Diagnostics;
using Latiprimere.Demo.Tests.Builders;
using Latiprimere.Demo.Tests.Fakes;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Latiprimere.Demo.Tests.Diagnostics;

// Latiprimere's own health check, registered with AddLatiprimerePrinter for the printer asked for, against fake
// printers
public sealed class PrinterHealthCheckRunnerTests
{
	[Fact]
	public async Task GivenAnIdlePrinterWhenCheckedThenIsHealthyWithItsStatusAndSuppliesInTheData()
	{
		// Arrange
		FakePrinterCatalog catalog = new FakePrinterCatalog();
		FakePrinter printer = TestPrinters.Printer("ipp:Office", "IPP");

		printer.Status = new PrinterStatus
		{
			PrinterId = "ipp:Office",
			State = PrinterState.Idle,
			IsAcceptingJobs = true,
			StateReasons = ["none"],
			Supplies = [new PrinterSupply { Name = "Black ink", Type = "ink", Level = 40 }],
			Timestamp = DateTimeOffset.Now,
		};
		catalog.Printers.Add(printer);

		PrinterHealthCheckRunner runner = new PrinterHealthCheckRunner(NullLoggerFactory.Instance);

		// Act
		HealthCheckOutcome outcome = await runner.CheckAsync(catalog, "ipp:Office", TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(HealthStatus.Healthy, outcome.Status);
		Assert.Equal("latiprimere:ipp:Office", outcome.CheckName);
		Assert.Equal("Healthy", outcome.StatusText);
		Assert.Contains(new TelemetryTag("state", "Idle"), outcome.Data);
		Assert.Contains(new TelemetryTag("isAcceptingJobs", "true"), outcome.Data);
		Assert.Contains(new TelemetryTag("stateReasons", "none"), outcome.Data);
		Assert.Contains(new TelemetryTag("supplies", "Black ink (ink): 40%"), outcome.Data);
		Assert.Null(outcome.ExceptionType);
	}

	[Fact]
	public async Task GivenAStoppedPrinterWhenCheckedThenIsDegraded()
	{
		// Arrange
		FakePrinterCatalog catalog = new FakePrinterCatalog();
		FakePrinter printer = TestPrinters.Printer("cups:Office");

		printer.Status = TestPrinters.Status(PrinterState.Stopped, "media-empty-error");
		catalog.Printers.Add(printer);

		PrinterHealthCheckRunner runner = new PrinterHealthCheckRunner(NullLoggerFactory.Instance);

		// Act
		HealthCheckOutcome outcome = await runner.CheckAsync(catalog, "cups:Office", TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(HealthStatus.Degraded, outcome.Status);
		Assert.Contains(new TelemetryTag("stateReasons", "media-empty-error"), outcome.Data);
	}

	[Fact]
	public async Task GivenAPrinterGoneWhenCheckedThenIsUnhealthyWithTheException()
	{
		// Arrange
		FakePrinterCatalog catalog = new FakePrinterCatalog();
		PrinterHealthCheckRunner runner = new PrinterHealthCheckRunner(NullLoggerFactory.Instance);

		// Act
		HealthCheckOutcome outcome = await runner.CheckAsync(catalog, "cups:Gone", TestContext.Current.CancellationToken);

		// Assert
		Assert.Equal(HealthStatus.Unhealthy, outcome.Status);
		Assert.Equal(typeof(PrinterNotFoundException).FullName, outcome.ExceptionType);
		Assert.Contains("cups:Gone", outcome.ToText(), StringComparison.Ordinal);
	}

	[Fact]
	public async Task GivenACheckWhenItHasRunThenTheCatalogIsStillUsable()
	{
		// Arrange: the throwaway container mustn't dispose the catalog it was given
		FakePrinterCatalog catalog = new FakePrinterCatalog();

		catalog.Printers.Add(TestPrinters.Printer("cups:Office"));

		PrinterHealthCheckRunner runner = new PrinterHealthCheckRunner(NullLoggerFactory.Instance);

		// Act
		await runner.CheckAsync(catalog, "cups:Office", TestContext.Current.CancellationToken);
		HealthCheckOutcome again = await runner.CheckAsync(catalog, "cups:Office", TestContext.Current.CancellationToken);

		// Assert
		Assert.False(catalog.IsDisposed);
		Assert.Equal(HealthStatus.Healthy, again.Status);
	}
}
